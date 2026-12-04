using System.Globalization;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Pcm.Dominio.Consulta;
using Pcm.Dominio.Desempenho;
using Pcm.Servico.Api;

namespace Pcm.Servico.Desempenho;

/// <summary>A API P-11 (contracts/api.md da spec 002) e a investigação da chamada (UC12, só a medição).</summary>
public static class RotasDoDesempenho
{
    public const string Base = "medicao-da-instituicao";
    public static readonly TimeSpan AindaAcontecendo = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan JanelaMaxima = TimeSpan.FromDays(90);

    public static void Mapear(RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet("/desempenho/transmissoras", Transmissoras);
        api.MapGet("/desempenho/endpoints", Endpoints);
        api.MapGet("/desempenho/dias", Dias);
        api.MapGet("/desempenho/horas", Horas);
        api.MapGet("/desempenho/erros", Erros);
        api.MapGet("/desempenho/evidencias", Evidencias);
        api.MapGet("/chamadas/{fapiInteractionId}", Chamada);
    }

    private sealed class Parametros(HttpContext contexto)
    {
        private readonly IQueryCollection _consulta = contexto.Request.Query;

        public List<ErroDeCampo> Erros { get; } = [];

        public string? Texto(string nome, bool obrigatorio = true)
        {
            if (_consulta.TryGetValue(nome, out var valor))
            {
                return valor.ToString();
            }

            if (obrigatorio)
            {
                Erros.Add(new(nome, $"{nome} é obrigatório"));
            }

            return null;
        }

        public Guid Transmissora()
        {
            var texto = Texto("transmissora");
            if (texto is not null && !Guid.TryParse(texto, out var id))
            {
                Erros.Add(new("transmissora", "transmissora deve ser o organisationId (UUID)"));
                return Guid.Empty;
            }

            return texto is null ? Guid.Empty : Guid.Parse(texto);
        }

        public (DateOnly Inicio, DateOnly Fim) Mes(DateOnly hoje)
        {
            var texto = Texto("mes", obrigatorio: false);
            if (texto is null)
            {
                return (new DateOnly(hoje.Year, hoje.Month, 1), new DateOnly(hoje.Year, hoje.Month, 1).AddMonths(1).AddDays(-1));
            }

            if (!DateOnly.TryParseExact(texto + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var inicio))
            {
                Erros.Add(new("mes", "mes deve ser AAAA-MM"));
                return (hoje, hoje);
            }

            return (inicio, inicio.AddMonths(1).AddDays(-1));
        }

        public DateOnly Dia()
        {
            var texto = Texto("dia");
            if (texto is not null && DateOnly.TryParseExact(texto, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dia))
            {
                return dia;
            }

            if (texto is not null)
            {
                Erros.Add(new("dia", "dia deve ser AAAA-MM-DD"));
            }

            return default;
        }

        public DateTimeOffset Instante(string nome)
        {
            var texto = Texto(nome);
            if (texto is not null && DateTimeOffset.TryParse(texto, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var valor))
            {
                return valor;
            }

            if (texto is not null)
            {
                Erros.Add(new(nome, $"{nome} deve ser data e hora ISO 8601"));
            }

            return default;
        }

        public GrupoDoEndpoint Grupo() =>
            new(Transmissora(), Texto("endpoint") ?? string.Empty, Texto("metodo") ?? string.Empty, Texto("versao") ?? string.Empty);

        public IResult? Problema() => Erros.Count == 0 ? null
            : Problemas.Criar(contexto, StatusCodes.Status422UnprocessableEntity, "pedido-invalido", "Pedido inválido", erros: Erros);
    }

    private static DateOnly Hoje(TimeProvider tempo) => DateOnly.FromDateTime(tempo.GetUtcNow().UtcDateTime);

    private static string Situacao(bool aberto) => aberto ? "provisorio" : "fechado";

