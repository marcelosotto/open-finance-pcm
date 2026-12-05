using System.Globalization;
using System.Text.Json.Nodes;
using Pcm.Dominio.Desempenho;
using Pcm.Servico.Desempenho;

namespace Pcm.Testes;

/// <summary>Uma chamada medida, só com o que o desempenho usa.</summary>
internal sealed record ChamadaMedida(
    Guid Transmissora, string Endpoint, string HttpMethod, string ApiVersion, string FrequencyClass, DateTimeOffset Timestamp,
    int? StatusCode, string Outcome, long ProcessTimespan, string Source = "coleta", string Role = "CLIENT", string ErrorCode = "",
    string? Fapi = null, long Attempt = 1, string? CorrelationId = null)
{
    public string FapiInteractionId { get; } = Fapi ?? Guid.NewGuid().ToString();

    public GrupoDoEndpoint Grupo => new(Transmissora, Endpoint, HttpMethod, Classificacao.VersaoMajor(ApiVersion));

    public DateOnly Dia => DateOnly.FromDateTime(Timestamp.UtcDateTime);

    public bool Entra => Classificacao.EntraNoDesempenho(Role, Source);

    public ContagemDoMinuto Contagem() => new(
        new DateTimeOffset(Timestamp.Year, Timestamp.Month, Timestamp.Day, Timestamp.Hour, Timestamp.Minute, 0, TimeSpan.Zero),
        StatusCode, Outcome, ProcessTimespan > 0, 1);

    public bool Sucesso => Contagem().Classe == ClasseDaChamada.Sucesso;

    /// <summary>A linha como o ClickHouse devolve em <c>POST /chamadas/consultas</c>.</summary>
    public JsonObject LinhaDaConsulta() => new()
    {
        ["event_id"] = Guid.NewGuid().ToString(),
        ["fapi_interaction_id"] = FapiInteractionId,
        ["role"] = Role,
        ["source"] = Source,
        ["timestamp"] = Timestamp.UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture),
        ["process_timespan"] = ProcessTimespan,
        ["http_method"] = HttpMethod,
        ["endpoint"] = Endpoint,
        ["unknown_endpoint"] = Endpoint.Length == 0,
        ["path"] = "/p",
        ["api_version"] = ApiVersion,
        ["frequency_class"] = FrequencyClass,
        ["response_bytes"] = 0,
        ["status_code"] = StatusCode,
        ["outcome"] = Outcome,
        ["status_origin"] = "counterparty",
        ["attempt"] = Attempt,
        ["client_org_id"] = EventosDeTeste.InstituicaoA,
        ["server_org_id"] = Transmissora.ToString(),
        ["additional_info"] = "{}",
    };
}

/// <summary>
/// O desempenho calculado na memória com as regras do domínio, do mesmo jeito que o SQL faz no ClickHouse (o teste de
/// integração confere os dois).
/// </summary>
internal sealed class DesempenhoEmMemoria : ILeituraDoDesempenho
{
    public List<ChamadaMedida> Chamadas { get; } = [];

    private IEnumerable<ChamadaMedida> Validas => Chamadas.Where(c => c.Entra);

    private static long? P95(IEnumerable<ChamadaMedida> chamadas) => Percentil.P95(chamadas.Where(c => c.Sucesso).Select(c => c.ProcessTimespan));

    private static string Classe(IEnumerable<ChamadaMedida> chamadas) =>
        chamadas.GroupBy(c => c.FrequencyClass).OrderByDescending(g => g.Count()).Select(g => g.Key).FirstOrDefault() ?? string.Empty;

    private static DiaDeDesempenho Dia(DateOnly dia, IReadOnlyCollection<ChamadaMedida> chamadas, bool comClasse) =>
        new(dia, Totais.De(chamadas.Select(c => c.Contagem())), P95(chamadas), chamadas.Count(c => c.Sucesso), comClasse ? Classe(chamadas) : string.Empty);

