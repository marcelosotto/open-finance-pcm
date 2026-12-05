using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Pcm.Dominio.Consulta;
using Pcm.Dominio.Metas;
using Pcm.Servico.Desempenho;
using Pcm.Servico.Ocorrencias;

namespace Pcm.Servico.Metas;

/// <summary>As metas internas (P-09) e os indicadores com meta e cor (P-04), do desempenho (spec 011).</summary>
public static class RotasDasMetas
{
    public static void Mapear(RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet("/metas", Obter);
        api.MapPut("/metas", Alterar);
        api.MapGet("/indicadores", Indicadores);
    }

    private static async Task<IResult> Obter(HttpContext contexto, IRepositorioDeMetas repositorio)
    {
        var metas = await repositorio.Obter(contexto.RequestAborted).ConfigureAwait(false);
        contexto.Response.Headers.ETag = metas.ETag;
        return Results.Json(Json(metas));
    }

    public static JsonObject Json(Dominio.Metas.Metas metas)
    {
        ArgumentNullException.ThrowIfNull(metas);
        return new JsonObject
        {
            ["itens"] = new JsonArray([.. Catalogo.Indicadores.Select(i => (JsonNode)new JsonObject
            {
                ["indicador"] = i.Codigo,
                ["nome"] = i.Nome,
                ["sentido"] = i.Sentido == Sentido.MaiorMelhor ? "maior-melhor" : "menor-melhor",
                ["metaOficial"] = i.MetaOficial,
                ["metaInterna"] = metas.Interna(i.Codigo),
            })]),
        };
    }

    /// <summary>Muda as metas internas com <c>If-Match</c> e <c>X-Motivo</c>; mais frouxa que a oficial, 422 (RN61, PR01).</summary>
    private static async Task<IResult> Alterar(HttpContext contexto, IRepositorioDeMetas repositorio, TimeProvider tempo)
    {
        var cabecalhos = contexto.Request.Headers;
        var motivo = cabecalhos["X-Motivo"].ToString() is { Length: > 0 } m ? Uri.UnescapeDataString(m) : null;
        if (string.IsNullOrWhiteSpace(motivo))
        {
            return Problemas.Criar(contexto, StatusCodes.Status422UnprocessableEntity, "sem-motivo", "Informe o motivo em X-Motivo", erros: new[] { new ErroDeCampo("X-Motivo", "o motivo é obrigatório (RN80)") });
        }

        if (cabecalhos.IfMatch.ToString() is not { Length: > 0 } ifMatch)
        {
            return Problemas.Criar(contexto, StatusCodes.Status428PreconditionRequired, "sem-versao", "Informe a versão lida em If-Match");
        }

        var pedidas = new Dictionary<string, double>(StringComparer.Ordinal);
        var erros = new List<ErroDeCampo>();
        try
        {
            var corpo = await JsonNode.ParseAsync(contexto.Request.Body, cancellationToken: contexto.RequestAborted).ConfigureAwait(false);
            foreach (var item in corpo?["itens"]?.AsArray() ?? throw new InvalidOperationException())
            {
                var indicador = item?["indicador"]?.GetValue<string>() ?? "";
                var valor = item?["metaInterna"]?.GetValue<double>() ?? double.NaN;
                if (Catalogo.Conferir(indicador, valor) is { } erro)
                {
                    erros.Add(new ErroDeCampo(indicador.Length > 0 ? indicador : "indicador", erro));
                }
                else
                {
                    pedidas[indicador] = valor;
                }
            }
        }
        catch (Exception erro) when (erro is JsonException or InvalidOperationException or FormatException)
        {
            erros.Add(new ErroDeCampo("itens", "mande itens com indicador e metaInterna"));
        }

        if (erros.Count > 0)
        {
            return Problemas.Criar(contexto, StatusCodes.Status422UnprocessableEntity, "meta-invalida", "Confira as metas", erros: erros);
        }

        var atuais = await repositorio.Obter(contexto.RequestAborted).ConfigureAwait(false);
        var versaoLida = int.TryParse(ifMatch.Trim().TrimStart('W', '/').Trim('"').TrimStart('v'), NumberStyles.None, CultureInfo.InvariantCulture, out var v) ? v : -1;
        if (versaoLida != atuais.Versao)
        {
            return Problemas.Criar(contexto, StatusCodes.Status412PreconditionFailed, "versao-mudou", "As metas mudaram desde a leitura");
        }

        var antes = Catalogo.Indicadores.ToDictionary(i => i.Codigo, i => atuais.Interna(i.Codigo), StringComparer.Ordinal);
        var depois = new Dictionary<string, double>(antes, StringComparer.Ordinal);
        foreach (var (indicador, valor) in pedidas)
        {
            depois[indicador] = valor;
        }

        var novas = new Dominio.Metas.Metas(depois, atuais.Versao + 1);
        try
        {
            await repositorio.Salvar(novas, atuais.Versao, new MudancaDeMetas(tempo.GetUtcNow(), cabecalhos["X-Usuario"].ToString(), cabecalhos["X-Perfil"].ToString(), motivo, antes, depois, cabecalhos["X-Correlation-Id"].ToString()), contexto.RequestAborted).ConfigureAwait(false);
        }
        catch (VersaoMudouException)
        {
            return Problemas.Criar(contexto, StatusCodes.Status412PreconditionFailed, "versao-mudou", "As metas mudaram desde a leitura");
        }

        contexto.Response.Headers.ETag = novas.ETag;
        return Results.Json(Json(novas));
    }

