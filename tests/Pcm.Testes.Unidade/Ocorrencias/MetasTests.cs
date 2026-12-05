using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Pcm.Dominio.Desempenho;
using Pcm.Dominio.Metas;
using Pcm.Dominio.Ocorrencias;
using Pcm.Servico.Ocorrencias;

namespace Pcm.Testes.Unidade.Ocorrencias;

public sealed class MetasDominioTests
{
    [Theory]
    [InlineData("disponibilidade_diaria", 0.97, null)]
    [InlineData("disponibilidade_diaria", 0.94, "a meta interna de disponibilidade_diaria não pode ser mais frouxa que a oficial (0.95)")]
    [InlineData("disponibilidade_diaria", 1.2, "a meta é uma fração de 0 a 1")]
    [InlineData("limites_por_dia", -1, "a meta não pode ser negativa")]
    [InlineData("limites_por_dia", 10, null)]
    [InlineData("nada", 1, "nada não é um indicador com meta")]
    public void Confere_a_meta_interna(string indicador, double valor, string? erro) => Assert.Equal(erro, Catalogo.Conferir(indicador, valor));

    [Fact]
    public void Meta_menor_melhor_com_oficial_e_nan_sao_conferidas()
    {
        Assert.Equal("a meta é uma fração de 0 a 1", Catalogo.Conferir("sucesso", double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => Catalogo.Definicao("x"));
    }

    [Theory]
    [InlineData("disponibilidade_diaria", 0.99, Cor.Verde)]
    [InlineData("disponibilidade_diaria", 0.96, Cor.Amarelo)]
    [InlineData("disponibilidade_diaria", 0.90, Cor.Vermelho)]
    [InlineData("sucesso", 0.80, Cor.Amarelo)]
    [InlineData("limites_por_dia", 10, Cor.Verde)]
    [InlineData("limites_por_dia", 80, Cor.Amarelo)]
    public void Cor_pelas_metas(string indicador, double valor, Cor cor) =>
        Assert.Equal(cor, Catalogo.CorDe(indicador, valor, Catalogo.Padrao.Interna(indicador)));

    [Fact]
    public void Nomes_das_cores_e_meta_gravada()
    {
        Assert.Equal(["verde", "amarelo", "vermelho"], Enum.GetValues<Cor>().Select(Catalogo.Nome));
        var metas = new Metas(new Dictionary<string, double> { ["sucesso"] = 0.9 }, 3);
        Assert.Equal((0.9, 0.98, "\"v3\""), (metas.Interna("sucesso"), metas.Interna("disponibilidade_diaria"), metas.ETag));
    }

    [Fact]
    public void Indicadores_do_dia_e_limites_acima_da_meta()
    {
        var dia = new DiaDeDesempenho(new DateOnly(2026, 12, 4), Totais.Vazio with { Sucessos = 90, Erros = 10, Disponibilidade = 0.97, Limite429 = 60, Limite423 = 1, Limite529 = 2 }, null, 0, "");
        var calculados = IndicadoresDoDia.Calcular(dia, [dia], Catalogo.Padrao);
        Assert.Equal(["disponibilidade_diaria", "disponibilidade_longa", "sucesso", "limites_por_dia"], calculados.Select(c => c.Indicador));
        Assert.Equal((0.9, Cor.Amarelo), (calculados[2].Valor, calculados[2].Cor));
        Assert.Equal((63d, Cor.Amarelo), (calculados[3].Valor, calculados[3].Cor));
        Assert.Equal(["limites_por_dia"], IndicadoresDoDia.Calcular(dia with { Totais = Totais.Vazio }, [], Catalogo.Padrao).Select(c => c.Indicador));
        var falha = FalhasDoDesempenho.DosLimites(Guid.Parse(EventosDeTeste.BancoAlfa), dia, 50)!;
        Assert.Equal(("VAL-69", 63L, Severidade.Alta), (falha.Validacao, falha.Quantidade, falha.Severidade));
        Assert.Null(FalhasDoDesempenho.DosLimites(Guid.Parse(EventosDeTeste.BancoAlfa), dia, 63));
        Assert.Throws<ArgumentNullException>(() => FalhasDoDesempenho.DosLimites(Guid.Empty, null!, 1));
        Assert.Throws<ArgumentNullException>(() => IndicadoresDoDia.Calcular(null!, [], Catalogo.Padrao));
        Assert.Throws<ArgumentNullException>(() => IndicadoresDoDia.Calcular(dia, null!, Catalogo.Padrao));
        Assert.Throws<ArgumentNullException>(() => IndicadoresDoDia.Calcular(dia, [], null!));
    }
}

public sealed class RotasDasMetasTests : IDisposable
{
    private static readonly Guid Alfa = Guid.Parse(EventosDeTeste.BancoAlfa);
    private readonly FabricaDoPcm _fabrica = new("api");

    public void Dispose() => _fabrica.Dispose();

    private HttpClient Cliente()
    {
        var cliente = _fabrica.CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", EventosDeTeste.Token);
        cliente.DefaultRequestHeaders.Add("X-Usuario", "helena");
        cliente.DefaultRequestHeaders.Add("X-Perfil", "engenharia");
        return cliente;
    }

