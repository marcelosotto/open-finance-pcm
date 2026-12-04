using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Pcm.Dominio.Ingestao;

/// <summary>
/// Confere um evento <c>chamada.capturada</c> contra o contrato de entrada 0.5.0, com esquema fechado (research R3 da
/// spec 001). Devolve o motivo da recusa, em português, ou nulo quando o evento entra. Os campos que o Coletor manda
/// vazios quando não sabe (<c>endpoint</c>, <c>family</c> e outros) valem como vazios.
/// </summary>
public static partial class ConferenciaDoEvento
{
    public const int MajorAceito = 0;

    /// <summary>Propriedades de <c>additionalInfo</c> que o contrato manda ficar dentro do objeto (RN19).</summary>
    public static readonly IReadOnlySet<string> PropriedadesDeAdditionalInfo = new HashSet<string>(StringComparer.Ordinal)
    {
        "consentId", "errorCodes", "grantType", "personType", "enrollmentId", "paymentId", "recurringConsentId",
    };

    private static readonly HashSet<string> Campos = new HashSet<string>(StringComparer.Ordinal)
    {
        "eventType", "schemaVersion", "source", "environment", "producedAt", "producer",
        "eventId", "role", "fapiInteractionId", "receivedFapiInteractionId", "attempt", "timestamp", "processTimespan",
        "timeToFirstByte", "httpMethod", "endpointUriPrefix", "endpoint", "unknownEndpoint", "path", "apiVersion", "family",
        "frequencyClass", "responseBytes", "statusCode", "outcome", "statusOrigin", "clientOrgId", "clientSSId", "serverOrgId",
        "correlationId", "additionalInfo", "documentHash", "accountHash", "hmacKeyVersion",
    };

    /// <summary>Campos que não passam pelo detector de documento: identificadores e pseudônimos.</summary>
    private static readonly HashSet<string> SemDocumento = new HashSet<string>(StringComparer.Ordinal)
    {
        "eventId", "fapiInteractionId", "receivedFapiInteractionId", "clientOrgId", "clientSSId", "serverOrgId",
        "documentHash", "accountHash", "timestamp", "producedAt",
    };

    private static readonly string[] Origens = ["trafego", "coleta", "carga"];
    private static readonly string[] Papeis = ["CLIENT", "SERVER"];
    private static readonly string[] Desfechos = ["response", "timeout", "connection-failure", "cancelled-before-send"];
    private static readonly string[] OrigensDoStatus = ["counterparty", "intermediary"];

    public static string? Conferir(JsonElement evento, string ambiente)
    {
        if (evento.ValueKind != JsonValueKind.Object)
        {
            return "o evento não é um objeto JSON";
        }

        foreach (var propriedade in evento.EnumerateObject())
        {
            if (PropriedadesDeAdditionalInfo.Contains(propriedade.Name))
            {
                return $"{propriedade.Name} vai dentro de additionalInfo";
            }

            if (!Campos.Contains(propriedade.Name))
            {
                return $"campo fora do contrato: {propriedade.Name}";
            }
        }

        return Envelope(evento, ambiente)
            ?? Identificacao(evento)
            ?? Chamada(evento)
            ?? Resultado(evento)
            ?? Pseudonimos(evento)
            ?? Documento(evento);
    }

    private static string? Envelope(JsonElement e, string ambiente)
    {
        if (Texto(e, "eventType") != TiposDeEvento.ChamadaCapturada)
        {
            return "eventType deve ser chamada.capturada";
        }

        if (Texto(e, "schemaVersion") is not { } versao || !Versao().IsMatch(versao))
        {
            return "schemaVersion ausente ou fora do formato SemVer";
        }

        if (int.Parse(versao.Split('.')[0], CultureInfo.InvariantCulture) != MajorAceito)
        {
            return $"schemaVersion {versao} incompatível: o ingestor aceita a versão {MajorAceito}.x";
        }

        if (!Origens.Contains(Texto(e, "source")))
        {
            return "source deve ser trafego, coleta ou carga";
        }

        if (Texto(e, "environment") != ambiente)
        {
            return $"environment diferente do ambiente do ingestor ({ambiente})";
        }

        if (!Instante(e, "producedAt"))
        {
            return "producedAt ausente ou inválido";
        }

        return Texto(e, "producer") is { Length: > 0 } ? null : "producer ausente";
    }

    private static string? Identificacao(JsonElement e)
    {
        foreach (var campo in new[] { "eventId", "fapiInteractionId", "clientOrgId", "serverOrgId" })
        {
            if (!Uuid(Texto(e, campo)))
            {
                return $"{campo} ausente ou não é UUID";
            }
        }

        foreach (var campo in new[] { "receivedFapiInteractionId", "clientSSId" })
        {
            if (TextoOuVazio(e, campo) is not { } valor || (valor.Length > 0 && !Uuid(valor)))
            {
                return $"{campo} deve ser UUID ou vazio";
            }
        }

        if (!Papeis.Contains(Texto(e, "role")))
        {
            return "role deve ser CLIENT ou SERVER";
        }

        return Inteiro(e, "attempt") is >= 1 ? null : "attempt deve ser 1 ou mais";
    }

