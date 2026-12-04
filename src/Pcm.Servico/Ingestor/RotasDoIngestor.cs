using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Pcm.Dominio.Ingestao;

namespace Pcm.Servico.Ingestor;

/// <summary>A resposta do ingestor: <c>{"rejected": [...]}</c>, com a lista vazia quando tudo entrou.</summary>
public sealed record RespostaDoIngestor(IReadOnlyList<Recusa> Rejected);

/// <summary>
/// <c>POST /ingestao/v1/{fluxo}</c> (UC01, ADR-002, contracts/ingestao.md): autentica o produtor, aplica a cota dele,
/// confere cada evento contra o contrato, grava os aceitos no log e responde 202 depois da confirmação, com as recusas
/// por posição (a partir de 0).
/// </summary>
public static class RotasDoIngestor
{
    public const int MaxEventos = 5_000;
    public const int MaxBytes = 5 * 1024 * 1024;
    public const string CampoDaChegada = "receivedAt";

    public static void Mapear(IEndpointRouteBuilder rotas)
    {
        rotas.MapPost("/ingestao/v1/{fluxo}", Receber);
    }

    private static async Task<IResult> Receber(string fluxo, HttpContext contexto, OpcoesDoPcm opcoes, ILogDeEventos log, LimiteDeTaxa taxa, TimeProvider tempo, MetricasDoPcm metricas)
    {
        var resultado = await Processar(fluxo, contexto, opcoes, log, taxa, tempo, metricas).ConfigureAwait(false);
        metricas.Lotes.Add(1, new KeyValuePair<string, object?>("status", resultado.Status));
        return resultado.Resposta;
    }

    private static async Task<(int Status, IResult Resposta)> Processar(
        string fluxo, HttpContext contexto, OpcoesDoPcm opcoes, ILogDeEventos log, LimiteDeTaxa taxa, TimeProvider tempo, MetricasDoPcm metricas)
    {
        if (Problemas.Produtor(contexto.Request, opcoes.Ingestor.ProdutoresOuPadrao(opcoes.TokenDeServico)) is not { } produtor)
        {
            return Erro(contexto, StatusCodes.Status401Unauthorized, "sem-credencial", "Sem credencial do produtor");
        }

        if (fluxo != TiposDeEvento.ChamadaCapturada)
        {
            return Erro(contexto, StatusCodes.Status404NotFound, "fluxo-desconhecido", "Fluxo desconhecido");
        }

        if (!opcoes.Ingestor.PodeEscrever(produtor, fluxo))
        {
            return Erro(contexto, StatusCodes.Status403Forbidden, "fluxo-proibido", "O produtor não escreve neste fluxo");
        }

        var bytes = await Ler(contexto.Request, contexto.RequestAborted).ConfigureAwait(false);
        if (bytes is null)
        {
            return Erro(contexto, StatusCodes.Status400BadRequest, "lote-invalido", "Lote que não é gzip válido");
        }

        if (bytes.Length > MaxBytes)
        {
            return Erro(contexto, StatusCodes.Status413PayloadTooLarge, "lote-grande", "Lote acima de 5 MB");
        }

        JsonDocument documento;
        try
        {
            documento = JsonDocument.Parse(bytes);
        }
        catch (JsonException)
        {
            return Erro(contexto, StatusCodes.Status400BadRequest, "lote-invalido", "Lote que não é JSON");
        }

        using (documento)
        {
            var lote = documento.RootElement;
            if (lote.ValueKind != JsonValueKind.Array || lote.GetArrayLength() == 0)
            {
                return Erro(contexto, StatusCodes.Status400BadRequest, "lote-invalido", "O lote é um array JSON com ao menos um evento");
            }

            if (lote.GetArrayLength() > MaxEventos)
            {
                return Erro(contexto, StatusCodes.Status413PayloadTooLarge, "lote-grande", "Lote acima de 5.000 eventos");
            }

            if (taxa.Consumir(produtor, lote.GetArrayLength()) is { } espera)
            {
                contexto.Response.Headers.RetryAfter = espera.ToString(CultureInfo.InvariantCulture);
                return Erro(contexto, StatusCodes.Status429TooManyRequests, "cota-excedida", "Cota do produtor excedida", "Nenhum evento foi aceito; tente de novo depois do Retry-After.");
            }

            var chegada = tempo.GetUtcNow().UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);
            var recusas = new List<Recusa>();
            var aceitos = new List<EventoParaOLog>();
            var posicao = 0;
            foreach (var evento in lote.EnumerateArray())
            {
                if (ConferenciaDoEvento.Conferir(evento, opcoes.Ambiente) is { } motivo)
                {
                    recusas.Add(new Recusa(posicao, motivo));
                    metricas.Eventos.Add(1, new("resultado", "recusado"), new("motivo", Categoria(motivo)));
                }
                else
                {
                    var objeto = JsonNode.Parse(evento.GetRawText())!.AsObject();
                    objeto[CampoDaChegada] = chegada;
                    aceitos.Add(new EventoParaOLog(evento.GetProperty("serverOrgId").GetString()!, Encoding.UTF8.GetBytes(objeto.ToJsonString())));
                }

                posicao++;
            }

            try
            {
                if (aceitos.Count > 0)
                {
                    await log.Gravar(aceitos, contexto.RequestAborted).ConfigureAwait(false);
                }
            }
            catch (LogIndisponivelException)
            {
                contexto.Response.Headers.RetryAfter = "5";
                return Erro(contexto, StatusCodes.Status503ServiceUnavailable, "log-indisponivel", "Log indisponível", "Nenhum evento foi aceito; reenvie o lote inteiro.");
            }

            metricas.Eventos.Add(aceitos.Count, new KeyValuePair<string, object?>("resultado", "aceito"));
            return (StatusCodes.Status202Accepted, Results.Json(new RespostaDoIngestor(recusas), statusCode: StatusCodes.Status202Accepted));
        }
    }

    /// <summary>O motivo sem o valor que veio no evento, para a métrica não carregar dado.</summary>
    private static string Categoria(string motivo) => motivo.Split(':')[0];

    private static (int, IResult) Erro(HttpContext contexto, int status, string tipo, string titulo, string? detalhe = null) =>
        (status, Problemas.Criar(contexto, status, tipo, titulo, detalhe));

    private static async Task<byte[]?> Ler(HttpRequest pedido, CancellationToken cancelamento)
    {
        using var memoria = new MemoryStream();
        var gzip = pedido.Headers.ContentEncoding.ToString().Contains("gzip", StringComparison.OrdinalIgnoreCase);
        try
        {
            await using var descompressao = gzip ? new GZipStream(pedido.Body, CompressionMode.Decompress, leaveOpen: true) : null;
            var origem = descompressao ?? pedido.Body;
            var buffer = new byte[81920];
            int lidos;
            while ((lidos = await origem.ReadAsync(buffer, cancelamento).ConfigureAwait(false)) > 0)
            {
                memoria.Write(buffer, 0, lidos);
                if (memoria.Length > MaxBytes)
                {
                    break;
                }
            }
        }
        catch (InvalidDataException)
        {
            return null;
        }

        return memoria.ToArray();
    }
}
