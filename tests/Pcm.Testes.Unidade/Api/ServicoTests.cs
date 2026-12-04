using System.Diagnostics.Metrics;
using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Pcm.Dominio.Consulta;
using Pcm.Servico;
using Pcm.Servico.Api;
using Pcm.Servico.Armazenamento;
using Pcm.Servico.Ingestao;
using Pcm.Servico.Participantes;

namespace Pcm.Testes.Unidade.Api;

/// <summary>As peças do serviço que não precisam de infraestrutura: a linha da tabela, a SQL e a sincronização.</summary>
public sealed class ServicoTests
{
    private sealed class Medidores : IMeterFactory
    {
        public Meter Create(MeterOptions options) => new(options);

        public void Dispose()
        {
        }
    }

    private static MetricasDoPcm Metricas() => new(new Medidores());

    private static byte[] Bytes(JsonObject evento) => Encoding.UTF8.GetBytes(evento.ToJsonString());

    [Fact]
    public void Linha_tem_os_nomes_do_modelo_e_vazio_vira_nulo()
    {
        var evento = EventosDeTeste.Chamada();
        evento["endpoint"] = "";
        evento["receivedAt"] = "2026-12-04T11:34:02.000Z";
        evento["documentHash"] = new string('A', 64);
        var linha = GravacaoDasMedicoes.Linha(Bytes(evento), EventosDeTeste.Agora)!;
        Assert.Equal("2026-12-04 11:34:00.000", linha["timestamp"]!.GetValue<string>());
        Assert.Equal("2026-12-04 11:34:02.000", linha["received_at"]!.GetValue<string>());
        Assert.Null(linha["endpoint"]);
        Assert.Equal(new string('a', 64), linha["document_hash"]!.GetValue<string>());
        Assert.Equal("{\"consentId\":\"urn:bancoalfa:C1DD33123\"}", linha["additional_info"]!.GetValue<string>());
        Assert.False(linha["atrasado"]!.GetValue<bool>());
        Assert.False(linha["unknown_endpoint"]!.GetValue<bool>());
    }

    [Fact]
    public void Evento_com_mais_de_7_dias_fica_atrasado_e_sem_chegada_usa_agora()
    {
        var evento = EventosDeTeste.Chamada(EventosDeTeste.Agora.AddDays(-8));
        evento.Remove("producedAt");
        evento.Remove("attempt");
        evento.Remove("additionalInfo");
        var linha = GravacaoDasMedicoes.Linha(Bytes(evento), EventosDeTeste.Agora)!;
        Assert.True(linha["atrasado"]!.GetValue<bool>());
        Assert.Equal("2026-12-04 11:34:00.000", linha["received_at"]!.GetValue<string>());
        Assert.Equal(1, linha["attempt"]!.GetValue<long>());
        Assert.Equal("{}", linha["additional_info"]!.GetValue<string>());
    }

    [Theory]
    [InlineData("não é json")]
    [InlineData("[1]")]
    [InlineData("{\"eventId\":\"x\"}")]
    [InlineData("{\"timestamp\":\"2026-12-04T00:00:00Z\"}")]
    public void Mensagem_malformada_e_pulada(string texto) =>
        Assert.Null(GravacaoDasMedicoes.Linha(Encoding.UTF8.GetBytes(texto), EventosDeTeste.Agora));

    [Fact]
    public async Task Gravacao_insere_as_validas_e_conta_as_malformadas()
    {
        var gravador = new GravadorEmMemoria();
        using var metricas = Metricas();
        var gravacao = new GravacaoDasMedicoes(gravador, metricas, new FakeTimeProvider(EventosDeTeste.Agora));
        var resumo = await gravacao.Gravar([Bytes(EventosDeTeste.Chamada()), [1, 2]], TestContext.Current.CancellationToken);
        Assert.Equal((1, 1), resumo);
        Assert.Single(gravador.Linhas);
    }

    [Fact]
    public void Sql_usa_parametros_e_cursor()
    {
        var criterio = new CriterioDaConsulta(
            TipoDeCriterio.AccountHashes, [new string('a', 64)], EventosDeTeste.Agora.AddDays(-1), EventosDeTeste.Agora, "CLIENT", 10,
            new PosicaoDoCursor(EventosDeTeste.Agora, Guid.Empty));
        var (sql, parametros) = LeituraNoClickHouse.Sql("pcm", criterio);
        Assert.Contains("FROM pcm.eventos_medicao FINAL", sql, StringComparison.Ordinal);
        Assert.Contains("account_hash IN {valores:Array(FixedString(64))}", sql, StringComparison.Ordinal);
        Assert.Contains("role = {role:String}", sql, StringComparison.Ordinal);
        Assert.DoesNotContain(new string('a', 64), sql, StringComparison.Ordinal);
        Assert.Equal("11", parametros["limite"]);
        Assert.Equal("2026-12-04 11:34:00.000", parametros["cursorTimestamp"]);

        Assert.Contains("consent_id = {valor:String}", LeituraNoClickHouse.Sql("pcm", criterio with { Tipo = TipoDeCriterio.ConsentId, Role = null, Depois = null }).Sql, StringComparison.Ordinal);
        Assert.Contains("fapi_interaction_id = {valor:UUID}", LeituraNoClickHouse.Sql("pcm", criterio with { Tipo = TipoDeCriterio.FapiInteractionId }).Sql, StringComparison.Ordinal);
        Assert.Contains("document_hash IN", LeituraNoClickHouse.Sql("pcm", criterio with { Tipo = TipoDeCriterio.DocumentHashes }).Sql, StringComparison.Ordinal);
    }

