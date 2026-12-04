using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace Pcm.Testes.Unidade.Desempenho;

/// <summary>As rotas P-11 (contracts/api.md da spec 002), com o desempenho na memória.</summary>
public sealed class RotasTests : IDisposable
{
    private static readonly Guid Alfa = Guid.Parse(EventosDeTeste.BancoAlfa);
    private const string Endpoint = "/open-banking/accounts/v2/accounts/{accountId}/balances";
    private readonly FabricaDoPcm _fabrica = new("api");

    public RotasTests()
    {
        var hoje = EventosDeTeste.Agora;
        var chamadas = _fabrica.Desempenho.Chamadas;
        // Hoje: um endpoint lento e um desconhecido; ontem e no mês passado, conformes.
        chamadas.AddRange(Enumerable.Range(1, 20).Select(i => new ChamadaMedida(Alfa, Endpoint, "GET", "v2", "alta", hoje.AddMinutes(-i), 200, "response", 1_000 + (i * 100))));
        chamadas.Add(new ChamadaMedida(Alfa, Endpoint, "GET", "v2", "alta", hoje.AddMinutes(-3), 503, "response", 50, ErrorCode: "SERVICE_UNAVAILABLE"));
        chamadas.Add(new ChamadaMedida(Alfa, Endpoint, "GET", "v2", "alta", hoje.AddMinutes(-4), 429, "response", 50));
        chamadas.Add(new ChamadaMedida(Alfa, Endpoint, "GET", "v2", "alta", hoje.AddMinutes(-5), 404, "response", 50));
        chamadas.Add(new ChamadaMedida(Alfa, Endpoint, "GET", "v2", "alta", hoje.AddMinutes(-6), null, "cancelled-before-send", 0));
        chamadas.Add(new ChamadaMedida(Alfa, "", "GET", "", "", hoje.AddMinutes(-2), 200, "response", 100));
        chamadas.Add(new ChamadaMedida(Alfa, Endpoint, "GET", "v2", "alta", hoje.AddDays(-1), 200, "response", 300));
        chamadas.Add(new ChamadaMedida(Alfa, Endpoint, "GET", "v2", "alta", hoje.AddMonths(-1), 200, "response", 300));
    }

    public void Dispose() => _fabrica.Dispose();

    private async Task<(HttpStatusCode Status, JsonObject Corpo)> Obter(string caminho)
    {
        using var cliente = _fabrica.CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", EventosDeTeste.Token);
        var resposta = await cliente.GetAsync(new Uri(caminho, UriKind.Relative), TestContext.Current.CancellationToken);
        return (resposta.StatusCode, (await resposta.Content.ReadFromJsonAsync<JsonObject>(TestContext.Current.CancellationToken))!);
    }

    private static string Grupo => $"transmissora={EventosDeTeste.BancoAlfa}&endpoint={Uri.EscapeDataString(Endpoint)}&metodo=GET&versao=v2";

    [Fact]
    public async Task Transmissoras_do_mes_corrente_e_de_um_mes_fechado()
    {
        var (status, corpo) = await Obter("/api/v1/desempenho/transmissoras");
        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("provisorio", corpo["situacao"]!.GetValue<string>());
        var alfa = Assert.Single(corpo["itens"]!.AsArray())!;
        Assert.Equal(26, alfa["chamadas"]!.GetValue<long>());
        Assert.Equal(1, alfa["naoConformes"]!.GetValue<int>());
        Assert.Equal(Endpoint, alfa["piorP95"]!["endpoint"]!.GetValue<string>());
        Assert.Equal(1, alfa["limites"]!["429"]!.GetValue<long>());

        var (_, passado) = await Obter("/api/v1/desempenho/transmissoras?mes=2026-11");
        Assert.Equal("fechado", passado["situacao"]!.GetValue<string>());
        Assert.Equal(1, passado["itens"]![0]!["conformes"]!.GetValue<int>());
    }

    [Fact]
    public async Task Endpoints_com_o_pior_primeiro_e_a_faixa_de_dias()
    {
        var (_, corpo) = await Obter($"/api/v1/desempenho/endpoints?mes=2026-12&transmissora={EventosDeTeste.BancoAlfa}");
        var itens = corpo["itens"]!.AsArray();
        Assert.Equal(2, itens.Count);
        Assert.Equal(Endpoint, itens[0]!["endpoint"]!.GetValue<string>());
        Assert.Equal("nao-conforme", itens[0]!["situacaoDoMes"]!.GetValue<string>());
        Assert.Equal(["conforme", "nao-conforme"], itens[0]!["dias"]!.AsArray().Select(d => d!["situacaoDoTempo"]!.GetValue<string>()));
        Assert.Equal("", itens[1]!["endpoint"]!.GetValue<string>());
        Assert.Equal("sem-sla", itens[1]!["dias"]![0]!["situacaoDoTempo"]!.GetValue<string>());

        var (_, outra) = await Obter($"/api/v1/desempenho/endpoints?transmissora={Guid.NewGuid()}");
        Assert.Empty(outra["itens"]!.AsArray());
    }

