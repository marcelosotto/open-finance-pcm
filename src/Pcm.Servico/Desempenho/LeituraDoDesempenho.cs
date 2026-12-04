using System.Globalization;
using System.Text.Json.Nodes;
using Pcm.Dominio.Desempenho;
using Pcm.Servico.Armazenamento;
using static Pcm.Servico.Desempenho.ConsultasDoDesempenho;

namespace Pcm.Servico.Desempenho;

/// <summary>Uma hora de um endpoint (UI12): as contagens por minuto e o P95 da hora.</summary>
public sealed record HoraBruta(int Hora, IReadOnlyList<ContagemDoMinuto> Contagens, long? P95);

/// <summary>Uma chamada de exemplo (RN58).</summary>
public sealed record Evidencia(string FapiInteractionId, DateTimeOffset Timestamp, int? StatusCode, string Outcome, long ProcessTimespan, long Attempt, string? CorrelationId);

/// <summary>As leituras da API P-11 (contracts/api.md da spec 002).</summary>
public interface ILeituraDoDesempenho
{
    Task<IReadOnlyList<LinhaDoDesempenho>> Dias(DateOnly de, DateOnly ate, Guid? transmissora, CancellationToken cancelamento);

    Task<IReadOnlyList<HoraBruta>> Horas(DateOnly dia, GrupoDoEndpoint grupo, CancellationToken cancelamento);

    Task<IReadOnlyList<GrupoBrutoDeErro>> Erros(DateTimeOffset de, DateTimeOffset ate, Guid transmissora, string? endpoint, string? metodo, CancellationToken cancelamento);

    Task<IReadOnlyList<Evidencia>> Evidencias(DateOnly dia, GrupoDoEndpoint grupo, FiltroDeEvidencia filtro, CancellationToken cancelamento);
}

/// <summary>As leituras no ClickHouse.</summary>
public sealed class LeituraDoDesempenhoNoClickHouse(ClienteClickHouse cliente) : ILeituraDoDesempenho
{
    public async Task<IReadOnlyList<LinhaDoDesempenho>> Dias(DateOnly de, DateOnly ate, Guid? transmissora, CancellationToken cancelamento)
    {
        var (sql, parametros) = ConsultasDoDesempenho.Dias(cliente.Banco, de, ate, transmissora);
        var linhas = await cliente.Consultar(sql, parametros, cancelamento).ConfigureAwait(false);
        return [.. linhas.Select(LinhaDoDia)];
    }

    public async Task<IReadOnlyList<HoraBruta>> Horas(DateOnly dia, GrupoDoEndpoint grupo, CancellationToken cancelamento)
    {
        var (sqlContagens, pContagens) = Contagens(cliente.Banco, dia, grupo);
        var (sqlP95, pP95) = P95(cliente.Banco, dia, porTransmissora: false, porHora: true, grupo);
        var contagens = (await cliente.Consultar(sqlContagens, pContagens, cancelamento).ConfigureAwait(false)).Select(Contagem).ToList();
        var p95 = (await cliente.Consultar(sqlP95, pP95, cancelamento).ConfigureAwait(false))
            .ToDictionary(l => (int)Numero(l, "hora")!.Value, l => Numero(l, "p95"));
        return [.. Enumerable.Range(0, 24).Select(h => new HoraBruta(h, [.. contagens.Where(c => c.Contagem.Minuto.Hour == h).Select(c => c.Contagem)], p95.GetValueOrDefault(h)))];
    }

    public async Task<IReadOnlyList<GrupoBrutoDeErro>> Erros(DateTimeOffset de, DateTimeOffset ate, Guid transmissora, string? endpoint, string? metodo, CancellationToken cancelamento)
    {
        var (sql, parametros) = ConsultasDoDesempenho.Erros(cliente.Banco, de, ate, transmissora, endpoint, metodo);
        var linhas = await cliente.Consultar(sql, parametros, cancelamento).ConfigureAwait(false);
        return [.. linhas.Select(l => new GrupoBrutoDeErro(
            (int?)Numero(l, "status_code"), Texto(l, "error_code"), Texto(l, "outcome"), Numero(l, "tempo_valido") == 1,
            Numero(l, "ocorrencias") ?? 0, Instante(l, "primeira"), Instante(l, "ultima")))];
    }

    public async Task<IReadOnlyList<Evidencia>> Evidencias(DateOnly dia, GrupoDoEndpoint grupo, FiltroDeEvidencia filtro, CancellationToken cancelamento)
    {
        var (sql, parametros) = ConsultasDoDesempenho.Evidencias(cliente.Banco, dia, grupo, filtro);
        var linhas = await cliente.Consultar(sql, parametros, cancelamento).ConfigureAwait(false);
        return [.. linhas.Select(l => new Evidencia(
            Texto(l, "fapi"), Instante(l, "quando"), (int?)Numero(l, "status_code"), Texto(l, "outcome"),
            Numero(l, "process_timespan") ?? 0, Numero(l, "attempt") ?? 1, Texto(l, "correlation_id") is { Length: > 0 } c ? c : null))];
    }

    /// <summary>Uma linha de <c>desempenho_dia</c> no modelo do domínio.</summary>
    public static LinhaDoDesempenho LinhaDoDia(JsonObject l)
    {
        ArgumentNullException.ThrowIfNull(l);
        long N(string campo) => Numero(l, campo) ?? 0;
        var totais = new Totais(
            N("chamadas"), N("sucessos"), N("erros"), N("recusas"), N("excluidas"),
            N("limite_429"), N("limite_423"), N("limite_529"), N("status_202"), (int)N("minutos_com_valor"), Real(l, "disponibilidade"));
        var grupo = new GrupoDoEndpoint(Guid.Parse(Texto(l, "transmissora")), Texto(l, "endpoint"), Texto(l, "http_method"), Texto(l, "versao"));
        var dia = DateOnly.ParseExact(Texto(l, "dia_texto"), "yyyy-MM-dd", CultureInfo.InvariantCulture);
        return new LinhaDoDesempenho(Texto(l, "nivel"), grupo, new DiaDeDesempenho(dia, totais, Numero(l, "p95"), N("chamadas_p95"), Texto(l, "frequency_class")));
    }

    /// <summary>Uma linha da consulta de contagens: o grupo e a contagem do minuto.</summary>
    public static (GrupoDoEndpoint Grupo, ContagemDoMinuto Contagem) Contagem(JsonObject l)
    {
        ArgumentNullException.ThrowIfNull(l);
        var grupo = new GrupoDoEndpoint(Guid.Parse(Texto(l, "transmissora")), Texto(l, "ep"), Texto(l, "metodo"), Texto(l, "versao"));
        return (grupo, new ContagemDoMinuto(Instante(l, "minuto"), (int?)Numero(l, "status_code"), Texto(l, "outcome"), Numero(l, "tempo_valido") == 1, Numero(l, "quantidade") ?? 0));
    }
}
