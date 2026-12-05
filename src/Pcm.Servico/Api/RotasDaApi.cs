using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Pcm.Dominio.Consulta;
using Pcm.Servico.Participantes;

namespace Pcm.Servico.Api;

/// <summary>
/// A API para o BFF (ADR-008, contracts/api.md da spec 001): a portaria (T-02, T-03), os participantes (P-08), a consulta
/// de chamadas (P-02) e 501 nas rotas das specs seguintes.
/// </summary>
public static class RotasDaApi
{
    public const string Correlacao = "X-Correlation-Id";
    public const int TamanhoMaximoDaCorrelacao = 100;

    public static void Mapear(IEndpointRouteBuilder rotas)
    {
        ArgumentNullException.ThrowIfNull(rotas);
        var api = rotas.MapGroup("/api/v1").AddEndpointFilter(Portaria);
        api.MapGet("/participantes", ListarParticipantes);
        api.MapGet("/participantes/{organisationId}", ObterParticipante);
        api.MapPost("/chamadas/consultas", ConsultarChamadas);
        Desempenho.RotasDoDesempenho.Mapear(api);
        Ocorrencias.RotasDasOcorrencias.Mapear(api);
        Metas.RotasDasMetas.Mapear(api);
        api.Map("/{**resto}", (HttpContext contexto) =>
            Problemas.Criar(contexto, StatusCodes.Status501NotImplemented, "nao-implementado", "Rota prevista no contrato, ainda não implementada"));
    }

    /// <summary>O token do BFF em tempo constante (401 sem credencial, 403 com outra) e o <c>X-Correlation-Id</c> devolvido.</summary>
    public static async ValueTask<object?> Portaria(EndpointFilterInvocationContext invocacao, EndpointFilterDelegate proximo)
    {
        ArgumentNullException.ThrowIfNull(invocacao);
        ArgumentNullException.ThrowIfNull(proximo);
        var contexto = invocacao.HttpContext;
        var cabecalhos = contexto.Request.Headers;
        if (cabecalhos[Correlacao].ToString() is not { Length: > 0 and <= TamanhoMaximoDaCorrelacao } correlacao)
        {
            correlacao = Guid.NewGuid().ToString();
            cabecalhos[Correlacao] = correlacao;
        }

        contexto.Response.Headers[Correlacao] = correlacao;
        var opcoes = contexto.RequestServices.GetService(typeof(OpcoesDoPcm)) as OpcoesDoPcm ?? new OpcoesDoPcm();
        if (!Problemas.TemCredencial(contexto.Request))
        {
            return Problemas.Criar(contexto, StatusCodes.Status401Unauthorized, "sem-credencial", "Sem a credencial do BFF");
        }

        if (!Problemas.Autenticado(contexto.Request, opcoes.TokenDeServico))
        {
            return Problemas.Criar(contexto, StatusCodes.Status403Forbidden, "identidade-recusada", "Credencial que não é a do BFF");
        }

        return await proximo(invocacao).ConfigureAwait(false);
    }

    private static async Task<IResult> ListarParticipantes(HttpContext contexto, IRepositorioDeParticipantes repositorio, int? limite, string? cursor)
    {
        var tamanho = limite ?? CriterioDaConsulta.LimitePadrao;
        if (tamanho is < 1 or > CriterioDaConsulta.LimiteMaximo)
        {
            return Problemas.Criar(contexto, StatusCodes.Status422UnprocessableEntity, "pedido-invalido", "Pedido inválido", erros: new[] { new ErroDeCampo("limite", "limite vai de 1 a 500") });
        }

        Guid? depois = null;
        if (cursor is not null)
        {
            if (!Guid.TryParseExact(cursor, "D", out var id))
            {
                return Problemas.Criar(contexto, StatusCodes.Status422UnprocessableEntity, "pedido-invalido", "Pedido inválido", erros: new[] { new ErroDeCampo("cursor", "cursor inválido") });
            }

            depois = id;
        }

        var itens = await repositorio.Listar(depois, tamanho + 1, contexto.RequestAborted).ConfigureAwait(false);
        var pagina = itens.Take(tamanho).ToList();
        var corpo = new JsonObject { ["itens"] = new JsonArray([.. pagina.Select(Participante)]) };
        if (itens.Count > tamanho)
        {
            corpo["proximoCursor"] = pagina[^1].OrganisationId.ToString();
        }

        return Results.Json(corpo);
    }

