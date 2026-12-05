using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Pcm.Dominio.Desempenho;
using Pcm.Servico.Armazenamento;

namespace Pcm.Servico.Desempenho;

/// <summary>O grupo de um endpoint num dia: transmissora, endpoint (vazio é desconhecido), método e versão <i>major</i>.</summary>
public sealed record GrupoDoEndpoint(Guid Transmissora, string Endpoint, string HttpMethod, string Versao);

/// <summary>Uma linha de <c>desempenho_dia</c>: o nível (<c>endpoint</c> ou <c>transmissora</c>), o grupo e o dia.</summary>
public sealed record LinhaDoDesempenho(string Nivel, GrupoDoEndpoint Grupo, DiaDeDesempenho Dia);

/// <summary>O P95 e a classe de frequência de um grupo num período (dia ou hora).</summary>
public sealed record P95DoGrupo(long? P95, long Chamadas, string FrequencyClass);

/// <summary>Um grupo de não 2XX como sai do banco, antes da classificação do domínio (RN57).</summary>
public sealed record GrupoBrutoDeErro(int? StatusCode, string ErrorCode, string Outcome, bool TempoValido, long Ocorrencias, DateTimeOffset PrimeiraEm, DateTimeOffset UltimaEm);

/// <summary>O que pedir nas evidências (RN58): um status, um código, um <c>outcome</c> ou as mais lentas.</summary>
public sealed record FiltroDeEvidencia(int? StatusCode, string? ErrorCode, string? Outcome, bool Lentas, bool Erros = false);

/// <summary>
/// O SQL do desempenho (research R2 da spec 002): o banco deduplica (<c>FINAL</c>), recorta (RN48) e agrupa; quem
/// classifica é o domínio. Valores sempre como parâmetros.
/// </summary>
public static class ConsultasDoDesempenho
{
    public static string Versao => Classificacao.ExpressaoSqlDaVersao("api_version");

    /// <summary>O <c>errorCodes</c> como texto: a lista do reporte oficial (o que o Coletor manda) vira códigos separados por vírgula.</summary>
    public const string CodigoDeErro =
        "if(JSONType(additional_info, 'errorCodes') = 'Array', arrayStringConcat(JSONExtract(additional_info, 'errorCodes', 'Array(String)'), ','), ifNull(error_codes, ''))";

    /// <summary>Os dias (UTC) com evento chegado desde <paramref name="desde"/>.</summary>
    public static (string, Dictionary<string, string>) DiasTocados(string banco, DateTimeOffset desde) =>
        ($"SELECT DISTINCT toString(toDate(timestamp)) AS dia FROM {banco}.{Migracoes.TabelaDeMedicoes} WHERE received_at >= {{desde:DateTime64(3, 'UTC')}} AND {Classificacao.CondicaoSqlDoRecorte} ORDER BY dia",
         new() { ["desde"] = Data(desde) });

    /// <summary>As contagens por grupo, minuto, status, <c>outcome</c> e validade do tempo, num dia ou numa hora de um grupo.</summary>
    public static (string, Dictionary<string, string>) Contagens(string banco, DateOnly dia, GrupoDoEndpoint? grupo = null)
    {
        var (filtro, parametros) = Recorte(dia, grupo);
        return ($"""
            SELECT toString(server_org_id) AS transmissora, ifNull(endpoint, '') AS ep, http_method AS metodo, {Versao} AS versao,
                   toString(toStartOfMinute(timestamp)) AS minuto, status_code, outcome, process_timespan > 0 AS tempo_valido, count() AS quantidade
            FROM {banco}.{Migracoes.TabelaDeMedicoes} FINAL
            WHERE {filtro}
            GROUP BY transmissora, ep, metodo, versao, minuto, status_code, outcome, tempo_valido
            """, parametros);
    }