    private static string? Chamada(JsonElement e)
    {
        if (!Instante(e, "timestamp"))
        {
            return "timestamp ausente ou inválido";
        }

        if (Inteiro(e, "processTimespan") is not > 0)
        {
            return "processTimespan deve ser maior que zero";
        }

        if (Presente(e, "timeToFirstByte") && Inteiro(e, "timeToFirstByte") is not >= 0)
        {
            return "timeToFirstByte deve ser zero ou mais, ou vazio";
        }

        if (Texto(e, "httpMethod") is not { Length: > 0 })
        {
            return "httpMethod ausente";
        }

        if (Texto(e, "path") is not { Length: > 0 } caminho)
        {
            return "path ausente";
        }

        if (caminho.Contains('?', StringComparison.Ordinal))
        {
            return "path não pode trazer query string";
        }

        if (Texto(e, "role") == "CLIENT" && Texto(e, "endpointUriPrefix") is not { Length: > 0 })
        {
            return "endpointUriPrefix é obrigatório no CLIENT";
        }

        foreach (var campo in new[] { "endpoint", "apiVersion", "family", "frequencyClass", "correlationId", "endpointUriPrefix" })
        {
            if (TextoOuVazio(e, campo) is null)
            {
                return $"{campo} deve ser texto ou vazio";
            }
        }

        if (!e.TryGetProperty("unknownEndpoint", out var desconhecido) || desconhecido.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
        {
            return "unknownEndpoint deve ser verdadeiro ou falso";
        }

        return Inteiro(e, "responseBytes") is >= 0 ? null : "responseBytes deve ser zero ou mais";
    }

    private static string? Resultado(JsonElement e)
    {
        var desfecho = Texto(e, "outcome");
        if (!Desfechos.Contains(desfecho))
        {
            return "outcome deve ser response, timeout, connection-failure ou cancelled-before-send";
        }

        if (Presente(e, "statusCode"))
        {
            var status = Inteiro(e, "statusCode");
            if (status == 0)
            {
                return "statusCode 0 não existe: o timeout de 15 segundos é 408, e a falha sem status deixa statusCode vazio";
            }

            if (status is not (>= 200 and <= 599))
            {
                return "statusCode deve ficar entre 200 e 599";
            }
        }
        else if (desfecho is "response" or "timeout")
        {
            return $"statusCode vazio só vale com outcome connection-failure ou cancelled-before-send; com {desfecho}, informe o status (timeout de 15 segundos é 408)";
        }

        if (!OrigensDoStatus.Contains(Texto(e, "statusOrigin")))
        {
            return "statusOrigin deve ser counterparty ou intermediary";
        }

        if (!e.TryGetProperty("additionalInfo", out var info))
        {
            return Texto(e, "role") == "CLIENT" ? "additionalInfo é obrigatório no CLIENT ({} quando não há o que informar)" : null;
        }

        return info.ValueKind == JsonValueKind.Object ? null : "additionalInfo deve ser um objeto";
    }

    private static string? Pseudonimos(JsonElement e)
    {
        var temHash = false;
        foreach (var campo in new[] { "documentHash", "accountHash" })
        {
            if (TextoOuVazio(e, campo) is not { } valor)
            {
                return $"{campo} deve ser texto ou vazio";
            }

            if (valor.Length > 0)
            {
                if (!Hash().IsMatch(valor))
                {
                    return $"{campo} deve ter 64 caracteres hexadecimais";
                }

                temHash = true;
            }
        }

        return temHash && Texto(e, "hmacKeyVersion") is not { Length: > 0 }
            ? "hmacKeyVersion é obrigatório com documentHash ou accountHash"
            : null;
    }

    private static string? Documento(JsonElement e)
    {
        foreach (var propriedade in e.EnumerateObject())
        {
            if (!SemDocumento.Contains(propriedade.Name) && TemDocumento(propriedade.Value))
            {
                return $"documento de cliente em claro em {propriedade.Name}: envie só o pseudônimo";
            }
        }

        return null;
    }

    private static bool TemDocumento(JsonElement valor) => valor.ValueKind switch
    {
        JsonValueKind.String => DetectorDeDocumento.TemDocumento(valor.GetString()!),
        JsonValueKind.Object => valor.EnumerateObject().Any(p => TemDocumento(p.Value)),
        JsonValueKind.Array => valor.EnumerateArray().Any(TemDocumento),
        _ => false,
    };

    private static bool Presente(JsonElement e, string campo) =>
        e.TryGetProperty(campo, out var valor) && valor.ValueKind != JsonValueKind.Null;

    private static string? Texto(JsonElement e, string campo) =>
        e.TryGetProperty(campo, out var valor) && valor.ValueKind == JsonValueKind.String ? valor.GetString() : null;

    /// <summary>O texto, ou vazio quando o campo falta ou é nulo; nulo quando o campo tem outro tipo.</summary>
    private static string? TextoOuVazio(JsonElement e, string campo) =>
        !e.TryGetProperty(campo, out var valor) || valor.ValueKind == JsonValueKind.Null ? string.Empty
        : valor.ValueKind == JsonValueKind.String ? valor.GetString() : null;

    private static long? Inteiro(JsonElement e, string campo) =>
        e.TryGetProperty(campo, out var valor) && valor.ValueKind == JsonValueKind.Number && valor.TryGetInt64(out var numero) ? numero : null;

    private static bool Instante(JsonElement e, string campo) =>
        Texto(e, campo) is { } texto && DateTimeOffset.TryParse(texto, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out _);

    private static bool Uuid(string? valor) => Guid.TryParseExact(valor, "D", out _);

    [GeneratedRegex(@"^\d+\.\d+\.\d+$", RegexOptions.None, 1000)]
    private static partial Regex Versao();

    [GeneratedRegex("^[0-9a-fA-F]{64}$", RegexOptions.None, 1000)]
    private static partial Regex Hash();
}