    private async Task<HttpResponseMessage> Put(string corpo, string? motivo, string? versao)
    {
        using var cliente = Cliente();
        using var pedido = new HttpRequestMessage(HttpMethod.Put, "/api/v1/metas") { Content = new StringContent(corpo, Encoding.UTF8, "application/json") };
        if (motivo is not null)
        {
            pedido.Headers.Add("X-Motivo", motivo);
        }

        if (versao is not null)
        {
            pedido.Headers.TryAddWithoutValidation("If-Match", versao);
        }

        return await cliente.SendAsync(pedido, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Le_e_muda_as_metas_com_motivo_e_versao()
    {
        using var cliente = Cliente();
        var lida = await cliente.GetAsync(new Uri("/api/v1/metas", UriKind.Relative), TestContext.Current.CancellationToken);
        Assert.Equal("\"v1\"", lida.Headers.ETag!.Tag);
        var corpo = (await lida.Content.ReadFromJsonAsync<JsonObject>(TestContext.Current.CancellationToken))!;
        Assert.Equal(4, corpo["itens"]!.AsArray().Count);
        Assert.Equal(0.95, corpo["itens"]![0]!["metaOficial"]!.GetValue<double>());

        const string Mais = "{\"itens\":[{\"indicador\":\"limites_por_dia\",\"metaInterna\":20}]}";
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Put(Mais, null, "\"v1\"")).StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionRequired, (await Put(Mais, "ajuste", null)).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Put("{\"itens\":[{\"indicador\":\"disponibilidade_diaria\",\"metaInterna\":0.9}]}", "ajuste", "\"v1\"")).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Put("{}", "ajuste", "\"v1\"")).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Put("{\"itens\":[{\"metaInterna\":1}]}", "ajuste", "\"v1\"")).StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await Put(Mais, "ajuste", "\"v7\"")).StatusCode);
        var feita = await Put(Mais, "menos limites", "\"v1\"");
        Assert.Equal(HttpStatusCode.OK, feita.StatusCode);
        Assert.Equal("\"v2\"", feita.Headers.ETag!.Tag);
        var historico = await _fabrica.Services.GetRequiredService<Pcm.Servico.Metas.IRepositorioDeMetas>().Historico(CancellationToken.None);
        Assert.Equal(("helena", "menos limites", 50d, 20d), (historico[0].Usuario, historico[0].Motivo, historico[0].Antes["limites_por_dia"], historico[0].Depois["limites_por_dia"]));
    }

    [Fact]
    public async Task Indicadores_do_dia_com_cor_e_filtros()
    {
        _fabrica.Desempenho.Chamadas.AddRange(Enumerable.Range(1, 10).Select(i => new ChamadaMedida(Alfa, "/x", "GET", "v2", "alta", EventosDeTeste.Agora.AddMinutes(-i), 200, "response", 300)));
        _fabrica.Desempenho.Chamadas.Add(new ChamadaMedida(Alfa, "/x", "GET", "v2", "alta", EventosDeTeste.Agora.AddDays(-1), 503, "response", 300));
        using var cliente = Cliente();
        var hoje = await cliente.GetFromJsonAsync<JsonObject>("/api/v1/indicadores?dia=2026-12-04", TestContext.Current.CancellationToken);
        var itens = hoje!["itens"]!.AsArray();
        Assert.Equal(4, itens.Count);
        Assert.Equal(("verde", "provisorio"), (itens[0]!["cor"]!.GetValue<string>(), itens[0]!["situacao"]!.GetValue<string>()));
        var ontem = await cliente.GetFromJsonAsync<JsonObject>($"/api/v1/indicadores?dia=2026-12-03&organizacao={Alfa}&indicador=disponibilidade_diaria", TestContext.Current.CancellationToken);
        var item = Assert.Single(ontem!["itens"]!.AsArray())!;
        Assert.Equal(("vermelho", "fechado", 0d), (item["cor"]!.GetValue<string>(), item["situacao"]!.GetValue<string>(), item["valor"]!.GetValue<double>()));
        Assert.Empty((await cliente.GetFromJsonAsync<JsonObject>("/api/v1/indicadores?dia=2026-11-01", TestContext.Current.CancellationToken))!["itens"]!.AsArray());
        Assert.Empty((await cliente.GetFromJsonAsync<JsonObject>("/api/v1/indicadores?dia=2026-12-04&role=SERVER", TestContext.Current.CancellationToken))!["itens"]!.AsArray());
        foreach (var errado in new[] { "", "?dia=ontem", "?dia=2026-12-04&organizacao=x", "?dia=2026-12-04&indicador=x" })
        {
            Assert.Equal(HttpStatusCode.UnprocessableEntity, (await cliente.GetAsync(new Uri("/api/v1/indicadores" + errado, UriKind.Relative), TestContext.Current.CancellationToken)).StatusCode);
        }
    }

    [Fact]
    public async Task Chamada_traz_as_ocorrencias_em_que_e_evidencia()
    {
        const string Fapi = "6f1c2d3e-0000-4000-8000-000000000009";
        _fabrica.Leitura.Linhas.Add(new ChamadaMedida(Alfa, "/x", "GET", "v2", "alta", EventosDeTeste.Agora, 200, "response", 2_500, Fapi: Fapi).LinhaDaConsulta());
        var repositorio = _fabrica.Services.GetRequiredService<IRepositorioDeOcorrencias>();
        var ocorrencia = Regras.Registrar(null, new Falha("VAL-65", 1, Alfa, "/x", "GET", "v2", new DateOnly(2026, 12, 4), 10, [Fapi], Severidade.Critica, "P95 acima"), EventosDeTeste.Agora, Guid.NewGuid);
        await repositorio.Salvar(ocorrencia, 0, null, CancellationToken.None);
        using var cliente = Cliente();
        var corpo = await cliente.GetFromJsonAsync<JsonObject>($"/api/v1/chamadas/{Fapi.ToUpperInvariant()}", TestContext.Current.CancellationToken);
        Assert.Equal(ocorrencia.Id.ToString(), Assert.Single(corpo!["ocorrencias"]!.AsArray())!["id"]!.GetValue<string>());
    }
}