    /// <summary>O P95 dos sucessos (RN53) e a classe de frequência mais comum, por grupo e, se pedido, por hora.</summary>
    public static (string, Dictionary<string, string>) P95(string banco, DateOnly dia, bool porTransmissora, bool porHora, GrupoDoEndpoint? grupo = null)
    {
        var (filtro, parametros) = Recorte(dia, grupo);
        var chave = porTransmissora ? "transmissora" : "transmissora, ep, metodo, versao";
        var hora = porHora ? ", toHour(timestamp) AS hora" : ", 0 AS hora";
        return ($"""
            SELECT transmissora, ep, metodo, versao, hora, length(tempos) AS n,
                   if(n = 0, NULL, arrayElement(arraySort(tempos), {Percentil.ExpressaoSqlDaPosicao("n")})) AS p95, classe
            FROM (
                SELECT toString(server_org_id) AS transmissora, {(porTransmissora ? "''" : "ifNull(endpoint, '')")} AS ep,
                       {(porTransmissora ? "''" : "http_method")} AS metodo, {(porTransmissora ? "''" : Versao)} AS versao{hora},
                       groupArrayIf(process_timespan, {Classificacao.CondicaoSqlDoSucesso}) AS tempos,
                       ifNull(topK(1)(frequency_class)[1], '') AS classe
                FROM {banco}.{Migracoes.TabelaDeMedicoes} FINAL
                WHERE {filtro}
                GROUP BY {chave}, hora
            )
            """, parametros);
    }

    /// <summary>Os não 2XX de uma transmissora numa janela, agrupados para o zoom (RN57).</summary>
    public static (string, Dictionary<string, string>) Erros(string banco, DateTimeOffset de, DateTimeOffset ate, Guid transmissora, string? endpoint, string? metodo)
    {
        var parametros = new Dictionary<string, string> { ["de"] = Data(de), ["ate"] = Data(ate), ["transmissora"] = transmissora.ToString() };
        var filtro = $"{Classificacao.CondicaoSqlDoRecorte} AND server_org_id = {{transmissora:UUID}} AND timestamp >= {{de:DateTime64(3, 'UTC')}} AND timestamp < {{ate:DateTime64(3, 'UTC')}} AND NOT ifNull(({Classificacao.CondicaoSqlDoSucesso}), 0)";
        if (endpoint is not null)
        {
            filtro += " AND ifNull(endpoint, '') = {endpoint:String}";
            parametros["endpoint"] = endpoint;
        }

        if (metodo is not null)
        {
            filtro += " AND http_method = {metodo:String}";
            parametros["metodo"] = metodo;
        }

        return ($"""
            SELECT status_code, {CodigoDeErro} AS error_code, outcome, process_timespan > 0 AS tempo_valido, count() AS ocorrencias,
                   toString(min(timestamp)) AS primeira, toString(max(timestamp)) AS ultima
            FROM {banco}.{Migracoes.TabelaDeMedicoes} FINAL
            WHERE {filtro}
            GROUP BY status_code, error_code, outcome, tempo_valido
            """, parametros);
    }

    /// <summary>Até 5 chamadas de exemplo de um dia (RN58): as mais lentas entre os sucessos, ou as mais recentes do filtro.</summary>
    public static (string, Dictionary<string, string>) Evidencias(string banco, DateOnly dia, GrupoDoEndpoint grupo, FiltroDeEvidencia filtro)
    {
        ArgumentNullException.ThrowIfNull(filtro);
        var (recorte, parametros) = Recorte(dia, grupo);
        string condicao;
        if (filtro.Lentas)
        {
            condicao = Classificacao.CondicaoSqlDoSucesso;
        }
        else if (filtro.Erros)
        {
            condicao = Classificacao.CondicaoSqlDoErro;
        }
        else if (filtro.StatusCode is { } status)
        {
            condicao = "status_code = {status:UInt16}";
            parametros["status"] = status.ToString(CultureInfo.InvariantCulture);
        }
        else if (filtro.ErrorCode is not null)
        {
            condicao = $"{CodigoDeErro} = {{codigo:String}}";
            parametros["codigo"] = filtro.ErrorCode;
        }
        else
        {
            condicao = "outcome = {outcome:String}";
            parametros["outcome"] = filtro.Outcome ?? string.Empty;
        }

        var ordem = filtro.Lentas ? "process_timespan DESC, timestamp DESC" : "timestamp DESC";
        return ($"""
            SELECT toString(fapi_interaction_id) AS fapi, toString(timestamp) AS quando, status_code, outcome, process_timespan, attempt, correlation_id
            FROM {banco}.{Migracoes.TabelaDeMedicoes} FINAL
            WHERE {recorte} AND {condicao}
            ORDER BY {ordem}
            LIMIT 5
            """, parametros);
    }

