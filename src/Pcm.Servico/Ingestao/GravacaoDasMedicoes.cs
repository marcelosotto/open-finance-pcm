using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Pcm.Servico.Armazenamento;
using Pcm.Servico.Ingestor;

namespace Pcm.Servico.Ingestao;

/// <summary>
/// Transforma um lote de mensagens do log em linhas de <c>eventos_medicao</c> e grava num insert só (data-model.md).
/// A mensagem malformada (que o ingestor nunca grava) é pulada e contada, para não travar o consumidor.
/// </summary>
public sealed class GravacaoDasMedicoes(IGravadorDeLinhas gravador, MetricasDoPcm metricas, TimeProvider tempo)
{
    /// <summary>Um evento chegado mais de 7 dias depois da chamada fica marcado (contrato de entrada).</summary>
    public static readonly TimeSpan Atraso = TimeSpan.FromDays(7);

    public async Task<(int Gravados, int Malformados)> Gravar(IReadOnlyList<byte[]> mensagens, CancellationToken cancelamento)
    {
        ArgumentNullException.ThrowIfNull(mensagens);
        var linhas = new List<JsonObject>(mensagens.Count);
        var malformados = 0;
        foreach (var mensagem in mensagens)
        {
            if (Linha(mensagem, tempo.GetUtcNow()) is { } linha)
            {
                linhas.Add(linha);
            }
            else
            {
                malformados++;
            }
        }

        await gravador.Inserir(Migracoes.TabelaDeMedicoes, linhas, cancelamento).ConfigureAwait(false);
        metricas.Gravados.Add(linhas.Count);
        return (linhas.Count, malformados);
    }

    /// <summary>A linha da tabela, com os nomes do modelo de dados, ou nulo se a mensagem não for um evento aceito.</summary>
    public static JsonObject? Linha(byte[] mensagem, DateTimeOffset agora)
    {
        ArgumentNullException.ThrowIfNull(mensagem);
        JsonObject e;
        try
        {
            e = JsonNode.Parse(mensagem)?.AsObject() ?? throw new JsonException();
        }
        catch (Exception erro) when (erro is JsonException or InvalidOperationException)
        {
            return null;
        }

        if (Instante(e, "timestamp") is not { } quando || e["eventId"] is null)
        {
            return null;
        }

        var chegada = Instante(e, RotasDoIngestor.CampoDaChegada) ?? agora;
        return new JsonObject
        {
            ["event_id"] = Texto(e, "eventId"),
            ["role"] = Texto(e, "role"),
            ["source"] = Texto(e, "source"),
            ["environment"] = Texto(e, "environment"),
            ["schema_version"] = Texto(e, "schemaVersion"),
            ["producer"] = Texto(e, "producer"),
            ["produced_at"] = Data(Instante(e, "producedAt") ?? chegada),
            ["received_at"] = Data(chegada),
            ["fapi_interaction_id"] = Texto(e, "fapiInteractionId"),
            ["received_fapi_interaction_id"] = Vazio(e, "receivedFapiInteractionId"),
            ["attempt"] = Numero(e, "attempt") ?? 1,
            ["timestamp"] = Data(quando),
            ["process_timespan"] = Numero(e, "processTimespan"),
            ["time_to_first_byte"] = Numero(e, "timeToFirstByte"),
            ["http_method"] = Texto(e, "httpMethod"),
            ["endpoint_uri_prefix"] = Vazio(e, "endpointUriPrefix"),
            ["endpoint"] = Vazio(e, "endpoint"),
            ["unknown_endpoint"] = e["unknownEndpoint"]?.GetValueKind() == JsonValueKind.True,
            ["path"] = Texto(e, "path"),
            ["api_version"] = Vazio(e, "apiVersion"),
            ["family"] = Vazio(e, "family"),
            ["frequency_class"] = Vazio(e, "frequencyClass"),
            ["response_bytes"] = Numero(e, "responseBytes") ?? 0,
            ["status_code"] = Numero(e, "statusCode"),
            ["outcome"] = Texto(e, "outcome"),
            ["status_origin"] = Texto(e, "statusOrigin"),
            ["client_org_id"] = Texto(e, "clientOrgId"),
            ["client_ss_id"] = Vazio(e, "clientSSId"),
            ["server_org_id"] = Texto(e, "serverOrgId"),
            ["correlation_id"] = Vazio(e, "correlationId"),
            ["additional_info"] = e["additionalInfo"]?.ToJsonString() ?? "{}",
            ["document_hash"] = Vazio(e, "documentHash")?.ToLowerInvariant(),
            ["account_hash"] = Vazio(e, "accountHash")?.ToLowerInvariant(),
            ["hmac_key_version"] = Vazio(e, "hmacKeyVersion"),
            ["atrasado"] = chegada - quando > Atraso,
        };
    }

    private static string? Texto(JsonObject e, string campo) =>
        e[campo] is JsonValue valor && valor.TryGetValue<string>(out var texto) ? texto : null;

    /// <summary>Texto vazio vira nulo: o Coletor manda vazio quando não sabe.</summary>
    private static string? Vazio(JsonObject e, string campo) => Texto(e, campo) is { Length: > 0 } texto ? texto : null;

    private static long? Numero(JsonObject e, string campo) =>
        e[campo] is JsonValue valor && valor.TryGetValue<long>(out var numero) ? numero : null;

    private static DateTimeOffset? Instante(JsonObject e, string campo) =>
        Texto(e, campo) is { } texto && DateTimeOffset.TryParse(texto, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var valor) ? valor : null;

    private static string Data(DateTimeOffset valor) =>
        valor.UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture);
}
