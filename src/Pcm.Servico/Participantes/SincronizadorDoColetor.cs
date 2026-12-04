using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Pcm.Dominio.Participantes;

namespace Pcm.Servico.Participantes;

/// <summary>
/// O cadastro de participantes no ambiente local (PA32, research R6): a cada intervalo, lê as transmissoras do Coletor
/// (<c>GET /api/v1/transmissoras</c>, paginado) e grava cada uma como transmissora; a própria instituição vem da
/// configuração, como receptora. Com o Coletor fora do ar, o cadastro fica como está.
/// </summary>
public sealed partial class SincronizadorDoColetor(
    HttpClient http, OpcoesDoPcm opcoes, IRepositorioDeParticipantes repositorio, MetricasDoPcm metricas, TimeProvider tempo,
    ILogger<SincronizadorDoColetor> log) : BackgroundService
{
    public const int Limite = 500;
    private const int MaximoDePaginas = 100;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();
        while (!stoppingToken.IsCancellationRequested)
        {
            await Sincronizar(stoppingToken).ConfigureAwait(false);
            await Task.Delay(opcoes.Coletor.Intervalo, tempo, stoppingToken).ConfigureAwait(false);
        }
    }

    /// <summary>Uma rodada: verdadeiro quando o Coletor respondeu todas as páginas.</summary>
    public async Task<bool> Sincronizar(CancellationToken cancelamento)
    {
        var agora = tempo.GetUtcNow();
        if (opcoes.Participantes.InstituicaoPropria.OrganisationId is { } propria)
        {
            await repositorio.Gravar([Participante.DaConfiguracao(propria, opcoes.Participantes.InstituicaoPropria.Nome, agora)], cancelamento).ConfigureAwait(false);
        }

        if (opcoes.Coletor.Url is not { } url)
        {
            return false;
        }

        try
        {
            var transmissoras = new List<Participante>();
            string? cursor = null;
            for (var pagina = 0; pagina < MaximoDePaginas; pagina++)
            {
                var caminho = $"api/v1/transmissoras?limite={Limite}" + (cursor is null ? "" : $"&cursor={Uri.EscapeDataString(cursor)}");
                using var pedido = new HttpRequestMessage(HttpMethod.Get, new Uri(new Uri(url.ToString().TrimEnd('/') + "/"), caminho));
                pedido.Headers.Authorization = new AuthenticationHeaderValue("Bearer", opcoes.Coletor.Token);
                pedido.Headers.Add("X-Correlation-Id", Guid.NewGuid().ToString());
                pedido.Headers.Add("X-Usuario", "validador-pcm");
                pedido.Headers.Add("X-Perfil", "engenharia");
                using var resposta = await http.SendAsync(pedido, cancelamento).ConfigureAwait(false);
                resposta.EnsureSuccessStatusCode();
                var corpo = await resposta.Content.ReadFromJsonAsync<JsonObject>(cancelamento).ConfigureAwait(false);
                foreach (var item in (corpo?["itens"] as JsonArray ?? []).OfType<JsonObject>())
                {
                    if (Guid.TryParse(item["organisationId"]?.GetValue<string>(), out var id) && item["nome"]?.GetValue<string>() is { Length: > 0 } nome)
                    {
                        transmissoras.Add(Participante.DoColetor(id, nome, agora));
                    }
                }

                cursor = corpo?["proximoCursor"]?.GetValue<string>();
                if (string.IsNullOrEmpty(cursor))
                {
                    break;
                }
            }

            await repositorio.Gravar(transmissoras, cancelamento).ConfigureAwait(false);
            metricas.Sincronizacoes.Add(1, new KeyValuePair<string, object?>("resultado", "ok"));
            LogSincronizado(log, transmissoras.Count);
            return true;
        }
        catch (Exception erro) when (erro is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException or InvalidOperationException && !cancelamento.IsCancellationRequested)
        {
            metricas.Sincronizacoes.Add(1, new KeyValuePair<string, object?>("resultado", "falha"));
            LogFalha(log, erro.Message);
            return false;
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Cadastro de participantes: {Transmissoras} transmissoras do Coletor")]
    private static partial void LogSincronizado(ILogger logger, int transmissoras);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Coletor indisponível para o cadastro de participantes, o cadastro fica como está: {Motivo}")]
    private static partial void LogFalha(ILogger logger, string motivo);
}
