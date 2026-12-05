using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Pcm.Dominio.Ocorrencias;
using Pcm.Servico;
using Pcm.Servico.Armazenamento;
using Pcm.Servico.Ocorrencias;

namespace Pcm.Testes.Unidade.Ocorrencias;

/// <summary>Um notificador que guarda o que enviou; pode falhar.</summary>
internal sealed class NotificadorFalso : INotificador
{
    public List<(Guid Ocorrencia, Destino Destino)> Enviados { get; } = [];

    public bool Falhar { get; set; }

    public Task<bool> Enviar(Ocorrencia ocorrencia, Destino destino, CancellationToken cancelamento)
    {
        if (Falhar && destino != Destino.Painel)
        {
            return Task.FromResult(false);
        }

        Enviados.Add((ocorrencia.Id, destino));
        return Task.FromResult(true);
    }
}

public sealed class AvaliacaoDasOcorrenciasTests
{
    private Pcm.Servico.Metas.MetasEmMemoria Metas { get; } = new();

    private static readonly Guid Alfa = Guid.Parse(EventosDeTeste.BancoAlfa);
    private const string Endpoint = "/open-banking/accounts/v2/accounts/{accountId}/balances";

    private (AvaliacaoDasOcorrencias, DesempenhoEmMemoria, OcorrenciasEmMemoria, NotificadorFalso, FakeTimeProvider) Montar()
    {
        var desempenho = new DesempenhoEmMemoria();
        var repositorio = new OcorrenciasEmMemoria();
        var notificador = new NotificadorFalso();
        var tempo = new FakeTimeProvider(EventosDeTeste.Agora);
        var opcoes = new OpcoesDoPcm();
#pragma warning disable CA2000 // O HttpClient fica com o cliente, como no AddHttpClient.
        var migracoes = new AplicacaoDasMigracoes(new ClienteClickHouse(new HttpClient(), opcoes), opcoes, NullLogger<AplicacaoDasMigracoes>.Instance);
#pragma warning restore CA2000
        var avaliacao = new AvaliacaoDasOcorrencias(desempenho, repositorio, Metas, notificador, opcoes, migracoes, tempo, NullLogger<AvaliacaoDasOcorrencias>.Instance);
        return (avaliacao, desempenho, repositorio, notificador, tempo);
    }

    private static ChamadaMedida C(DateTimeOffset quando, int? status, long tempo, string outcome = "response") =>
        new(Alfa, Endpoint, "GET", "v2", "alta", quando, status, outcome, tempo);

    [Fact]
    public async Task Dia_lento_e_com_erros_abre_criticas_com_evidencia_e_alerta_uma_vez()
    {
        var (avaliacao, desempenho, repositorio, notificador, _) = Montar();
        desempenho.Chamadas.AddRange(Enumerable.Range(1, 20).Select(i => C(EventosDeTeste.Agora.AddMinutes(-i), 200, 2_000 + i)));
        desempenho.Chamadas.AddRange(Enumerable.Range(1, 4).Select(i => C(EventosDeTeste.Agora.AddMinutes(-i), 503, 50)));

        Assert.True(await avaliacao.Avaliar(CancellationToken.None) > 0);
        var abertas = await repositorio.Abertas([.. AvaliacaoDasOcorrencias.ValidacoesDoDesempenho], CancellationToken.None);
        // A disponibilidade de 90% também derruba os 90 dias (VAL-68).
        Assert.Equal(["VAL-65", "VAL-67", "VAL-68"], abertas.Select(o => o.Chave.Validacao).Order());
        var lenta = abertas.Single(o => o.Chave.Validacao == "VAL-65");
        Assert.Equal(5, lenta.Evidencias.Count);
        Assert.Equal(desempenho.Chamadas.OrderByDescending(c => c.ProcessTimespan).First().FapiInteractionId, lenta.Evidencias[0]);
        Assert.Equal(4, abertas.Single(o => o.Chave.Validacao == "VAL-67").Evidencias.Count);
        Assert.All(abertas, o => Assert.True(o.JaAlertou));
        Assert.Equal(12, notificador.Enviados.Count);
        Assert.Single(await repositorio.Historico(lenta.Id, CancellationToken.None));

        await avaliacao.Avaliar(CancellationToken.None);
        Assert.Equal(12, notificador.Enviados.Count);
    }

