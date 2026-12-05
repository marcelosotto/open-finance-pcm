using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Pcm.Dominio.Desempenho;
using Pcm.Servico.Armazenamento;
using Pcm.Servico.Desempenho;

namespace Pcm.Testes.Integracao;

/// <summary>
/// O desempenho no ClickHouse (spec 002, T011): o SQL tem de dar o mesmo que as regras do domínio aplicadas na memória,
/// o reenvio não muda número e o evento atrasado recalcula o dia.
/// </summary>
public sealed class DesempenhoTests(Infraestrutura infra)
{
    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;
    private static readonly Guid Alfa = Guid.Parse(EventosDeTeste.BancoAlfa);
    private const string Endpoint = "/open-banking/accounts/v2/accounts/{accountId}/balances";

    private static JsonObject Evento(ChamadaMedida c)
    {
        var e = EventosDeTeste.Chamada(c.Timestamp, c.FapiInteractionId, c.StatusCode);
        e["eventId"] = c.FapiInteractionId; // o mesmo evento reenviado tem o mesmo eventId
        e["serverOrgId"] = c.Transmissora.ToString();
        e["endpoint"] = c.Endpoint;
        e["unknownEndpoint"] = c.Endpoint.Length == 0;
        e["httpMethod"] = c.HttpMethod;
        e["apiVersion"] = c.ApiVersion;
        e["frequencyClass"] = c.FrequencyClass;
        e["outcome"] = c.Outcome;
        e["processTimespan"] = Math.Max(1, c.ProcessTimespan);
        e["source"] = c.Source;
        e["additionalInfo"] = c.ErrorCode.Length > 0 ? new JsonObject { ["errorCodes"] = new JsonArray(c.ErrorCode) } : new JsonObject();
        return e;
    }

    private static async Task Enviar(HttpClient cliente, IEnumerable<ChamadaMedida> chamadas)
    {
        var json = new JsonArray([.. chamadas.Select(c => (JsonNode)Evento(c))]).ToJsonString();
        var resposta = await IngestaoPontaAPontaTests.EnviarComoOColetor(cliente, json);
        Assert.Equal(HttpStatusCode.Accepted, resposta.StatusCode);
        Assert.Empty((await resposta.Content.ReadFromJsonAsync<JsonObject>(Cancelamento))!["rejected"]!.AsArray());
    }

    private static async Task<long> Contar(ClienteClickHouse cliente, string banco) =>
        ClienteClickHouse.Inteiro((await cliente.Consultar($"SELECT count() AS n FROM {banco}.eventos_medicao FINAL", new Dictionary<string, string>(), Cancelamento))[0]["n"]);

    private static async Task Esperar(Func<Task<bool>> condicao)
    {
        var limite = DateTime.UtcNow.AddSeconds(60);
        while (!await condicao() && DateTime.UtcNow < limite)
        {
            await Task.Delay(300, Cancelamento);
        }

        Assert.True(await condicao());
    }