    /// <summary>
    /// Os indicadores de desempenho do dia, por transmissora (RN60, RN61, RN64): disponibilidade do dia e de 90 dias,
    /// sucesso e limites, com a meta interna, a oficial, a cor e a situação. Os indicadores do reporte esperam o lote.
    /// </summary>
    private static async Task<IResult> Indicadores(HttpContext contexto, ILeituraDoDesempenho leitura, IRepositorioDeMetas repositorio, TimeProvider tempo)
    {
        var consulta = contexto.Request.Query;
        var erros = new List<ErroDeCampo>();
        if (!DateOnly.TryParseExact(consulta["dia"].ToString(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dia))
        {
            erros.Add(new ErroDeCampo("dia", "dia é obrigatório, em AAAA-MM-DD"));
        }

        Guid? organizacao = null;
        if (consulta.TryGetValue("organizacao", out var texto))
        {
            if (Guid.TryParse(texto.ToString(), out var id))
            {
                organizacao = id;
            }
            else
            {
                erros.Add(new ErroDeCampo("organizacao", "organizacao deve ser o organisationId (UUID)"));
            }
        }

        var indicador = consulta.TryGetValue("indicador", out var i) ? i.ToString() : null;
        if (indicador is not null && !Catalogo.Existe(indicador))
        {
            erros.Add(new ErroDeCampo("indicador", "indicador fora do catálogo"));
        }

        if (erros.Count > 0)
        {
            return Problemas.Criar(contexto, StatusCodes.Status422UnprocessableEntity, "pedido-invalido", "Pedido inválido", erros: erros);
        }

        var hoje = DateOnly.FromDateTime(tempo.GetUtcNow().UtcDateTime);
        var metas = await repositorio.Obter(contexto.RequestAborted).ConfigureAwait(false);
        var linhas = consulta["role"] == "SERVER" ? [] : await leitura.Dias(dia.AddDays(-89), dia, organizacao, contexto.RequestAborted).ConfigureAwait(false);
        var transmissoras = linhas.Where(l => l.Nivel == "transmissora").GroupBy(l => l.Grupo.Transmissora);
        var itens = new JsonArray();
        foreach (var grupo in transmissoras.OrderBy(g => g.Key))
        {
            if (grupo.FirstOrDefault(l => l.Dia.Dia == dia) is not { } doDia)
            {
                continue;
            }

            foreach (var calculado in IndicadoresDoDia.Calcular(doDia.Dia, [.. grupo.Select(l => l.Dia)], metas).Where(c => indicador is null || c.Indicador == indicador))
            {
                itens.Add(new JsonObject
                {
                    ["dia"] = dia.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    ["role"] = "CLIENT",
                    ["organizacao"] = grupo.Key.ToString(),
                    ["endpoint"] = null,
                    ["httpMethod"] = null,
                    ["indicador"] = calculado.Indicador,
                    ["valor"] = calculado.Valor,
                    ["metaInterna"] = calculado.MetaInterna,
                    ["metaOficial"] = calculado.MetaOficial,
                    ["cor"] = Catalogo.Nome(calculado.Cor),
                    ["situacao"] = dia >= hoje ? "provisorio" : "fechado",
                    ["base"] = RotasDoDesempenho.Base,
                });
            }
        }

        return Results.Json(new JsonObject { ["itens"] = itens });
    }
}
