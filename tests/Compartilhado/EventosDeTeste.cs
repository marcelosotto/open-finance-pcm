using System.IO.Compression;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;

namespace Pcm.Testes;

/// <summary>Eventos de exemplo com os nomes fictícios das personas (Banco Alfa, Instituição A).</summary>
internal static class EventosDeTeste
{
    public const string Token = "token-de-teste";
    public const string Ambiente = "local";
    public const string BancoAlfa = "bbbbbbbb-0000-4000-8000-00000000000b";
    public const string InstituicaoA = "aaaaaaaa-0000-4000-8000-00000000000a";
    public const string SoftwareStatement = "cccccccc-0000-4000-8000-00000000000c";
    public const string ConsentimentoAlfa = "urn:bancoalfa:C1DD33123";
    public static readonly DateTimeOffset Agora = new(2026, 12, 4, 11, 34, 0, TimeSpan.Zero);

    /// <summary>Um <c>chamada.capturada</c> CLIENT válido, como o Coletor manda no contrato 0.5.0.</summary>
    public static JsonObject Chamada(DateTimeOffset? quando = null, string? fapi = null, int? status = 200) => new()
    {
        ["eventId"] = Guid.NewGuid().ToString(),
        ["eventType"] = "chamada.capturada",
        ["schemaVersion"] = "0.5.0",
        ["source"] = "coleta",
        ["environment"] = Ambiente,
        ["producer"] = "coletor-local/1.0.0",
        ["producedAt"] = Texto((quando ?? Agora).AddSeconds(1)),
        ["role"] = "CLIENT",
        ["fapiInteractionId"] = fapi ?? Guid.NewGuid().ToString(),
        ["receivedFapiInteractionId"] = "",
        ["attempt"] = 1,
        ["clientOrgId"] = InstituicaoA,
        ["clientSSId"] = SoftwareStatement,
        ["serverOrgId"] = BancoAlfa,
        ["endpoint"] = "/open-banking/accounts/v2/accounts/{accountId}/balances",
        ["unknownEndpoint"] = false,
        ["path"] = "/open-banking/accounts/v2/accounts/9f2c/balances",
        ["apiVersion"] = "2.4.0",
        ["family"] = "accounts",
        ["frequencyClass"] = "alta",
        ["httpMethod"] = "GET",
        ["endpointUriPrefix"] = "https://api.bancoalfa.exemplo",
        ["statusCode"] = status,
        ["outcome"] = status is null ? "connection-failure" : "response",
        ["statusOrigin"] = "counterparty",
        ["timestamp"] = Texto(quando ?? Agora),
        ["processTimespan"] = 320,
        ["timeToFirstByte"] = 210,
        ["responseBytes"] = 1024,
        ["additionalInfo"] = new JsonObject { ["consentId"] = ConsentimentoAlfa },
    };

    public static string Texto(DateTimeOffset valor) => valor.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", System.Globalization.CultureInfo.InvariantCulture);

    public static JsonArray Lote(int quantidade, Func<int, JsonObject>? evento = null) =>
        new([.. Enumerable.Range(0, quantidade).Select(i => (JsonNode)(evento ?? (_ => Chamada()))(i))]);

    /// <summary>O conteúdo em gzip, com os cabeçalhos do Coletor.</summary>
    public static ByteArrayContent Gzip(string json)
    {
        using var memoria = new MemoryStream();
        using (var gzip = new GZipStream(memoria, CompressionLevel.Fastest, leaveOpen: true))
        {
            gzip.Write(Encoding.UTF8.GetBytes(json));
        }

        var conteudo = new ByteArrayContent(memoria.ToArray());
        conteudo.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        conteudo.Headers.ContentEncoding.Add("gzip");
        return conteudo;
    }

    public static HttpRequestMessage Envio(string json, string? token = Token, string fluxo = "chamada.capturada")
    {
        var pedido = new HttpRequestMessage(HttpMethod.Post, $"/ingestao/v1/{fluxo}") { Content = Gzip(json) };
        if (token is not null)
        {
            pedido.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return pedido;
    }
}