    [Fact]
    public async Task Sql_da_o_mesmo_que_o_dominio_e_e_repetivel()
    {
        var banco = "pcm_" + Guid.NewGuid().ToString("N")[..10];
        var hoje = DateTimeOffset.FromUnixTimeMilliseconds(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        var dia = DateOnly.FromDateTime(hoje.UtcDateTime);
        var inicio = new DateTimeOffset(dia.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero).AddHours(1);
        var aleatorio = new Random(7);
        var chamadas = Enumerable.Range(0, 400).Select(i =>
        {
            var status = (i % 40) switch { 0 => 503, 1 => 429, 2 => 404, 3 => 408, 4 => 202, 5 => (int?)null, _ => 200 };
            var outcome = status switch { null => "connection-failure", 408 => "timeout", _ => "response" };
            return new ChamadaMedida(Alfa, i % 7 == 0 ? "" : Endpoint, "GET", i % 7 == 0 ? "" : "v2", i % 7 == 0 ? "" : "alta",
                inicio.AddMinutes(aleatorio.Next(0, 120)), status, outcome, aleatorio.Next(100, 4_000), i % 50 == 0 ? "carga" : "coleta",
                ErrorCode: status == 503 ? "SERVICE_UNAVAILABLE" : "");
        }).ToList();
        var memoria = new DesempenhoEmMemoria();
        memoria.Chamadas.AddRange(chamadas);

        await using var fabrica = new FabricaReal(infra, banco, "ingestor,worker,api");
        using var cliente = fabrica.Cliente();
        var clickhouse = fabrica.Services.GetRequiredService<ClienteClickHouse>();
        await Enviar(cliente, chamadas);
        await Enviar(cliente, chamadas.Take(50));
        await Esperar(async () => await Contar(clickhouse, banco) == chamadas.Count);

        var calculo = fabrica.Services.GetRequiredService<CalculoDoDesempenho>();
        Assert.Contains(dia, await calculo.Rodar(Cancelamento));
        var leitura = fabrica.Services.GetRequiredService<ILeituraDoDesempenho>();
        var noBanco = await leitura.Dias(dia, dia, Alfa, Cancelamento);
        var esperado = await memoria.Dias(dia, dia, Alfa, Cancelamento);
        Assert.Equal(esperado.Count, noBanco.Count);
        foreach (var linha in esperado)
        {
            var real = noBanco.Single(l => l.Nivel == linha.Nivel && l.Grupo == linha.Grupo);
            Assert.Equal(linha.Dia.Totais with { Disponibilidade = null }, real.Dia.Totais with { Disponibilidade = null });
            Assert.Equal(linha.Dia.Totais.Disponibilidade!.Value, real.Dia.Totais.Disponibilidade!.Value, 10);
            Assert.Equal((linha.Dia.P95, linha.Dia.ChamadasDoP95), (real.Dia.P95, real.Dia.ChamadasDoP95));
            Assert.Equal(linha.Nivel == "endpoint" ? linha.Dia.FrequencyClass : "", real.Dia.FrequencyClass);
        }

        var grupo = new GrupoDoEndpoint(Alfa, Endpoint, "GET", "v2");
        var horasNoBanco = await leitura.Horas(dia, grupo, Cancelamento);
        var horasEsperadas = await memoria.Horas(dia, grupo, Cancelamento);
        Assert.Equal(horasEsperadas.Select(h => (h.Hora, Totais.De(h.Contagens).Chamadas, h.P95)), horasNoBanco.Select(h => (h.Hora, Totais.De(h.Contagens).Chamadas, h.P95)));

        var errosNoBanco = await leitura.Erros(inicio, inicio.AddHours(3), Alfa, null, null, Cancelamento);
        var errosEsperados = await memoria.Erros(inicio, inicio.AddHours(3), Alfa, null, null, Cancelamento);
        Assert.Equal(
            errosEsperados.Select(e => (e.StatusCode, e.ErrorCode, e.Outcome, e.Ocorrencias)).Order(),
            errosNoBanco.Select(e => (e.StatusCode, e.ErrorCode, e.Outcome, e.Ocorrencias)).Order());

        foreach (var filtro in new[] { new FiltroDeEvidencia(null, null, null, true), new FiltroDeEvidencia(null, null, null, false, Erros: true), new FiltroDeEvidencia(503, null, null, false), new FiltroDeEvidencia(null, "SERVICE_UNAVAILABLE", null, false), new FiltroDeEvidencia(null, null, "connection-failure", false) })
        {
            var noBancoEvidencias = await leitura.Evidencias(dia, grupo, filtro, Cancelamento);
            var esperadas = await memoria.Evidencias(dia, grupo, filtro, Cancelamento);
            Assert.Equal(esperadas.Count, noBancoEvidencias.Count);
            if (filtro.Lentas)
            {
                Assert.Equal(esperadas.Select(e => e.ProcessTimespan), noBancoEvidencias.Select(e => e.ProcessTimespan));
            }
        }

        // Repetível: recalcular não muda nada; o atrasado de ontem faz o dia de ontem aparecer.
        await calculo.Recalcular(dia, Cancelamento);
        Assert.Equal(noBanco.Count, (await leitura.Dias(dia, dia, Alfa, Cancelamento)).Count);
        var ontem = new ChamadaMedida(Alfa, Endpoint, "GET", "v2", "alta", hoje.AddDays(-1), 200, "response", 500);
        await Enviar(cliente, [ontem]);
        await Esperar(async () => await Contar(clickhouse, banco) == chamadas.Count + 1);
        Assert.Contains(dia.AddDays(-1), await calculo.Rodar(Cancelamento));
        Assert.Contains(await leitura.Dias(dia.AddDays(-1), dia.AddDays(-1), Alfa, Cancelamento), l => l.Dia.P95 == 500);
    }
}