    /// <summary>As transmissoras do mês, com os endpoints e os 90 dias para a disponibilidade longa.</summary>
    private static async Task<IReadOnlyList<TransmissoraDoMes>> DoMes(
        ILeituraDoDesempenho leitura, DateOnly inicio, DateOnly fim, DateOnly hoje, Guid? transmissora, CancellationToken cancelamento)
    {
        var referencia = fim < hoje ? fim : hoje;
        var linhas = await leitura.Dias(referencia.AddDays(-89) < inicio ? referencia.AddDays(-89) : inicio, fim, transmissora, cancelamento).ConfigureAwait(false);
        var aberto = hoje >= inicio && hoje <= fim;
        bool NoMes(LinhaDoDesempenho l) => l.Dia.Dia >= inicio && l.Dia.Dia <= fim;
        return [.. linhas.Where(l => NoMes(l) && l.Nivel == "transmissora" && l.Dia.Totais.Chamadas > 0)
            .Select(l => l.Grupo.Transmissora)
            .Distinct()
            .Select(id => new TransmissoraDoMes(
                id,
                [.. linhas.Where(l => l.Nivel == "endpoint" && l.Grupo.Transmissora == id && NoMes(l))
                    .GroupBy(l => l.Grupo)
                    .Select(g => new EndpointDoMes(g.Key.Endpoint, g.Key.HttpMethod, g.Key.Versao, [.. g.Select(l => l.Dia).OrderBy(d => d.Dia)], aberto))],
                [.. linhas.Where(l => l.Nivel == "transmissora" && l.Grupo.Transmissora == id && NoMes(l)).Select(l => l.Dia)],
                [.. linhas.Where(l => l.Nivel == "transmissora" && l.Grupo.Transmissora == id).Select(l => l.Dia)],
                referencia))];
    }

    private static async Task<IResult> Transmissoras(HttpContext contexto, ILeituraDoDesempenho leitura, TimeProvider tempo)
    {
        var parametros = new Parametros(contexto);
        var hoje = Hoje(tempo);
        var (inicio, fim) = parametros.Mes(hoje);
        if (parametros.Problema() is { } problema)
        {
            return problema;
        }

        var transmissoras = await DoMes(leitura, inicio, fim, hoje, null, contexto.RequestAborted).ConfigureAwait(false);
        var itens = transmissoras.OrderByDescending(t => t.NaoConformes).ThenByDescending(t => t.DentroDaTolerancia).ThenBy(t => t.OrganisationId)
            .Select(t => (JsonNode)new JsonObject
            {
                ["organisationId"] = t.OrganisationId.ToString(),
                ["chamadas"] = t.Chamadas,
                ["conformes"] = t.Conformes,
                ["dentroDaTolerancia"] = t.DentroDaTolerancia,
                ["naoConformes"] = t.NaoConformes,
                ["disponibilidadeDoMes"] = t.DisponibilidadeDoMes,
                ["disponibilidadeLonga"] = t.DisponibilidadeLonga,
                ["situacaoDaDisponibilidadeLonga"] = Conformidade(t.DisponibilidadeLongaConforme),
                ["validacoes"] = Lista(t.DisponibilidadeLongaConforme == false ? [Validacoes.DisponibilidadeLonga] : []),
                ["piorP95"] = t.PiorP95 is { } pior ? new JsonObject
                {
                    ["p95"] = pior.P95DoPiorDia,
                    ["sla"] = pior.Sla,
                    ["endpoint"] = pior.Endpoint,
                    ["httpMethod"] = pior.HttpMethod,
                    ["versao"] = pior.Versao,
                } : null,
                ["limites"] = Json(t.Limites),
            });
        return Results.Json(new JsonObject
        {
            ["base"] = Base,
            ["mes"] = inicio.ToString("yyyy-MM", CultureInfo.InvariantCulture),
            ["situacao"] = Situacao(hoje <= fim),
            ["itens"] = new JsonArray([.. itens]),
        });
    }

