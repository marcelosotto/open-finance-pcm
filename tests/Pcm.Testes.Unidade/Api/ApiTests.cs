using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Pcm.Dominio.Consulta;
using Pcm.Dominio.Participantes;
using Pcm.Servico.Participantes;

namespace Pcm.Testes.Unidade.Api;

/// <summary>A API para o BFF (contracts/api.md da spec 001), com a leitura e o cadastro em memória.</summary>
public sealed class ApiTests : IDisposable
{
    private readonly FabricaDoPcm _fabrica = new("api");

    public void Dispose() => _fabrica.Dispose();

    private HttpClient Cliente(string? token = EventosDeTeste.Token)
    {
        var cliente = _fabrica.CreateClient();
        if (token is not null)
        {
            cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        cliente.DefaultRequestHeaders.Add("X-Usuario", "julia");
        cliente.DefaultRequestHeaders.Add("X-Perfil", "engenharia");
        return cliente;
    }

    private async Task Cadastrar(params Participante[] participantes) =>
        await _fabrica.Services.GetRequiredService<IRepositorioDeParticipantes>().Gravar(participantes, TestContext.Current.CancellationToken);

    private static JsonObject Linha(string evento, string quando) => new()
    {
        ["event_id"] = evento,
        ["fapi_interaction_id"] = Guid.NewGuid().ToString(),
        ["received_fapi_interaction_id"] = null,
        ["role"] = "CLIENT",
        ["source"] = "coleta",
        ["timestamp"] = quando,
        ["process_timespan"] = 320,
        ["time_to_first_byte"] = "210",
        ["http_method"] = "GET",
        ["unknown_endpoint"] = false,
        ["path"] = "/p",
        ["family"] = "accounts",
        ["response_bytes"] = 10,
        ["status_code"] = 200,
        ["outcome"] = "response",
        ["status_origin"] = "counterparty",
        ["attempt"] = 1,
        ["client_org_id"] = EventosDeTeste.InstituicaoA,
        ["server_org_id"] = EventosDeTeste.BancoAlfa,
        ["additional_info"] = "{\"consentId\":\"urn:bancoalfa:C1DD33123\"}",
        ["document_hash"] = new string('a', 64),
        ["account_hash"] = null,
        ["hmac_key_version"] = "v1",
    };

    [Fact]
    public async Task Sem_token_401_e_com_outro_403_e_correlacao_volta()
    {
        using var sem = Cliente(token: null);
        var resposta = await sem.GetAsync(new Uri("/api/v1/participantes", UriKind.Relative), TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
        Assert.True(Guid.TryParse(resposta.Headers.GetValues("X-Correlation-Id").Single(), out _));

        using var outro = Cliente(token: "outro");
        using var pedido = new HttpRequestMessage(HttpMethod.Get, "/api/v1/participantes");
        pedido.Headers.Add("X-Correlation-Id", "abc-123");
        var recusada = await outro.SendAsync(pedido, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Forbidden, recusada.StatusCode);
        Assert.Equal("abc-123", recusada.Headers.GetValues("X-Correlation-Id").Single());
    }

    [Fact]
    public async Task Participantes_paginam_por_cursor()
    {
        var agora = EventosDeTeste.Agora;
        await Cadastrar(
            Participante.DoColetor(Guid.Parse(EventosDeTeste.BancoAlfa), "Banco Alfa", agora),
            Participante.DaConfiguracao(Guid.Parse(EventosDeTeste.InstituicaoA), "Instituição A", agora));
        using var cliente = Cliente();
        var primeira = await cliente.GetFromJsonAsync<JsonObject>("/api/v1/participantes?limite=1", TestContext.Current.CancellationToken);
        var item = Assert.Single(primeira!["itens"]!.AsArray())!;
        Assert.Equal(EventosDeTeste.InstituicaoA, item["organisationId"]!.GetValue<string>());
        Assert.Equal("receptora", item["papeis"]![0]!.GetValue<string>());
        var cursor = primeira["proximoCursor"]!.GetValue<string>();
        var segunda = await cliente.GetFromJsonAsync<JsonObject>($"/api/v1/participantes?limite=1&cursor={cursor}", TestContext.Current.CancellationToken);
        Assert.Equal("Banco Alfa", segunda!["itens"]![0]!["nome"]!.GetValue<string>());
        Assert.Null(segunda["proximoCursor"]);
    }

    [Theory]
    [InlineData("/api/v1/participantes?limite=0")]
    [InlineData("/api/v1/participantes?cursor=x")]
    public async Task Pedido_de_participantes_invalido_recebe_422(string caminho)
    {
        using var cliente = Cliente();
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await cliente.GetAsync(new Uri(caminho, UriKind.Relative), TestContext.Current.CancellationToken)).StatusCode);
    }