    public Task<IReadOnlyList<LinhaDoDesempenho>> Dias(DateOnly de, DateOnly ate, Guid? transmissora, CancellationToken cancelamento)
    {
        var doPeriodo = Validas.Where(c => c.Dia >= de && c.Dia <= ate && (transmissora is null || c.Transmissora == transmissora)).ToList();
        var porEndpoint = doPeriodo.GroupBy(c => (c.Dia, c.Grupo))
            .Select(g => new LinhaDoDesempenho("endpoint", g.Key.Grupo, Dia(g.Key.Dia, [.. g], comClasse: true)));
        var porTransmissora = doPeriodo.GroupBy(c => (c.Dia, c.Transmissora))
            .Select(g => new LinhaDoDesempenho("transmissora", new GrupoDoEndpoint(g.Key.Transmissora, "", "", ""), Dia(g.Key.Dia, [.. g], comClasse: false)));
        return Task.FromResult<IReadOnlyList<LinhaDoDesempenho>>([.. porEndpoint, .. porTransmissora]);
    }

    public Task<IReadOnlyList<HoraBruta>> Horas(DateOnly dia, GrupoDoEndpoint grupo, CancellationToken cancelamento)
    {
        var doDia = Validas.Where(c => c.Dia == dia && c.Grupo == grupo).ToList();
        return Task.FromResult<IReadOnlyList<HoraBruta>>([.. Enumerable.Range(0, 24).Select(h =>
        {
            var daHora = doDia.Where(c => c.Timestamp.UtcDateTime.Hour == h).ToList();
            return new HoraBruta(h, [.. daHora.Select(c => c.Contagem())], P95(daHora));
        })]);
    }

    public Task<IReadOnlyList<GrupoBrutoDeErro>> Erros(DateTimeOffset de, DateTimeOffset ate, Guid transmissora, string? endpoint, string? metodo, CancellationToken cancelamento) =>
        Task.FromResult<IReadOnlyList<GrupoBrutoDeErro>>([.. Validas
            .Where(c => c.Transmissora == transmissora && c.Timestamp >= de && c.Timestamp < ate && !c.Sucesso
                && (endpoint is null || c.Endpoint == endpoint) && (metodo is null || c.HttpMethod == metodo))
            .GroupBy(c => (c.StatusCode, c.ErrorCode, c.Outcome, TempoValido: c.ProcessTimespan > 0))
            .Select(g => new GrupoBrutoDeErro(g.Key.StatusCode, g.Key.ErrorCode, g.Key.Outcome, g.Key.TempoValido, g.Count(), g.Min(c => c.Timestamp), g.Max(c => c.Timestamp)))]);

    public Task<IReadOnlyList<Evidencia>> Evidencias(DateOnly dia, GrupoDoEndpoint grupo, FiltroDeEvidencia filtro, CancellationToken cancelamento)
    {
        var doDia = Validas.Where(c => c.Dia == dia && c.Grupo == grupo);
        var escolhidas = filtro.Lentas
            ? doDia.Where(c => c.Sucesso).OrderByDescending(c => c.ProcessTimespan).ThenByDescending(c => c.Timestamp)
            : filtro.Erros ? doDia.Where(c => c.Contagem().Classe == ClasseDaChamada.Erro).OrderByDescending(c => c.Timestamp)
            : doDia.Where(c => filtro.StatusCode is { } s ? c.StatusCode == s : filtro.ErrorCode is { } e ? c.ErrorCode == e : c.Outcome == filtro.Outcome)
                .OrderByDescending(c => c.Timestamp);
        return Task.FromResult<IReadOnlyList<Evidencia>>([.. escolhidas.Take(5)
            .Select(c => new Evidencia(c.FapiInteractionId, c.Timestamp, c.StatusCode, c.Outcome, c.ProcessTimespan, c.Attempt, c.CorrelationId))]);
    }
}