    private static async Task<IResult> Endpoints(HttpContext contexto, ILeituraDoDesempenho leitura, TimeProvider tempo)
    {
        var parametros = new Parametros(contexto);
        var hoje = Hoje(tempo);
        var (inicio, fim) = parametros.Mes(hoje);
        var transmissora = parametros.Transmissora();
        if (parametros.Problema() is { } problema)
        {
            return problema;
        }

        var doMes = (await DoMes(leitura, inicio, fim, hoje, transmissora, contexto.RequestAborted).ConfigureAwait(false)).SingleOrDefault();
        var itens = (doMes?.Endpoints ?? []).OrderByDescending(e => e.Gravidade).ThenBy(e => e.Endpoint, StringComparer.Ordinal)
            .Select(e => (JsonNode)new JsonObject
            {
                ["endpoint"] = e.Endpoint,
                ["httpMethod"] = e.HttpMethod,
                ["versao"] = e.Versao,
                ["frequencyClass"] = e.FrequencyClass,
                ["sla"] = e.Sla,
                ["chamadas"] = e.Chamadas,
                ["disponibilidade"] = e.Disponibilidade,
                ["p95DoPiorDia"] = e.P95DoPiorDia,
                ["situacaoDoMes"] = e.EmRisco ? "em-risco" : e.Conforme ? "conforme" : "nao-conforme",
                ["emRisco"] = e.EmRisco,
                ["validacoes"] = Lista(e.Validacoes),
                ["dias"] = new JsonArray([.. e.Dias.Select(d => (JsonNode)new JsonObject
                {
                    ["dia"] = Dominio(d.Dia),
                    ["situacaoDoTempo"] = Pcm.Dominio.Desempenho.Situacao.Nome(d.SituacaoDoTempo),
                })]),
                ["limites"] = Json(e.Limites),
            });
        return Results.Json(new JsonObject
        {
            ["base"] = Base,
            ["mes"] = inicio.ToString("yyyy-MM", CultureInfo.InvariantCulture),
            ["situacao"] = Situacao(hoje <= fim),
            ["organisationId"] = transmissora.ToString(),
            ["itens"] = new JsonArray([.. itens]),
        });
    }

    private static async Task<IResult> Dias(HttpContext contexto, ILeituraDoDesempenho leitura, TimeProvider tempo)
    {
        var parametros = new Parametros(contexto);
        var hoje = Hoje(tempo);
        var (inicio, fim) = parametros.Mes(hoje);
        var grupo = parametros.Grupo();
        if (parametros.Problema() is { } problema)
        {
            return problema;
        }

        var linhas = await leitura.Dias(inicio, fim, grupo.Transmissora, contexto.RequestAborted).ConfigureAwait(false);
        var itens = linhas.Where(l => l.Nivel == "endpoint" && l.Grupo == grupo).OrderBy(l => l.Dia.Dia)
            .Select(l => (JsonNode)DiaJson(l.Dia, hoje));
        return Results.Json(new JsonObject
        {
            ["base"] = Base,
            ["mes"] = inicio.ToString("yyyy-MM", CultureInfo.InvariantCulture),
            ["itens"] = new JsonArray([.. itens]),
        });
    }

    private static JsonObject DiaJson(DiaDeDesempenho d, DateOnly hoje) => new()
    {
        ["dia"] = Dominio(d.Dia),
        ["situacao"] = Situacao(d.Dia >= hoje),
        ["chamadas"] = d.Totais.Chamadas,
        ["chamadasDoP95"] = d.ChamadasDoP95,
        ["p95"] = d.P95,
        ["sla"] = d.Sla,
        ["situacaoDoTempo"] = Pcm.Dominio.Desempenho.Situacao.Nome(d.SituacaoDoTempo),
        ["disponibilidade"] = d.Totais.Disponibilidade,
        ["situacaoDaDisponibilidade"] = Conformidade(d.DisponibilidadeConforme),
        ["sucessos"] = d.Totais.Sucessos,
        ["erros"] = d.Totais.Erros,
        ["recusas"] = d.Totais.Recusas,
        ["limites"] = Json(Limites.De(d.Totais)),
        ["validacoes"] = Lista(d.Validacoes),
    };

