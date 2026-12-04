using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Pcm.Dominio.Consulta;
using Pcm.Servico.Armazenamento;

namespace Pcm.Servico.Api;

/// <summary>Uma página de medições no esquema <c>Medicao</c> do OpenAPI, com a posição da última linha.</summary>
public sealed record PaginaDeChamadas(IReadOnlyList<JsonObject> Itens, PosicaoDoCursor? Proxima);

/// <summary>A leitura de <c>POST /chamadas/consultas</c> (P-02).</summary>
public interface ILeituraDeChamadas
{
    Task<PaginaDeChamadas> Consultar(CriterioDaConsulta criterio, CancellationToken cancelamento);
}

/// <summary>A consulta em <c>eventos_medicao</c>, com <c>FINAL</c> para não contar o reenvio duas vezes (research R2, R8).</summary>
public sealed class LeituraNoClickHouse(ClienteClickHouse cliente) : ILeituraDeChamadas
{
    public async Task<PaginaDeChamadas> Consultar(CriterioDaConsulta criterio, CancellationToken cancelamento)
    {
        ArgumentNullException.ThrowIfNull(criterio);
        var (sql, parametros) = Sql(cliente.Banco, criterio);
        var linhas = await cliente.Consultar(sql, parametros, cancelamento).ConfigureAwait(false);
        return Pagina(linhas, criterio.Limite);
    }

    /// <summary>A SQL com os valores sempre como parâmetros, mais recentes primeiro, com uma linha a mais para saber se há próxima página.</summary>
    public static (string Sql, IReadOnlyDictionary<string, string> Parametros) Sql(string banco, CriterioDaConsulta criterio)
    {
        ArgumentNullException.ThrowIfNull(criterio);
        var parametros = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["de"] = Data(criterio.De),
            ["ate"] = Data(criterio.Ate),
            ["limite"] = (criterio.Limite + 1).ToString(CultureInfo.InvariantCulture),
        };
        var filtro = criterio.Tipo switch
        {
            TipoDeCriterio.DocumentHashes => "document_hash IN {valores:Array(FixedString(64))}",
            TipoDeCriterio.AccountHashes => "account_hash IN {valores:Array(FixedString(64))}",
            TipoDeCriterio.ConsentId => "consent_id = {valor:String}",
            _ => "fapi_interaction_id = {valor:UUID}",
        };
        if (criterio.Tipo is TipoDeCriterio.DocumentHashes or TipoDeCriterio.AccountHashes)
        {
            parametros["valores"] = ClienteClickHouse.Lista(criterio.Valores);
        }
        else
        {
            parametros["valor"] = criterio.Valores[0];
        }

        var condicoes = new List<string> { "timestamp >= {de:DateTime64(3, 'UTC')}", "timestamp < {ate:DateTime64(3, 'UTC')}", filtro };
        if (criterio.Role is not null)
        {
            condicoes.Add("role = {role:String}");
            parametros["role"] = criterio.Role;
        }

        if (criterio.Depois is { } depois)
        {
            condicoes.Add("(timestamp, event_id) < ({cursorTimestamp:DateTime64(3, 'UTC')}, {cursorEvento:UUID})");
            parametros["cursorTimestamp"] = Data(depois.Timestamp);
            parametros["cursorEvento"] = depois.EventId.ToString();
        }