    [Fact]
    public void Migracoes_criam_o_banco_e_a_tabela_com_a_retencao()
    {
        var sqls = Migracoes.Todas("pcm", 90);
        Assert.Equal("CREATE DATABASE IF NOT EXISTS pcm", sqls[0]);
        Assert.Contains("ReplacingMergeTree(received_at)", sqls[1], StringComparison.Ordinal);
        Assert.Contains("INTERVAL 90 DAY", sqls[1], StringComparison.Ordinal);
    }

    [Fact]
    public void Opcoes_dizem_os_papeis_e_os_fluxos()
    {
        var opcoes = new OpcoesDoPcm { Papeis = "ingestor, api" };
        Assert.True(opcoes.Tem("API"));
        Assert.False(opcoes.Tem("worker"));
        Assert.True(opcoes.Ingestor.PodeEscrever("coletor", "chamada.capturada"));
        Assert.Equal("token", opcoes.Ingestor.ProdutoresOuPadrao("token")["coletor"]);
    }

    private sealed class ColetorFalso(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Pedidos { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Pedidos.Add(request);
            return Task.FromResult(responder(request));
        }
    }

    private static HttpResponseMessage Json(string json) => new(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    private static (SincronizadorDoColetor, ParticipantesEmMemoria, ColetorFalso) Sincronizador(Func<HttpRequestMessage, HttpResponseMessage> responder, Uri? url)
    {
        var coletor = new ColetorFalso(responder);
        var repositorio = new ParticipantesEmMemoria();
        var opcoes = new OpcoesDoPcm
        {
            Coletor = new OpcoesDoColetor { Url = url, Token = "t" },
            Participantes = new OpcoesDosParticipantes { InstituicaoPropria = new OpcoesDaInstituicaoPropria { OrganisationId = Guid.Parse(EventosDeTeste.InstituicaoA) } },
        };
#pragma warning disable CA2000 // O HttpClient fica com o sincronizador, como no AddHttpClient.
        var sincronizador = new SincronizadorDoColetor(new HttpClient(coletor), opcoes, repositorio, Metricas(), new FakeTimeProvider(EventosDeTeste.Agora), NullLogger<SincronizadorDoColetor>.Instance);
#pragma warning restore CA2000
        return (sincronizador, repositorio, coletor);
    }

    [Fact]
    public async Task Sincronizacao_pagina_o_Coletor_e_grava_a_instituicao()
    {
        var segunda = Guid.NewGuid();
        var (sincronizador, repositorio, coletor) = Sincronizador(
            p => p.RequestUri!.Query.Contains("cursor=c2", StringComparison.Ordinal)
                ? Json($"{{\"itens\":[{{\"organisationId\":\"{segunda}\",\"nome\":\"Banco Beta\",\"ativa\":false}}]}}")
                : Json($"{{\"itens\":[{{\"organisationId\":\"{EventosDeTeste.BancoAlfa}\",\"nome\":\"Banco Alfa\"}},{{\"organisationId\":\"x\",\"nome\":\"y\"}}],\"proximoCursor\":\"c2\"}}"),
            new Uri("http://coletor:8080"));
        Assert.True(await sincronizador.Sincronizar(TestContext.Current.CancellationToken));
        Assert.Equal(3, (await repositorio.Listar(null, 10, TestContext.Current.CancellationToken)).Count);
        Assert.Equal("Banco Beta", (await repositorio.Obter(segunda, TestContext.Current.CancellationToken))!.Nome);
        Assert.Equal("Bearer t", coletor.Pedidos[0].Headers.Authorization!.ToString());
        Assert.Equal("/api/v1/transmissoras", coletor.Pedidos[0].RequestUri!.AbsolutePath);
        sincronizador.Dispose();
    }

    [Fact]
    public async Task Coletor_fora_do_ar_mantem_o_cadastro()
    {
        var (sincronizador, repositorio, _) = Sincronizador(_ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable), new Uri("http://coletor:8080/"));
        await repositorio.Gravar([Pcm.Dominio.Participantes.Participante.DoColetor(Guid.Parse(EventosDeTeste.BancoAlfa), "Banco Alfa", EventosDeTeste.Agora)], TestContext.Current.CancellationToken);
        Assert.False(await sincronizador.Sincronizar(TestContext.Current.CancellationToken));
        Assert.Equal(2, (await repositorio.Listar(null, 10, TestContext.Current.CancellationToken)).Count);
        sincronizador.Dispose();
    }

    [Fact]
    public async Task Sem_url_do_Coletor_grava_so_a_instituicao()
    {
        var (sincronizador, repositorio, _) = Sincronizador(_ => throw new InvalidOperationException(), null);
        Assert.False(await sincronizador.Sincronizar(TestContext.Current.CancellationToken));
        var unico = Assert.Single(await repositorio.Listar(null, 10, TestContext.Current.CancellationToken));
        Assert.Equal("Instituição A", unico.Nome);
        sincronizador.Dispose();
    }
}