    private static async Task<IResult> Horas(HttpContext contexto, ILeituraDoDesempenho leitura)
    {
        var parametros = new Parametros(contexto);
        var dia = parametros.Dia();
        var grupo = parametros.Grupo();
        if (parametros.Problema() is { } problema)
        {
            return problema;
        }

        var horas = await leitura.Horas(dia, grupo, contexto.RequestAborted).ConfigureAwait(false);
        var itens = horas.Select(h =>
        {
            var totais = Totais.De(h.Contagens);
            return (JsonNode)new JsonObject
            {
                ["hora"] = h.Hora,
                ["chamadas"] = totais.Chamadas,
                ["erros"] = totais.Erros,
                ["disponibilidade"] = totais.Disponibilidade,
                ["p95"] = h.P95,
                ["limites"] = Json(Limites.De(totais)),
            };
        });
        return Results.Json(new JsonObject { ["base"] = Base, ["dia"] = Dominio(dia), ["itens"] = new JsonArray([.. itens]) });
    }

    private static async Task<IResult> Erros(HttpContext contexto, ILeituraDoDesempenho leitura, TimeProvider tempo)
    {
        var parametros = new Parametros(contexto);
        var de = parametros.Instante("de");
        var ate = parametros.Instante("ate");
        var transmissora = parametros.Transmissora();
        var endpoint = parametros.Texto("endpoint", obrigatorio: false);
        var metodo = parametros.Texto("metodo", obrigatorio: false);
        if (parametros.Erros.Count == 0 && (ate <= de || ate - de > JanelaMaxima))
        {
            parametros.Erros.Add(new("ate", "a janela entre de e ate vai até 90 dias, com ate depois de de"));
        }

        if (parametros.Problema() is { } problema)
        {
            return problema;
        }

        var agora = tempo.GetUtcNow();
        var grupos = await leitura.Erros(de, ate, transmissora, endpoint, metodo, contexto.RequestAborted).ConfigureAwait(false);
        var itens = grupos
            .Select(g => (Grupo: g, Classe: Classificacao.Classificar(g.StatusCode, g.Outcome, g.TempoValido)))
            .Where(g => g.Classe is ClasseDaChamada.Erro or ClasseDaChamada.Recusa or ClasseDaChamada.Limite)
            .GroupBy(g => (g.Grupo.StatusCode, g.Grupo.ErrorCode, g.Grupo.Outcome, g.Classe))
            .Select(g => (Chave: g.Key, Ocorrencias: g.Sum(x => x.Grupo.Ocorrencias), Primeira: g.Min(x => x.Grupo.PrimeiraEm), Ultima: g.Max(x => x.Grupo.UltimaEm)))
            .OrderByDescending(g => g.Ocorrencias)
            .Select(g => (JsonNode)new JsonObject
            {
                ["tipo"] = g.Chave.Classe switch { ClasseDaChamada.Erro => "erro", ClasseDaChamada.Limite => "limite", _ => "recusa" },
                ["statusCode"] = g.Chave.StatusCode,
                ["errorCode"] = g.Chave.ErrorCode.Length > 0 ? g.Chave.ErrorCode : null,
                ["outcome"] = g.Chave.Outcome,
                ["ocorrencias"] = g.Ocorrencias,
                ["primeiraEm"] = Instante(g.Primeira),
                ["ultimaEm"] = Instante(g.Ultima),
                ["aindaAcontecendo"] = g.Ultima >= agora - AindaAcontecendo,
            });
        return Results.Json(new JsonObject { ["base"] = Base, ["itens"] = new JsonArray([.. itens]) });
    }

