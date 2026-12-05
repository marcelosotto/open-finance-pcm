using System.Net.Http.Json;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Pcm.Dominio.Desempenho;
using Pcm.Dominio.Ocorrencias;
using Pcm.Servico.Armazenamento;
using Pcm.Servico.Desempenho;

namespace Pcm.Servico.Ocorrencias;

/// <summary>Os destinos dos alertas: só referências (no local, sem nenhum, o alerta fica no painel). RN73, PA09.</summary>
public sealed class OpcoesDosAlertas
{
    /// <summary>Destino (<c>chat</c>, <c>incidentes</c>, <c>conformidade</c>) → URL do webhook.</summary>
    public Dictionary<string, Uri> Webhooks { get; set; } = new(StringComparer.Ordinal);

    public TimeSpan Intervalo { get; set; } = TimeSpan.FromMinutes(1);

    /// <summary>Quantos dias para trás as falhas de cada dia são reconferidas (o atraso tolerado é de 7 dias).</summary>
    public int DiasReconferidos { get; set; } = 7;
}

/// <summary>Leva o alerta a um destino; o painel é a própria ocorrência.</summary>
public interface INotificador
{
    /// <summary>Verdadeiro quando entregou ou quando o destino não está configurado; falso para tentar de novo.</summary>
    Task<bool> Enviar(Ocorrencia ocorrencia, Destino destino, CancellationToken cancelamento);
}

/// <summary>O alerta por webhook, só com o que a ocorrência já mostra (nada de hash nem de dado do cliente).</summary>
public sealed partial class NotificadorPorWebhook(HttpClient http, OpcoesDoPcm opcoes, ILogger<NotificadorPorWebhook> log) : INotificador
{
    public async Task<bool> Enviar(Ocorrencia ocorrencia, Destino destino, CancellationToken cancelamento)
    {
        ArgumentNullException.ThrowIfNull(ocorrencia);
        if (destino == Destino.Painel || !opcoes.Alertas.Webhooks.TryGetValue(Regras.Nome(destino), out var url))
        {
            return true;
        }

        try
        {
            using var resposta = await http.PostAsJsonAsync(url, new
            {
                ocorrencia = ocorrencia.Id,
                validacao = ocorrencia.Chave.Validacao,
                organizacao = ocorrencia.Chave.Organizacao,
                endpoint = ocorrencia.Chave.Endpoint,
                httpMethod = ocorrencia.Chave.HttpMethod,
                severidade = Regras.Nome(ocorrencia.Severidade),
                nivel = Regras.Nome(ocorrencia.Nivel),
                descricao = ocorrencia.Descricao,
                contagem = ocorrencia.Contagem,
                link = $"/api/v1/ocorrencias/{ocorrencia.Id}",
            }, cancelamento).ConfigureAwait(false);
            return resposta.IsSuccessStatusCode;
        }
        catch (Exception erro) when (erro is HttpRequestException or TaskCanceledException && !cancelamento.IsCancellationRequested)
        {
            LogFalha(log, Regras.Nome(destino), erro.Message);
            return false;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Alerta para {Destino} não entregue, nova tentativa na próxima avaliação: {Motivo}")]
    private static partial void LogFalha(ILogger logger, string destino, string motivo);
}

/// <summary>
/// A avaliação das ocorrências de desempenho no worker (spec 003): lê <c>desempenho_dia</c>, aponta as falhas da
/// VAL-65 à VAL-68, junta nas ocorrências, fecha as que o dado atrasado consertou e alerta uma vez por abertura.
/// </summary>
public sealed partial class AvaliacaoDasOcorrencias(
    ILeituraDoDesempenho leitura, IRepositorioDeOcorrencias repositorio, Metas.IRepositorioDeMetas metas, INotificador notificador, OpcoesDoPcm opcoes,
    AplicacaoDasMigracoes migracoes, TimeProvider tempo, ILogger<AvaliacaoDasOcorrencias> log) : BackgroundService
{
    public static readonly IReadOnlyList<string> ValidacoesDoDesempenho =
        [Validacoes.DiaNaoConforme, Validacoes.MesEmRisco, Validacoes.DisponibilidadeDiaria, Validacoes.DisponibilidadeLonga, Validacoes.LimitesAcimaDaMeta];

    private const string Sistema = "validador-pcm";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await migracoes.Pronto.WaitAsync(stoppingToken).ConfigureAwait(false);
        if (repositorio is OcorrenciasNoMongo mongo)
        {
            await mongo.CriarIndices(stoppingToken).ConfigureAwait(false);
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await Avaliar(stoppingToken).ConfigureAwait(false);
            }
            catch (Exception erro) when (erro is HttpRequestException or ClickHouseException or MongoDB.Driver.MongoException or TimeoutException or TaskCanceledException && !stoppingToken.IsCancellationRequested)
            {
                LogFalha(log, erro.Message);
            }

            await Task.Delay(opcoes.Alertas.Intervalo, tempo, stoppingToken).ConfigureAwait(false);
        }
    }