        var sql = $"""
            SELECT event_id, fapi_interaction_id, received_fapi_interaction_id, role, source, timestamp, process_timespan,
                   time_to_first_byte, http_method, endpoint_uri_prefix, endpoint, unknown_endpoint, path, family, api_version,
                   frequency_class, response_bytes, status_code, outcome, status_origin, attempt, client_org_id, client_ss_id,
                   server_org_id, correlation_id, additional_info, document_hash, account_hash, hmac_key_version
            FROM {banco}.{Migracoes.TabelaDeMedicoes} FINAL
            WHERE {string.Join(" AND ", condicoes)}
            ORDER BY timestamp DESC, event_id DESC
            LIMIT {"{limite:UInt32}"}
            """;
        return (sql, parametros);
    }

    /// <summary>As linhas do ClickHouse no esquema <c>Medicao</c>: nomes do contrato e só o prefixo dos pseudônimos (T-08).</summary>
    public static PaginaDeChamadas Pagina(IReadOnlyList<JsonObject> linhas, int limite)
    {
        ArgumentNullException.ThrowIfNull(linhas);
        var itens = linhas.Take(limite).Select(Medicao).ToList();
        PosicaoDoCursor? proxima = null;
        if (linhas.Count > limite)
        {
            var ultima = linhas[limite - 1];
            proxima = new PosicaoDoCursor(Instante(ultima["timestamp"]), Guid.Parse(Texto(ultima["event_id"])!));
        }

        return new PaginaDeChamadas(itens, proxima);
    }

    private static JsonObject Medicao(JsonObject l) => new()
    {
        ["eventId"] = Texto(l["event_id"]),
        ["fapiInteractionId"] = Texto(l["fapi_interaction_id"]),
        ["receivedFapiInteractionId"] = Texto(l["received_fapi_interaction_id"]),
        ["role"] = Texto(l["role"]),
        ["source"] = Texto(l["source"]),
        ["timestamp"] = Instante(l["timestamp"]).ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture),
        ["processTimespan"] = Numero(l["process_timespan"]),
        ["timeToFirstByte"] = Numero(l["time_to_first_byte"]),
        ["httpMethod"] = Texto(l["http_method"]),
        ["endpointUriPrefix"] = Texto(l["endpoint_uri_prefix"]),
        ["endpoint"] = Texto(l["endpoint"]),
        ["unknownEndpoint"] = l["unknown_endpoint"]?.GetValueKind() == JsonValueKind.True || Numero(l["unknown_endpoint"]) == 1,
        ["path"] = Texto(l["path"]),
        ["family"] = Texto(l["family"]),
        ["apiVersion"] = Texto(l["api_version"]),
        ["frequencyClass"] = Texto(l["frequency_class"]),
        ["responseBytes"] = Numero(l["response_bytes"]),
        ["statusCode"] = Numero(l["status_code"]),
        ["outcome"] = Texto(l["outcome"]),
        ["statusOrigin"] = Texto(l["status_origin"]),
        ["attempt"] = Numero(l["attempt"]),
        ["clientOrgId"] = Texto(l["client_org_id"]),
        ["clientSSId"] = Texto(l["client_ss_id"]),
        ["serverOrgId"] = Texto(l["server_org_id"]),
        ["correlationId"] = Texto(l["correlation_id"]),
        ["additionalInfo"] = Texto(l["additional_info"]) is { Length: > 0 } info ? JsonNode.Parse(info) : new JsonObject(),
        ["documentHashPrefixo"] = PrefixoDoHash.De(Texto(l["document_hash"])),
        ["accountHashPrefixo"] = PrefixoDoHash.De(Texto(l["account_hash"])),
        ["hmacKeyVersion"] = Texto(l["hmac_key_version"]),
    };

    private static string? Texto(JsonNode? no) => no is JsonValue valor && valor.TryGetValue<string>(out var texto) ? texto : null;

    private static long? Numero(JsonNode? no) => no is null ? null
        : no.GetValueKind() == JsonValueKind.String ? long.Parse(no.GetValue<string>(), CultureInfo.InvariantCulture)
        : no.GetValueKind() == JsonValueKind.Number ? long.Parse(no.ToJsonString(), CultureInfo.InvariantCulture)
        : null;

    private static DateTimeOffset Instante(JsonNode? no) =>
        DateTimeOffset.Parse(Texto(no)!, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);

    private static string Data(DateTimeOffset valor) => valor.UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture);
}