    [Fact]
    public async Task Dado_atrasado_fecha_e_webhook_fora_tenta_de_novo()
    {
        var (avaliacao, desempenho, repositorio, notificador, tempo) = Montar();
        notificador.Falhar = true;
        desempenho.Chamadas.AddRange(Enumerable.Range(1, 10).Select(i => C(EventosDeTeste.Agora.AddMinutes(-i), 200, 3_000)));
        await avaliacao.Avaliar(CancellationToken.None);
        var aberta = Assert.Single(await repositorio.Abertas([.. AvaliacaoDasOcorrencias.ValidacoesDoDesempenho], CancellationToken.None));
        Assert.False(aberta.JaAlertou);

        notificador.Falhar = false;
        await avaliacao.Avaliar(CancellationToken.None);
        Assert.True((await repositorio.Obter(aberta.Id, CancellationToken.None))!.JaAlertou);

        // Chegam 200 chamadas rápidas do mesmo dia: o P95 volta ao SLA.
        desempenho.Chamadas.AddRange(Enumerable.Range(1, 200).Select(i => C(EventosDeTeste.Agora.AddSeconds(-i), 200, 300)));
        tempo.Advance(TimeSpan.FromMinutes(1));
        await avaliacao.Avaliar(CancellationToken.None);
        var fechada = (await repositorio.Obter(aberta.Id, CancellationToken.None))!;
        Assert.Equal(EstadoDaOcorrencia.ResolvidaPorDadoAtrasado, fechada.Estado);
        Assert.Equal(2, (await repositorio.Historico(aberta.Id, CancellationToken.None)).Count);
    }

    [Fact]
    public async Task Mes_em_risco_e_noventa_dias_sem_evidencia()
    {
        var (avaliacao, desempenho, repositorio, _, _) = Montar();
        var ontem = EventosDeTeste.Agora.AddDays(-1);
        desempenho.Chamadas.AddRange(Enumerable.Range(1, 10).Select(i => C(ontem.AddMinutes(-i), 200, 1_700)));
        desempenho.Chamadas.AddRange(Enumerable.Range(1, 10).Select(i => C(EventosDeTeste.Agora.AddMinutes(-i), 200, 300)));
        desempenho.Chamadas.Add(C(EventosDeTeste.Agora.AddMinutes(-30), null, 100, "connection-failure"));
        await avaliacao.Avaliar(CancellationToken.None);
        var abertas = await repositorio.Abertas([.. AvaliacaoDasOcorrencias.ValidacoesDoDesempenho], CancellationToken.None);
        Assert.Contains(abertas, o => o.Chave.Validacao == "VAL-66" && o.Severidade == Severidade.Alta && o.Evidencias.Count == 0);
        Assert.Contains(abertas, o => o.Chave.Validacao == "VAL-68" && o.Chave.Endpoint.Length == 0);
        Assert.Null(AvaliacaoDasOcorrencias.Filtro("VAL-68"));
    }

    [Fact]
    public async Task Limites_acima_da_meta_interna_abrem_a_VAL_69()
    {
        var (avaliacao, desempenho, repositorio, _, _) = Montar();
        desempenho.Chamadas.AddRange(Enumerable.Range(1, 60).Select(i => C(EventosDeTeste.Agora.AddSeconds(-i), 429, 50)));
        desempenho.Chamadas.AddRange(Enumerable.Range(1, 10).Select(i => C(EventosDeTeste.Agora.AddMinutes(-i), 200, 300)));
        await avaliacao.Avaliar(CancellationToken.None);
        var limites = Assert.Single(await repositorio.Abertas(["VAL-69"], CancellationToken.None));
        Assert.Equal((Severidade.Alta, 60L, ""), (limites.Severidade, limites.Contagem, limites.Chave.Endpoint));

        // Com a meta interna em 100, o recálculo não aponta mais: fecha.
        await Metas.Salvar(new Pcm.Dominio.Metas.Metas(new Dictionary<string, double> { ["limites_por_dia"] = 100 }, 2), 1,
            new Pcm.Servico.Metas.MudancaDeMetas(EventosDeTeste.Agora, "helena", "engenharia", "ajuste", new Dictionary<string, double>(), new Dictionary<string, double>(), null), CancellationToken.None);
        await avaliacao.Avaliar(CancellationToken.None);
        Assert.Empty(await repositorio.Abertas(["VAL-69"], CancellationToken.None));
    }
}

public sealed class RotasDasOcorrenciasTests : IDisposable
{
    private readonly FabricaDoPcm _fabrica = new("api");

    public void Dispose() => _fabrica.Dispose();

    private IRepositorioDeOcorrencias Repositorio => _fabrica.Services.GetRequiredService<IRepositorioDeOcorrencias>();