    /// <summary>Uma avaliação: devolve quantas ocorrências mudaram.</summary>
    public async Task<int> Avaliar(CancellationToken cancelamento)
    {
        var agora = tempo.GetUtcNow();
        var hoje = DateOnly.FromDateTime(agora.UtcDateTime);
        var inicioDoMes = new DateOnly(hoje.Year, hoje.Month, 1);
        var fimDoMes = inicioDoMes.AddMonths(1).AddDays(-1);
        var reconferidoDesde = hoje.AddDays(-opcoes.Alertas.DiasReconferidos);
        var linhas = await leitura.Dias(MontagemDoMes.InicioDaLeitura(inicioDoMes, fimDoMes, hoje), hoje, null, cancelamento).ConfigureAwait(false);

        var falhas = FalhasDoDesempenho.DosDias(linhas
                .Where(l => l.Nivel == "endpoint" && l.Dia.Dia >= reconferidoDesde)
                .Select(l => new DiaDoEndpoint(l.Grupo.Transmissora, l.Grupo.Endpoint, l.Grupo.HttpMethod, l.Grupo.Versao, l.Dia)))
            .ToList();
        var metaDosLimites = (await metas.Obter(cancelamento).ConfigureAwait(false)).Interna(Dominio.Metas.Catalogo.LimitesPorDia);
        falhas.AddRange(linhas
            .Where(l => l.Nivel == "transmissora" && l.Dia.Dia >= reconferidoDesde)
            .Select(l => FalhasDoDesempenho.DosLimites(l.Grupo.Transmissora, l.Dia, metaDosLimites))
            .OfType<Falha>());
        foreach (var transmissora in MontagemDoMes.Transmissoras(linhas, inicioDoMes, fimDoMes, hoje))
        {
            falhas.AddRange(transmissora.Endpoints.Select(e => FalhasDoDesempenho.DoMes(transmissora.OrganisationId, e)).OfType<Falha>());
            if (FalhasDoDesempenho.DaTransmissora(transmissora) is { } longa)
            {
                falhas.Add(longa);
            }
        }

        var mudaram = 0;
        foreach (var falha in falhas)
        {
            mudaram += await Registrar(falha, agora, cancelamento).ConfigureAwait(false) ? 1 : 0;
        }

        // O dado atrasado: as abertas cujos dias reconferidos não falham mais.
        var porChave = falhas.GroupBy(f => f.Chave).ToDictionary(g => g.Key, g => (IReadOnlySet<DateOnly>)g.Select(f => f.Dia).ToHashSet());
        foreach (var aberta in await repositorio.Abertas([.. ValidacoesDoDesempenho], cancelamento).ConfigureAwait(false))
        {
            var desde = aberta.Chave.Validacao is Validacoes.DiaNaoConforme or Validacoes.DisponibilidadeDiaria or Validacoes.LimitesAcimaDaMeta ? reconferidoDesde : DateOnly.MinValue;
            if (Regras.ConferirDias(aberta, porChave.GetValueOrDefault(aberta.Chave) ?? new HashSet<DateOnly>(), desde, agora) is { } conferida)
            {
                var mudanca = conferida.Estado != aberta.Estado ? new Mudanca(agora, Sistema, Sistema, "O recálculo do desempenho não aponta mais a falha (dado atrasado).", aberta.Estado, conferida.Estado, null) : null;
                await repositorio.Salvar(conferida, aberta.Versao, mudanca, cancelamento).ConfigureAwait(false);
                mudaram++;
            }
        }

        // O alerta, uma vez por abertura (RN73).
        foreach (var aberta in await repositorio.Abertas([.. ValidacoesDoDesempenho], cancelamento).ConfigureAwait(false))
        {
            if (aberta.JaAlertou)
            {
                continue;
            }

            var impacto = aberta.Severidade == Severidade.Critica;
            var entregues = true;
            foreach (var destino in Regras.DestinosDo(aberta.Nivel, impacto))
            {
                entregues &= await notificador.Enviar(aberta, destino, cancelamento).ConfigureAwait(false);
            }

            if (entregues && Regras.Alertar(aberta, impacto, agora) is { } alertada)
            {
                await repositorio.Salvar(alertada, aberta.Versao, null, cancelamento).ConfigureAwait(false);
                mudaram++;
            }
        }

        LogAvaliacao(log, falhas.Count, mudaram);
        return mudaram;
    }

