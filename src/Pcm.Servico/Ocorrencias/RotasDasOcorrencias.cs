using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Pcm.Dominio.Consulta;
using Pcm.Dominio.Ocorrencias;

namespace Pcm.Servico.Ocorrencias;

/// <summary>A API das ocorrências (P-06): lista, detalhe com histórico e <c>ETag</c>, e a transição com <c>If-Match</c> e <c>X-Motivo</c>.</summary>
public static class RotasDasOcorrencias
{
    public static void Mapear(RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet("/ocorrencias", Listar);
        api.MapGet("/ocorrencias/{ocorrenciaId}", Obter);
        api.MapPost("/ocorrencias/{ocorrenciaId}/transicoes", Transicionar);
    }

    private static async Task<IResult> Listar(HttpContext contexto, IRepositorioDeOcorrencias repositorio)
    {
        var consulta = contexto.Request.Query;
        var erros = new List<ErroDeCampo>();
        T? Ler<T>(string nome, Func<string, T?> ler, string mensagem)
            where T : struct
        {
            if (!consulta.TryGetValue(nome, out var texto))
            {
                return null;
            }

            var valor = ler(texto.ToString());
            if (valor is null)
            {
                erros.Add(new ErroDeCampo(nome, mensagem));
            }

            return valor;
        }

        var filtro = new FiltroDeOcorrencias(
            Ler("severidade", Regras.SeveridadeDe, "severidade deve ser baixa, media, alta ou critica"),
            Ler("nivel", Regras.NivelDe, "nivel deve ser informativo, amarelo ou vermelho"),
            Ler("estado", Regras.EstadoDe, "estado fora da lista de RN72"),
            consulta.TryGetValue("validacao", out var validacao) ? validacao.ToString() : null,
            Ler("organizacao", t => Guid.TryParse(t, out var g) ? g : (Guid?)null, "organizacao deve ser o organisationId (UUID)"),
            consulta.TryGetValue("endpoint", out var endpoint) ? endpoint.ToString() : null,
            Ler("dia", t => DateOnly.TryParseExact(t, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : (DateOnly?)null, "dia deve ser AAAA-MM-DD"));
        if (consulta.TryGetValue("role", out var role) && role != "CLIENT" && role != "SERVER")
        {
            erros.Add(new ErroDeCampo("role", "role deve ser CLIENT ou SERVER"));
        }

        var limite = Ler("limite", t => int.TryParse(t, NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n is >= 1 and <= CriterioDaConsulta.LimiteMaximo ? n : (int?)null, "limite vai de 1 a 500") ?? CriterioDaConsulta.LimitePadrao;
        var deslocamento = Ler("cursor", t => int.TryParse(t, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : (int?)null, "cursor inválido") ?? 0;
        if (erros.Count > 0)
        {
            return Problemas.Criar(contexto, StatusCodes.Status422UnprocessableEntity, "pedido-invalido", "Pedido inválido", erros: erros);
        }

        // Papel SERVER adiado (RN03): só há ocorrências CLIENT.
        var itens = role == "SERVER" ? [] : await repositorio.Listar(filtro, deslocamento, limite + 1, contexto.RequestAborted).ConfigureAwait(false);
        var corpo = new JsonObject { ["itens"] = new JsonArray([.. itens.Take(limite).Select(o => (JsonNode)Json(o))]) };
        if (itens.Count > limite)
        {
            corpo["proximoCursor"] = (deslocamento + limite).ToString(CultureInfo.InvariantCulture);
        }

        return Results.Json(corpo);
    }

    private static async Task<IResult> Obter(HttpContext contexto, IRepositorioDeOcorrencias repositorio, string ocorrenciaId)
    {
        if (!Guid.TryParse(ocorrenciaId, out var id) || await repositorio.Obter(id, contexto.RequestAborted).ConfigureAwait(false) is not { } ocorrencia)
        {
            return Problemas.Criar(contexto, StatusCodes.Status404NotFound, "ocorrencia-desconhecida", "Ocorrência não encontrada");
        }

        var corpo = Json(ocorrencia);
        corpo["historico"] = new JsonArray([.. (await repositorio.Historico(id, contexto.RequestAborted).ConfigureAwait(false)).Select(m => (JsonNode)Json(m, ocorrencia.Id))]);
        contexto.Response.Headers.ETag = ocorrencia.ETag;
        return Results.Json(corpo);
    }

    private static async Task<IResult> Transicionar(HttpContext contexto, IRepositorioDeOcorrencias repositorio, TimeProvider tempo, string ocorrenciaId)
    {
        if (!Guid.TryParse(ocorrenciaId, out var id) || await repositorio.Obter(id, contexto.RequestAborted).ConfigureAwait(false) is not { } atual)
        {
            return Problemas.Criar(contexto, StatusCodes.Status404NotFound, "ocorrencia-desconhecida", "Ocorrência não encontrada");
        }

        var cabecalhos = contexto.Request.Headers;
        var motivo = cabecalhos["X-Motivo"].ToString() is { Length: > 0 } m ? Uri.UnescapeDataString(m) : null;
        if (string.IsNullOrWhiteSpace(motivo))
        {
            return Problemas.Criar(contexto, StatusCodes.Status422UnprocessableEntity, "sem-motivo", "Informe o motivo em X-Motivo", erros: new[] { new ErroDeCampo("X-Motivo", "o motivo é obrigatório (RN72)") });
        }

        if (cabecalhos.IfMatch.ToString() is not { Length: > 0 } ifMatch)
        {
            return Problemas.Criar(contexto, StatusCodes.Status428PreconditionRequired, "sem-versao", "Informe a versão lida em If-Match");
        }

        EstadoDaOcorrencia? para;
        try
        {
            para = Regras.EstadoDe((await JsonNode.ParseAsync(contexto.Request.Body, cancellationToken: contexto.RequestAborted).ConfigureAwait(false))?["para"]?.GetValue<string>());
        }
        catch (Exception erro) when (erro is JsonException or InvalidOperationException)
        {
            para = null;
        }

        if (para is null)
        {
            return Problemas.Criar(contexto, StatusCodes.Status422UnprocessableEntity, "pedido-invalido", "Pedido inválido", erros: new[] { new ErroDeCampo("para", "para deve ser um estado de RN72") });
        }

        var versaoLida = int.TryParse(ifMatch.Trim('"').TrimStart('W', '/').Trim('"').TrimStart('v'), NumberStyles.None, CultureInfo.InvariantCulture, out var v) ? v : -1;
        var (resultado, nova) = Regras.Transicionar(atual, para.Value, motivo, versaoLida, tempo.GetUtcNow());
        switch (resultado)
        {
            case ResultadoDaTransicao.VersaoMudou:
                return Problemas.Criar(contexto, StatusCodes.Status412PreconditionFailed, "versao-mudou", "A ocorrência mudou desde a leitura");
            case ResultadoDaTransicao.ForaDaMaquina:
                return Problemas.Criar(contexto, StatusCodes.Status409Conflict, "transicao-invalida", $"De {Regras.Nome(atual.Estado)} não se vai a {Regras.Nome(para.Value)} (RN72)");
        }

        var mudanca = new Mudanca(
            nova!.AtualizadaEm, cabecalhos["X-Usuario"].ToString() is { Length: > 0 } u ? u : "desconhecido", cabecalhos["X-Perfil"].ToString(),
            motivo, atual.Estado, nova.Estado, cabecalhos["X-Correlation-Id"].ToString());
        try
        {
            await repositorio.Salvar(nova, atual.Versao, mudanca, contexto.RequestAborted).ConfigureAwait(false);
        }
        catch (VersaoMudouException)
        {
            return Problemas.Criar(contexto, StatusCodes.Status412PreconditionFailed, "versao-mudou", "A ocorrência mudou desde a leitura");
        }

        contexto.Response.Headers.ETag = nova.ETag;
        return Results.Json(Json(nova));
    }

    public static JsonObject Json(Ocorrencia o)
    {
        ArgumentNullException.ThrowIfNull(o);
        return new JsonObject
        {
            ["id"] = o.Id.ToString(),
            ["validacao"] = o.Chave.Validacao,
            ["versao"] = o.VersaoDaRegra,
            ["severidade"] = Regras.Nome(o.Severidade),
            ["nivel"] = Regras.Nome(o.Nivel),
            ["estado"] = Regras.Nome(o.Estado),
            ["role"] = "CLIENT",
            ["organizacao"] = o.Chave.Organizacao.ToString(),
            ["endpoint"] = o.Chave.Endpoint,
            ["httpMethod"] = o.Chave.HttpMethod,
            ["apiVersion"] = o.Chave.ApiVersion,
            ["descricao"] = o.Descricao,
            ["dia"] = Dia(o.UltimoDia),
            ["primeiroDia"] = Dia(o.PrimeiroDia),
            ["dias"] = new JsonArray([.. o.Dias.OrderBy(d => d.Key).Select(d => (JsonNode)new JsonObject { ["dia"] = Dia(d.Key), ["contagem"] = d.Value })]),
            ["contagem"] = o.Contagem,
            ["evidencias"] = new JsonArray([.. o.Evidencias.Select(e => (JsonNode)e)]),
            ["alertas"] = new JsonArray([.. o.Alertas.Select(a => (JsonNode)new JsonObject
            {
                ["quando"] = Instante(a.Quando),
                ["nivel"] = Regras.Nome(a.Nivel),
                ["destinos"] = new JsonArray([.. a.Destinos.Select(d => (JsonNode)Regras.Nome(d))]),
            })]),
            ["abertaEm"] = Instante(o.AbertaEm),
            ["atualizadaEm"] = Instante(o.AtualizadaEm),
        };
    }

    private static JsonObject Json(Mudanca m, Guid id) => new()
    {
        ["quando"] = Instante(m.Quando),
        ["cadastro"] = "ocorrencias",
        ["chave"] = id.ToString(),
        ["usuario"] = m.Usuario,
        ["perfil"] = m.Perfil,
        ["correlationId"] = m.CorrelationId,
        ["motivo"] = m.Motivo,
        ["antes"] = m.Antes is { } antes ? Regras.Nome(antes) : null,
        ["depois"] = Regras.Nome(m.Depois),
    };

    private static string Dia(DateOnly dia) => dia.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static string Instante(DateTimeOffset valor) => valor.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);
}