    private async Task<Ocorrencia> Criar(string validacao = "VAL-65", Severidade severidade = Severidade.Critica)
    {
        var falha = new Falha(validacao, 1, Guid.Parse(EventosDeTeste.BancoAlfa), "/x", "GET", "v2", new DateOnly(2026, 12, 4), 30, ["f1"], severidade, "P95 acima");
        var o = Regras.Registrar(null, falha, EventosDeTeste.Agora, Guid.NewGuid);
        await Repositorio.Salvar(o, 0, new Mudanca(EventosDeTeste.Agora, "validador-pcm", "validador-pcm", "abriu", null, o.Estado, null), CancellationToken.None);
        return o;
    }

    private HttpClient Cliente()
    {
        var cliente = _fabrica.CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", EventosDeTeste.Token);
        cliente.DefaultRequestHeaders.Add("X-Usuario", "helena");
        cliente.DefaultRequestHeaders.Add("X-Perfil", "engenharia");
        return cliente;
    }

    private async Task<HttpResponseMessage> Transicao(Ocorrencia o, string para, string? motivo, string? ifMatch)
    {
        using var cliente = Cliente();
        using var pedido = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/ocorrencias/{o.Id}/transicoes") { Content = new StringContent($"{{\"para\":\"{para}\"}}", Encoding.UTF8, "application/json") };
        if (motivo is not null)
        {
            pedido.Headers.Add("X-Motivo", Uri.EscapeDataString(motivo));
        }

        if (ifMatch is not null)
        {
            pedido.Headers.TryAddWithoutValidation("If-Match", ifMatch);
        }

        return await cliente.SendAsync(pedido, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Lista_com_filtros_e_cursor()
    {
        var critica = await Criar();
        await Criar("VAL-66", Severidade.Alta);
        using var cliente = Cliente();
        var todas = await cliente.GetFromJsonAsync<JsonObject>("/api/v1/ocorrencias?limite=1", TestContext.Current.CancellationToken);
        Assert.Single(todas!["itens"]!.AsArray());
        Assert.Equal("1", todas["proximoCursor"]!.GetValue<string>());
        var vermelhas = await cliente.GetFromJsonAsync<JsonObject>($"/api/v1/ocorrencias?nivel=vermelho&severidade=critica&estado=ABERTA&validacao=VAL-65&organizacao={EventosDeTeste.BancoAlfa}&endpoint=%2Fx&dia=2026-12-04&role=CLIENT", TestContext.Current.CancellationToken);
        var item = Assert.Single(vermelhas!["itens"]!.AsArray())!;
        Assert.Equal(critica.Id.ToString(), item["id"]!.GetValue<string>());
        Assert.Equal(30, item["contagem"]!.GetValue<long>());
        Assert.Equal("2026-12-04", item["dias"]![0]!["dia"]!.GetValue<string>());
        var server = await cliente.GetFromJsonAsync<JsonObject>("/api/v1/ocorrencias?role=SERVER", TestContext.Current.CancellationToken);
        Assert.Empty(server!["itens"]!.AsArray());
    }

    [Theory]
    [InlineData("severidade=roxa")]
    [InlineData("nivel=x")]
    [InlineData("estado=x")]
    [InlineData("organizacao=x")]
    [InlineData("dia=ontem")]
    [InlineData("role=X")]
    [InlineData("limite=0")]
    [InlineData("cursor=x")]
    public async Task Filtro_invalido_recebe_422(string filtro)
    {
        using var cliente = Cliente();
        var resposta = await cliente.GetAsync(new Uri($"/api/v1/ocorrencias?{filtro}", UriKind.Relative), TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, resposta.StatusCode);
    }

    [Fact]
    public async Task Detalhe_com_etag_e_historico_e_404()
    {
        var o = await Criar();
        using var cliente = Cliente();
        var resposta = await cliente.GetAsync(new Uri($"/api/v1/ocorrencias/{o.Id}", UriKind.Relative), TestContext.Current.CancellationToken);
        Assert.Equal("\"v1\"", resposta.Headers.ETag!.Tag);
        var corpo = await resposta.Content.ReadFromJsonAsync<JsonObject>(TestContext.Current.CancellationToken);
        Assert.Equal("abriu", corpo!["historico"]![0]!["motivo"]!.GetValue<string>());
        Assert.Equal(HttpStatusCode.NotFound, (await cliente.GetAsync(new Uri($"/api/v1/ocorrencias/{Guid.NewGuid()}", UriKind.Relative), TestContext.Current.CancellationToken)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await cliente.GetAsync(new Uri("/api/v1/ocorrencias/x", UriKind.Relative), TestContext.Current.CancellationToken)).StatusCode);
    }

    [Fact]
    public async Task Transicoes_com_motivo_versao_e_maquina()
    {
        var o = await Criar();
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Transicao(o, "ACEITA", null, "\"v1\"")).StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionRequired, (await Transicao(o, "ACEITA", "risco", null)).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Transicao(o, "NADA", "risco", "\"v1\"")).StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await Transicao(o, "ACEITA", "risco", "\"v9\"")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Transicao(o, "RESOLVIDA_POR_DADO_ATRASADO", "x", "\"v1\"")).StatusCode);
        var feita = await Transicao(o, "EM_TRATAMENTO", "assumi o caso", "W/\"v1\"");
        Assert.Equal(HttpStatusCode.OK, feita.StatusCode);
        Assert.Equal("\"v2\"", feita.Headers.ETag!.Tag);
        Assert.Equal("EM_TRATAMENTO", (await feita.Content.ReadFromJsonAsync<JsonObject>(TestContext.Current.CancellationToken))!["estado"]!.GetValue<string>());
        var historico = await Repositorio.Historico(o.Id, CancellationToken.None);
        Assert.Equal(("helena", "assumi o caso", EstadoDaOcorrencia.Aberta), (historico[^1].Usuario, historico[^1].Motivo, historico[^1].Antes));
        Assert.Equal(HttpStatusCode.NotFound, (await Transicao(o with { Id = Guid.NewGuid() }, "ACEITA", "x", "\"v1\"")).StatusCode);
    }

    [Fact]
    public async Task Corrida_perdida_na_gravacao_vira_412()
    {
        var o = await Criar();
        var repositorio = (OcorrenciasEmMemoria)Repositorio;
        await Assert.ThrowsAsync<VersaoMudouException>(() => repositorio.Salvar(o, 0, null, CancellationToken.None));
    }
}