    private async Task<bool> Registrar(Falha falha, DateTimeOffset agora, CancellationToken cancelamento)
    {
        var atual = await repositorio.PorChave(falha.Chave, cancelamento).ConfigureAwait(false);
        var precisaDeEvidencia = atual is null || atual.Encerrada || !atual.Dias.ContainsKey(falha.Dia) || atual.Evidencias.Count < Ocorrencia.MaximoDeEvidencias;
        if (precisaDeEvidencia && Filtro(falha.Chave.Validacao) is { } filtro)
        {
            var grupo = new GrupoDoEndpoint(falha.Chave.Organizacao, falha.Chave.Endpoint, falha.Chave.HttpMethod, falha.Chave.ApiVersion);
            var evidencias = await leitura.Evidencias(falha.Dia, grupo, filtro, cancelamento).ConfigureAwait(false);
            falha = falha with { Evidencias = [.. evidencias.Select(e => e.FapiInteractionId)] };
        }
        else if (atual is not null)
        {
            falha = falha with { Evidencias = atual.Evidencias };
        }

        var nova = Regras.Registrar(atual, falha, agora, Guid.NewGuid);
        if (atual is not null && nova.Versao == atual.Versao)
        {
            return false;
        }

        Mudanca? mudanca = atual is null
            ? new Mudanca(agora, Sistema, Sistema, falha.Descricao, null, nova.Estado, null)
            : nova.Estado != atual.Estado ? new Mudanca(agora, Sistema, Sistema, $"A falha voltou em {falha.Dia:yyyy-MM-dd}: {falha.Descricao}", atual.Estado, nova.Estado, null) : null;
        try
        {
            await repositorio.Salvar(nova, atual?.Versao ?? 0, mudanca, cancelamento).ConfigureAwait(false);
            return true;
        }
        catch (VersaoMudouException)
        {
            // Uma pessoa mudou a ocorrência ao mesmo tempo: a próxima avaliação junta a falha na versão nova.
            return false;
        }
    }

    /// <summary>VAL-65: as mais lentas; VAL-67: os erros mais recentes; as agregadas não têm evidência.</summary>
    public static FiltroDeEvidencia? Filtro(string validacao) => validacao switch
    {
        Validacoes.DiaNaoConforme => new FiltroDeEvidencia(null, null, null, Lentas: true),
        Validacoes.DisponibilidadeDiaria => new FiltroDeEvidencia(null, null, null, Lentas: false, Erros: true),
        _ => null,
    };

    [LoggerMessage(Level = LogLevel.Information, Message = "Ocorrências avaliadas: {Falhas} falhas de desempenho, {Mudaram} ocorrências mudaram")]
    private static partial void LogAvaliacao(ILogger logger, int falhas, int mudaram);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Avaliação das ocorrências falhou, nova tentativa na próxima rodada: {Motivo}")]
    private static partial void LogFalha(ILogger logger, string motivo);
}