    [Fact]
    public async Task Participante_por_id_e_404_quando_falta()
    {
        await Cadastrar(Participante.DoColetor(Guid.Parse(EventosDeTeste.BancoAlfa), "Banco Alfa", EventosDeTeste.Agora));
        using var cliente = Cliente();
        var alfa = await cliente.GetFromJsonAsync<JsonObject>($"/api/v1/participantes/{EventosDeTeste.BancoAlfa}", TestContext.Current.CancellationToken);
        Assert.Equal("Banco Alfa", alfa!["nome"]!.GetValue<string>());
        foreach (var id in new[] { Guid.NewGuid().ToString(), "nao-e-uuid" })
        {
            var resposta = await cliente.GetAsync(new Uri($"/api/v1/participantes/{id}", UriKind.Relative), TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
            Assert.Equal("application/problem+json", resposta.Content.Headers.ContentType!.MediaType);
        }
    }

    [Fact]
    public async Task Consulta_devolve_medicao_com_prefixo_e_cursor()
    {
        _fabrica.Leitura.Linhas.Add(Linha(Guid.NewGuid().ToString(), "2026-12-04 11:00:00.000"));
        _fabrica.Leitura.Linhas.Add(Linha(Guid.NewGuid().ToString(), "2026-12-04 10:00:00.000"));
        using var cliente = Cliente();
        var resposta = await cliente.PostAsJsonAsync("/api/v1/chamadas/consultas", new
        {
            documentHashes = new[] { new { hash = new string('a', 64), hmacKeyVersion = "v1" } },
            de = "2026-12-01T00:00:00.000Z",
            ate = "2026-12-08T00:00:00.000Z",
            limite = 1,
        }, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var corpo = (await resposta.Content.ReadFromJsonAsync<JsonObject>(TestContext.Current.CancellationToken))!;
        var item = Assert.Single(corpo["itens"]!.AsArray())!;
        Assert.Equal("2026-12-04T11:00:00.000Z", item["timestamp"]!.GetValue<string>());
        Assert.Equal("aaaaaaaa", item["documentHashPrefixo"]!.GetValue<string>());
        Assert.Equal(210, item["timeToFirstByte"]!.GetValue<long>());
        Assert.Equal(EventosDeTeste.ConsentimentoAlfa, item["additionalInfo"]!["consentId"]!.GetValue<string>());
        Assert.DoesNotContain(new string('a', 64), corpo.ToJsonString(), StringComparison.Ordinal);
        Assert.NotNull(Cursor.Ler(corpo["proximoCursor"]!.GetValue<string>()));
        Assert.Equal(TipoDeCriterio.DocumentHashes, _fabrica.Leitura.Ultimo!.Tipo);
    }

    [Theory]
    [InlineData("{\"consentId\":\"c\",\"fapiInteractionId\":\"6f1c2d3e-0000-4000-8000-000000000001\",\"de\":\"2026-12-01T00:00:00Z\",\"ate\":\"2026-12-02T00:00:00Z\"}")]
    [InlineData("{\"consentId\":\"c\",\"de\":\"2026-01-01T00:00:00Z\",\"ate\":\"2026-12-02T00:00:00Z\"}")]
    [InlineData("{\"consentId\":5}")]
    [InlineData("{\"documentHashes\":\"x\"}")]
    [InlineData("{\"consentId\":\"c\",\"de\":\"ontem\"}")]
    [InlineData("[]")]
    [InlineData("não é json")]
    public async Task Consulta_invalida_recebe_422_com_errors(string corpo)
    {
        using var cliente = Cliente();
        using var conteudo = new StringContent(corpo, Encoding.UTF8, "application/json");
        var resposta = await cliente.PostAsync(new Uri("/api/v1/chamadas/consultas", UriKind.Relative), conteudo, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, resposta.StatusCode);
        var problema = await resposta.Content.ReadFromJsonAsync<JsonObject>(TestContext.Current.CancellationToken);
        Assert.NotEmpty(problema!["errors"]!.AsArray());
    }

    [Fact]
    public async Task Rota_das_specs_seguintes_recebe_501()
    {
        using var cliente = Cliente();
        var resposta = await cliente.GetAsync(new Uri("/api/v1/prazos/hoje", UriKind.Relative), TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NotImplemented, resposta.StatusCode);
    }

    [Fact]
    public async Task Contrato_e_publicado_no_swagger()
    {
        using var cliente = _fabrica.CreateClient();
        var yaml = await cliente.GetStringAsync(new Uri("/swagger/validador-pcm.yaml", UriKind.Relative), TestContext.Current.CancellationToken);
        Assert.Contains("/api/v1/chamadas/consultas", yaml, StringComparison.Ordinal);
    }
}