    [Fact]
    public async Task Dias_e_horas_de_um_endpoint()
    {
        var (_, dias) = await Obter($"/api/v1/desempenho/dias?mes=2026-12&{Grupo}");
        var hoje = dias["itens"]![1]!;
        Assert.Equal("2026-12-04", hoje["dia"]!.GetValue<string>());
        Assert.Equal("provisorio", hoje["situacao"]!.GetValue<string>());
        Assert.Equal("fechado", dias["itens"]![0]!["situacao"]!.GetValue<string>());
        Assert.Equal(["VAL-65"], hoje["validacoes"]!.AsArray().Select(v => v!.GetValue<string>()));
        Assert.Equal(1, hoje["recusas"]!.GetValue<long>());

        var (_, horas) = await Obter($"/api/v1/desempenho/horas?dia=2026-12-04&{Grupo}");
        Assert.Equal(24, horas["itens"]!.AsArray().Count);
        Assert.Equal(1, horas["itens"]![11]!["erros"]!.GetValue<long>());
        Assert.Null(horas["itens"]![0]!["p95"]);
    }

    [Fact]
    public async Task Erros_agrupados_com_tipo_e_ainda_acontecendo()
    {
        var de = Uri.EscapeDataString(EventosDeTeste.Texto(EventosDeTeste.Agora.AddHours(-1)));
        var ate = Uri.EscapeDataString(EventosDeTeste.Texto(EventosDeTeste.Agora));
        var (_, corpo) = await Obter($"/api/v1/desempenho/erros?de={de}&ate={ate}&transmissora={EventosDeTeste.BancoAlfa}&endpoint={Uri.EscapeDataString(Endpoint)}&metodo=GET");
        var tipos = corpo["itens"]!.AsArray().ToDictionary(i => i!["statusCode"]?.GetValue<int>() ?? 0, i => i!["tipo"]!.GetValue<string>());
        Assert.Equal(new Dictionary<int, string> { [503] = "erro", [429] = "limite", [404] = "recusa" }, tipos);
        Assert.True(corpo["itens"]!.AsArray().All(i => i!["aindaAcontecendo"]!.GetValue<bool>()));
        Assert.Equal("SERVICE_UNAVAILABLE", corpo["itens"]!.AsArray().Single(i => i!["statusCode"]!.GetValue<int>() == 503)!["errorCode"]!.GetValue<string>());
        Assert.Null(corpo["itens"]!.AsArray().Single(i => i!["statusCode"]!.GetValue<int>() == 404)!["errorCode"]);
    }

    [Theory]
    [InlineData("statusCode=503", 1)]
    [InlineData("errorCode=SERVICE_UNAVAILABLE", 1)]
    [InlineData("outcome=cancelled-before-send", 1)]
    [InlineData("lentas=true", 5)]
    public async Task Evidencias_por_filtro(string filtro, int quantidade)
    {
        var (status, corpo) = await Obter($"/api/v1/desempenho/evidencias?dia=2026-12-04&{Grupo}&{filtro}");
        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal(quantidade, corpo["itens"]!.AsArray().Count);
    }

    [Theory]
    [InlineData("/api/v1/desempenho/transmissoras?mes=12-2026", "mes")]
    [InlineData("/api/v1/desempenho/endpoints", "transmissora")]
    [InlineData("/api/v1/desempenho/endpoints?transmissora=x", "transmissora")]
    [InlineData("/api/v1/desempenho/dias?transmissora=bbbbbbbb-0000-4000-8000-00000000000b", "endpoint")]
    [InlineData("/api/v1/desempenho/horas?dia=ontem&transmissora=bbbbbbbb-0000-4000-8000-00000000000b&endpoint=&metodo=GET&versao=v2", "dia")]
    [InlineData("/api/v1/desempenho/horas?transmissora=bbbbbbbb-0000-4000-8000-00000000000b&endpoint=&metodo=GET&versao=v2", "dia")]
    [InlineData("/api/v1/desempenho/erros?de=x&ate=2026-12-04T00:00:00Z&transmissora=bbbbbbbb-0000-4000-8000-00000000000b", "de")]
    [InlineData("/api/v1/desempenho/erros?de=2026-01-01T00:00:00Z&ate=2026-12-04T00:00:00Z&transmissora=bbbbbbbb-0000-4000-8000-00000000000b", "ate")]
    [InlineData("/api/v1/desempenho/evidencias?dia=2026-12-04&transmissora=bbbbbbbb-0000-4000-8000-00000000000b&endpoint=&metodo=GET&versao=v2", "filtro")]
    [InlineData("/api/v1/desempenho/evidencias?dia=2026-12-04&transmissora=bbbbbbbb-0000-4000-8000-00000000000b&endpoint=&metodo=GET&versao=v2&statusCode=x", "statusCode")]
    public async Task Parametro_invalido_recebe_422(string caminho, string campo)
    {
        var (status, corpo) = await Obter(caminho);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, status);
        Assert.Contains(campo, corpo["errors"]!.AsArray().Select(e => e!["campo"]!.GetValue<string>()));
    }

    [Fact]
    public async Task Chamada_desconhecida_recebe_404()
    {
        var (status, _) = await Obter($"/api/v1/chamadas/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.NotFound, status);
        Assert.Equal(HttpStatusCode.NotFound, (await Obter("/api/v1/chamadas/nao-e-uuid")).Status);
    }
}