    /// <summary>As linhas de <c>desempenho_dia</c> entre dois dias, de uma transmissora ou de todas.</summary>
    public static (string, Dictionary<string, string>) Dias(string banco, DateOnly de, DateOnly ate, Guid? transmissora)
    {
        var parametros = new Dictionary<string, string> { ["de"] = Dia(de), ["ate"] = Dia(ate) };
        var filtro = "dia >= {de:Date} AND dia <= {ate:Date}";
        if (transmissora is { } id)
        {
            filtro += " AND server_org_id = {transmissora:UUID}";
            parametros["transmissora"] = id.ToString();
        }

        return ($"""
            SELECT nivel, toString(dia) AS dia_texto, toString(server_org_id) AS transmissora, endpoint, http_method, versao, frequency_class,
                   chamadas, sucessos, erros, recusas, excluidas, limite_429, limite_423, limite_529, status_202, minutos_com_valor,
                   disponibilidade, p95, chamadas_p95
            FROM {banco}.{Migracoes.TabelaDoDesempenho} FINAL
            WHERE {filtro}
            """, parametros);
    }

    private static (string, Dictionary<string, string>) Recorte(DateOnly dia, GrupoDoEndpoint? grupo)
    {
        var parametros = new Dictionary<string, string> { ["dia"] = Dia(dia) };
        var filtro = $"{Classificacao.CondicaoSqlDoRecorte} AND toDate(timestamp) = {{dia:Date}}";
        if (grupo is not null)
        {
            filtro += $" AND server_org_id = {{transmissora:UUID}} AND ifNull(endpoint, '') = {{endpoint:String}} AND http_method = {{metodo:String}} AND {Versao} = {{versao:String}}";
            parametros["transmissora"] = grupo.Transmissora.ToString();
            parametros["endpoint"] = grupo.Endpoint;
            parametros["metodo"] = grupo.HttpMethod;
            parametros["versao"] = grupo.Versao;
        }

        return (filtro, parametros);
    }

    public static string Data(DateTimeOffset valor) => valor.UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture);

    public static string Dia(DateOnly dia) => dia.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    // Leitura das linhas que o ClickHouse devolve em FORMAT JSON.
    internal static string Texto(JsonObject linha, string campo) =>
        linha[campo] is JsonValue valor && valor.TryGetValue<string>(out var texto) ? texto : string.Empty;

    internal static long? Numero(JsonObject linha, string campo) => linha[campo] switch
    {
        null => null,
        JsonValue v when v.GetValueKind() == JsonValueKind.String => long.Parse(v.GetValue<string>(), CultureInfo.InvariantCulture),
        JsonValue v when v.GetValueKind() == JsonValueKind.Number => long.Parse(v.ToJsonString(), CultureInfo.InvariantCulture),
        JsonValue v when v.GetValueKind() is JsonValueKind.True or JsonValueKind.False => v.GetValue<bool>() ? 1 : 0,
        _ => null,
    };

    internal static double? Real(JsonObject linha, string campo) =>
        linha[campo] is JsonValue v && v.GetValueKind() == JsonValueKind.Number ? double.Parse(v.ToJsonString(), CultureInfo.InvariantCulture) : null;

    internal static DateTimeOffset Instante(JsonObject linha, string campo) =>
        DateTimeOffset.Parse(Texto(linha, campo), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);
}