    private static async Task<IResult> ObterParticipante(HttpContext contexto, IRepositorioDeParticipantes repositorio, string organisationId)
    {
        if (!Guid.TryParse(organisationId, out var id) || await repositorio.Obter(id, contexto.RequestAborted).ConfigureAwait(false) is not { } participante)
        {
            return Problemas.Criar(contexto, StatusCodes.Status404NotFound, "participante-desconhecido", "Participante fora do cadastro");
        }

        return Results.Json(Participante(participante));
    }

    /// <summary>O corpo do pedido nunca vai para log: pode ter pseudônimo (T-08).</summary>
    private static async Task<IResult> ConsultarChamadas(HttpContext contexto, ILeituraDeChamadas leitura)
    {
        PedidoDeConsulta? pedido;
        try
        {
            pedido = Ler(await JsonNode.ParseAsync(contexto.Request.Body, cancellationToken: contexto.RequestAborted).ConfigureAwait(false));
        }
        catch (JsonException)
        {
            pedido = null;
        }

        if (pedido is null)
        {
            return Problemas.Criar(contexto, StatusCodes.Status422UnprocessableEntity, "pedido-invalido", "Pedido inválido", erros: new[] { new ErroDeCampo("corpo", "o corpo deve ser um objeto JSON no formato ConsultaDeChamadas") });
        }

        var (criterio, erros) = CriterioDaConsulta.Conferir(pedido);
        if (criterio is null)
        {
            return Problemas.Criar(contexto, StatusCodes.Status422UnprocessableEntity, "pedido-invalido", "Pedido inválido", erros: erros);
        }

        var pagina = await leitura.Consultar(criterio, contexto.RequestAborted).ConfigureAwait(false);
        var corpo = new JsonObject { ["itens"] = new JsonArray([.. pagina.Itens]) };
        if (pagina.Proxima is { } proxima)
        {
            corpo["proximoCursor"] = Cursor.Criar(proxima);
        }

        return Results.Json(corpo);
    }

    /// <summary>O pedido como chegou, ou nulo quando os campos têm tipo errado.</summary>
    internal static PedidoDeConsulta? Ler(JsonNode? json)
    {
        if (json is not JsonObject o)
        {
            return null;
        }

        try
        {
            return new PedidoDeConsulta(
                Hashes(o["documentHashes"]),
                Hashes(o["accountHashes"]),
                o["consentId"]?.GetValue<string>(),
                o["fapiInteractionId"]?.GetValue<string>(),
                Instante(o["de"]),
                Instante(o["ate"]),
                o["role"]?.GetValue<string>(),
                o["limite"]?.GetValue<int>(),
                o["cursor"]?.GetValue<string>());
        }
        catch (Exception erro) when (erro is InvalidOperationException or FormatException)
        {
            return null;
        }
    }

    private static List<Pseudonimo>? Hashes(JsonNode? no) => no is null ? null
        : no.AsArray().Select(h => new Pseudonimo(h?["hash"]?.GetValue<string>()!, h?["hmacKeyVersion"]?.GetValue<string>()!)).ToList();

    private static DateTimeOffset? Instante(JsonNode? no) => no is null ? null
        : DateTimeOffset.Parse(no.GetValue<string>(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal);

    private static JsonObject Participante(Dominio.Participantes.Participante p) => new()
    {
        ["organisationId"] = p.OrganisationId.ToString(),
        ["nome"] = p.Nome,
        ["papeis"] = new JsonArray([.. p.Papeis.Select(x => (JsonNode)x)]),
    };
}