public sealed class NotificadorPorWebhookTests
{
    private sealed class Destinatario(HttpStatusCode status, bool explodir = false) : HttpMessageHandler
    {
        public List<string> Corpos { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (explodir)
            {
                throw new HttpRequestException("fora");
            }

            Corpos.Add(await request.Content!.ReadAsStringAsync(cancellationToken));
            return new HttpResponseMessage(status);
        }
    }

    private static Ocorrencia Ocorrencia() => Regras.Registrar(
        null, new Falha("VAL-65", 1, Guid.Parse(EventosDeTeste.BancoAlfa), "/x", "GET", "v2", new DateOnly(2026, 12, 4), 30, [], Severidade.Critica, "P95 acima"),
        EventosDeTeste.Agora, Guid.NewGuid);

    private static (NotificadorPorWebhook, Destinatario) Montar(HttpStatusCode status, bool explodir = false)
    {
        var destinatario = new Destinatario(status, explodir);
        var opcoes = new OpcoesDoPcm();
        opcoes.Alertas.Webhooks["chat"] = new Uri("http://chat.local/x");
#pragma warning disable CA2000 // O HttpClient fica com o notificador, como no AddHttpClient.
        return (new NotificadorPorWebhook(new HttpClient(destinatario), opcoes, NullLogger<NotificadorPorWebhook>.Instance), destinatario);
#pragma warning restore CA2000
    }

    [Fact]
    public async Task Envia_ao_destino_configurado_e_ignora_os_outros()
    {
        var (notificador, destinatario) = Montar(HttpStatusCode.OK);
        Assert.True(await notificador.Enviar(Ocorrencia(), Destino.Chat, CancellationToken.None));
        Assert.True(await notificador.Enviar(Ocorrencia(), Destino.Incidentes, CancellationToken.None));
        Assert.True(await notificador.Enviar(Ocorrencia(), Destino.Painel, CancellationToken.None));
        var corpo = Assert.Single(destinatario.Corpos);
        Assert.Contains("\"validacao\":\"VAL-65\"", corpo, StringComparison.Ordinal);
        Assert.Contains("\"nivel\":\"vermelho\"", corpo, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Falha_do_destino_pede_nova_tentativa()
    {
        Assert.False(await Montar(HttpStatusCode.InternalServerError).Item1.Enviar(Ocorrencia(), Destino.Chat, CancellationToken.None));
        Assert.False(await Montar(HttpStatusCode.OK, explodir: true).Item1.Enviar(Ocorrencia(), Destino.Chat, CancellationToken.None));
    }

    [Fact]
    public void Filtro_da_lista_aceita_tudo_sem_filtro()
    {
        Assert.True(new FiltroDeOcorrencias().Aceita(Ocorrencia()));
        Assert.False(new FiltroDeOcorrencias(Nivel: Nivel.Amarelo).Aceita(Ocorrencia()));
    }
}