    private static async Task<IResult> Evidencias(HttpContext contexto, ILeituraDoDesempenho leitura)
    {
        var parametros = new Parametros(contexto);
        var dia = parametros.Dia();
        var grupo = parametros.Grupo();
        var status = parametros.Texto("statusCode", obrigatorio: false);
        var codigo = parametros.Texto("errorCode", obrigatorio: false);
        var outcome = parametros.Texto("outcome", obrigatorio: false);
        var lentas = parametros.Texto("lentas", obrigatorio: false) == "true";
        int? statusCode = null;
        if (status is not null && int.TryParse(status, NumberStyles.None, CultureInfo.InvariantCulture, out var numero))
        {
            statusCode = numero;
        }
        else if (status is not null)
        {
            parametros.Erros.Add(new("statusCode", "statusCode deve ser um número"));
        }

        if (new object?[] { status, codigo, outcome, lentas ? true : null }.Count(v => v is not null) != 1)
        {
            parametros.Erros.Add(new("filtro", "informe exatamente um entre statusCode, errorCode, outcome e lentas=true"));
        }

        if (parametros.Problema() is { } problema)
        {
            return problema;
        }

        var evidencias = await leitura.Evidencias(dia, grupo, new FiltroDeEvidencia(statusCode, codigo, outcome, lentas), contexto.RequestAborted).ConfigureAwait(false);
        var itens = evidencias.Select(e => (JsonNode)new JsonObject
        {
            ["fapiInteractionId"] = e.FapiInteractionId,
            ["timestamp"] = Instante(e.Timestamp),
            ["statusCode"] = e.StatusCode,
            ["outcome"] = e.Outcome,
            ["processTimespan"] = e.ProcessTimespan,
            ["attempt"] = e.Attempt,
            ["correlationId"] = e.CorrelationId,
        });
        return Results.Json(new JsonObject { ["base"] = Base, ["itens"] = new JsonArray([.. itens]) });
    }

    /// <summary>As medições de uma chamada nos últimos 90 dias (UC12, só a medição), ou 404.</summary>
    private static async Task<IResult> Chamada(HttpContext contexto, ILeituraDeChamadas leitura, TimeProvider tempo, string fapiInteractionId)
    {
        var agora = tempo.GetUtcNow();
        var pedido = new PedidoDeConsulta(null, null, null, fapiInteractionId, agora.AddMinutes(1) - JanelaMaxima, agora.AddMinutes(1), null, CriterioDaConsulta.LimiteMaximo, null);
        var (criterio, _) = CriterioDaConsulta.Conferir(pedido);
        var medicoes = criterio is null ? [] : (await leitura.Consultar(criterio, contexto.RequestAborted).ConfigureAwait(false)).Itens;
        if (medicoes.Count == 0)
        {
            return Problemas.Criar(contexto, StatusCodes.Status404NotFound, "chamada-desconhecida", "Nenhuma medição com este fapiInteractionId nos últimos 90 dias");
        }

        return Results.Json(new JsonObject
        {
            ["fapiInteractionId"] = fapiInteractionId.ToLowerInvariant(),
            ["medicoes"] = new JsonArray([.. medicoes.OrderBy(m => m["timestamp"]!.GetValue<string>(), StringComparer.Ordinal)]),
        });
    }

    private static string? Conformidade(bool? conforme) => conforme switch { true => "conforme", false => "nao-conforme", _ => null };

    private static JsonArray Lista(IEnumerable<string> valores) => new([.. valores.Select(v => (JsonNode)v)]);

    private static JsonObject Json(Limites l) => new() { ["429"] = l.L429, ["423"] = l.L423, ["529"] = l.L529, ["202"] = l.S202 };

    private static string Dominio(DateOnly dia) => dia.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static string Instante(DateTimeOffset valor) => valor.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);
}
