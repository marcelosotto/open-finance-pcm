using System.Globalization;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Pcm.Dominio.Desempenho;
using Pcm.Servico.Armazenamento;
using static Pcm.Servico.Desempenho.ConsultasDoDesempenho;

namespace Pcm.Servico.Desempenho;

/// <summary>
/// O cálculo do desempenho no worker (research R1, R4 e R5 da spec 002): a cada rodada, os dias com evento chegado desde a
/// anterior (e o dia corrente) são recalculados de <c>eventos_medicao FINAL</c> e gravados em <c>desempenho_dia</c>, por
/// endpoint e por transmissora. Na partida, a marca é 90 dias atrás.
/// </summary>
public sealed partial class CalculoDoDesempenho(
    ClienteClickHouse cliente, AplicacaoDasMigracoes migracoes, TimeProvider tempo, ILogger<CalculoDoDesempenho> log) : BackgroundService
{
    public static readonly TimeSpan Intervalo = TimeSpan.FromSeconds(30);
    public static readonly TimeSpan Folga = TimeSpan.FromMinutes(1);
    public const int DiasNaPartida = 90;

    private DateTimeOffset? _marca;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await migracoes.Pronto.WaitAsync(stoppingToken).ConfigureAwait(false);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await Rodar(stoppingToken).ConfigureAwait(false);
            }
            catch (Exception erro) when (erro is HttpRequestException or ClickHouseException or TaskCanceledException && !stoppingToken.IsCancellationRequested)
            {
                LogFalha(log, erro.Message);
            }

            await Task.Delay(Intervalo, tempo, stoppingToken).ConfigureAwait(false);
        }
    }

    /// <summary>Uma rodada: devolve os dias recalculados.</summary>
    public async Task<IReadOnlyList<DateOnly>> Rodar(CancellationToken cancelamento)
    {
        var agora = tempo.GetUtcNow();
        var desde = (_marca ?? agora.AddDays(-DiasNaPartida)) - Folga;
        var (sql, parametros) = DiasTocados(cliente.Banco, desde);
        var dias = (await cliente.Consultar(sql, parametros, cancelamento).ConfigureAwait(false))
            .Select(l => DateOnly.ParseExact(Texto(l, "dia"), "yyyy-MM-dd", CultureInfo.InvariantCulture))
            .Append(DateOnly.FromDateTime(agora.UtcDateTime))
            .Distinct()
            .Order()
            .ToList();
        foreach (var dia in dias)
        {
            await Recalcular(dia, cancelamento).ConfigureAwait(false);
        }

        _marca = agora;
        LogRodada(log, dias.Count);
        return dias;
    }

    /// <summary>Recalcula um dia, nos dois níveis.</summary>
    public async Task Recalcular(DateOnly dia, CancellationToken cancelamento)
    {
        var (sqlContagens, pContagens) = Contagens(cliente.Banco, dia);
        var contagens = (await cliente.Consultar(sqlContagens, pContagens, cancelamento).ConfigureAwait(false))
            .Select(LeituraDoDesempenhoNoClickHouse.Contagem).ToList();
        if (contagens.Count == 0)
        {
            return;
        }

        var (sqlEndpoint, pEndpoint) = P95(cliente.Banco, dia, porTransmissora: false, porHora: false);
        var (sqlTransmissora, pTransmissora) = P95(cliente.Banco, dia, porTransmissora: true, porHora: false);
        var p95DoEndpoint = await LerP95(sqlEndpoint, pEndpoint, cancelamento).ConfigureAwait(false);
        var p95DaTransmissora = await LerP95(sqlTransmissora, pTransmissora, cancelamento).ConfigureAwait(false);
        var calculadoEm = tempo.GetUtcNow();

        var linhas = new List<JsonObject>();
        foreach (var grupo in contagens.GroupBy(c => c.Grupo))
        {
            var p95 = p95DoEndpoint.GetValueOrDefault(grupo.Key) ?? new P95DoGrupo(null, 0, string.Empty);
            linhas.Add(Linha("endpoint", dia, grupo.Key, Totais.De(grupo.Select(c => c.Contagem)), p95, calculadoEm));
        }

        foreach (var transmissora in contagens.GroupBy(c => c.Grupo.Transmissora))
        {
            var grupo = new GrupoDoEndpoint(transmissora.Key, string.Empty, string.Empty, string.Empty);
            var p95 = p95DaTransmissora.GetValueOrDefault(grupo) ?? new P95DoGrupo(null, 0, string.Empty);
            linhas.Add(Linha("transmissora", dia, grupo, Totais.De(transmissora.Select(c => c.Contagem)), p95 with { FrequencyClass = string.Empty }, calculadoEm));
        }

        await cliente.Inserir(Migracoes.TabelaDoDesempenho, linhas, cancelamento).ConfigureAwait(false);
    }

    private async Task<Dictionary<GrupoDoEndpoint, P95DoGrupo>> LerP95(string sql, Dictionary<string, string> parametros, CancellationToken cancelamento) =>
        (await cliente.Consultar(sql, parametros, cancelamento).ConfigureAwait(false)).ToDictionary(
            l => new GrupoDoEndpoint(Guid.Parse(Texto(l, "transmissora")), Texto(l, "ep"), Texto(l, "metodo"), Texto(l, "versao")),
            l => new P95DoGrupo(Numero(l, "p95"), Numero(l, "n") ?? 0, Texto(l, "classe")));

    /// <summary>A linha de <c>desempenho_dia</c>, com os nomes do data-model.</summary>
    public static JsonObject Linha(string nivel, DateOnly dia, GrupoDoEndpoint grupo, Totais t, P95DoGrupo p95, DateTimeOffset calculadoEm)
    {
        ArgumentNullException.ThrowIfNull(grupo);
        ArgumentNullException.ThrowIfNull(t);
        ArgumentNullException.ThrowIfNull(p95);
        return new JsonObject
        {
            ["nivel"] = nivel,
            ["dia"] = Dia(dia),
            ["server_org_id"] = grupo.Transmissora.ToString(),
            ["endpoint"] = grupo.Endpoint,
            ["http_method"] = grupo.HttpMethod,
            ["versao"] = grupo.Versao,
            ["frequency_class"] = p95.FrequencyClass,
            ["chamadas"] = t.Chamadas,
            ["sucessos"] = t.Sucessos,
            ["erros"] = t.Erros,
            ["recusas"] = t.Recusas,
            ["excluidas"] = t.Excluidas,
            ["limite_429"] = t.Limite429,
            ["limite_423"] = t.Limite423,
            ["limite_529"] = t.Limite529,
            ["status_202"] = t.Status202,
            ["minutos_com_valor"] = t.MinutosComValor,
            ["disponibilidade"] = t.Disponibilidade,
            ["p95"] = p95.P95,
            ["chamadas_p95"] = p95.Chamadas,
            ["calculado_em"] = Data(calculadoEm),
        };
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Desempenho recalculado: {Dias} dias")]
    private static partial void LogRodada(ILogger logger, int dias);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Cálculo do desempenho falhou, nova tentativa na próxima rodada: {Motivo}")]
    private static partial void LogFalha(ILogger logger, string motivo);
}
