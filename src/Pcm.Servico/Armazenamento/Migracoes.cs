using System.Globalization;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Pcm.Servico.Armazenamento;

/// <summary>
/// As tabelas do banco de eventos (data-model.md da spec 001), criadas na partida do papel <c>worker</c>. São
/// idempotentes: rodar de novo não muda nada.
/// </summary>
public static class Migracoes
{
    public const string TabelaDeMedicoes = "eventos_medicao";
    public const string TabelaDoDesempenho = "desempenho_dia";

    public static IReadOnlyList<string> Todas(string banco, int retencaoEmDias) =>
    [
        $"CREATE DATABASE IF NOT EXISTS {banco}",
        string.Create(CultureInfo.InvariantCulture, $"""
            CREATE TABLE IF NOT EXISTS {banco}.{TabelaDeMedicoes}
            (
                event_id UUID,
                role LowCardinality(String),
                source LowCardinality(String),
                environment LowCardinality(String),
                schema_version String,
                producer String,
                produced_at DateTime64(3, 'UTC'),
                received_at DateTime64(3, 'UTC'),
                fapi_interaction_id UUID,
                received_fapi_interaction_id Nullable(UUID),
                attempt UInt16,
                timestamp DateTime64(3, 'UTC'),
                process_timespan UInt32,
                time_to_first_byte Nullable(UInt32),
                http_method LowCardinality(String),
                endpoint_uri_prefix Nullable(String),
                endpoint Nullable(String),
                unknown_endpoint Bool,
                path String,
                api_version LowCardinality(Nullable(String)),
                family LowCardinality(Nullable(String)),
                frequency_class LowCardinality(Nullable(String)),
                response_bytes UInt64,
                status_code Nullable(UInt16),
                outcome LowCardinality(String),
                status_origin LowCardinality(String),
                client_org_id UUID,
                client_ss_id Nullable(UUID),
                server_org_id UUID,
                correlation_id Nullable(String),
                additional_info String,
                consent_id Nullable(String) MATERIALIZED nullIf(JSONExtractString(additional_info, 'consentId'), ''),
                error_codes Nullable(String) MATERIALIZED nullIf(JSONExtractString(additional_info, 'errorCodes'), ''),
                document_hash Nullable(FixedString(64)),
                account_hash Nullable(FixedString(64)),
                hmac_key_version Nullable(String),
                atrasado Bool,
                INDEX ix_fapi fapi_interaction_id TYPE bloom_filter GRANULARITY 4,
                INDEX ix_consent consent_id TYPE bloom_filter GRANULARITY 4,
                INDEX ix_document document_hash TYPE bloom_filter GRANULARITY 4,
                INDEX ix_account account_hash TYPE bloom_filter GRANULARITY 4
            )
            ENGINE = ReplacingMergeTree(received_at)
            PARTITION BY toYYYYMM(timestamp)
            ORDER BY (role, server_org_id, toStartOfHour(timestamp), fapi_interaction_id, event_id)
            TTL toDateTime(timestamp) + INTERVAL {retencaoEmDias} DAY
            """),
        $"""
            CREATE TABLE IF NOT EXISTS {banco}.{TabelaDoDesempenho}
            (
                nivel LowCardinality(String),
                dia Date,
                server_org_id UUID,
                endpoint String,
                http_method LowCardinality(String),
                versao LowCardinality(String),
                frequency_class LowCardinality(String),
                chamadas UInt64,
                sucessos UInt64,
                erros UInt64,
                recusas UInt64,
                excluidas UInt64,
                limite_429 UInt64,
                limite_423 UInt64,
                limite_529 UInt64,
                status_202 UInt64,
                minutos_com_valor UInt32,
                disponibilidade Nullable(Float64),
                p95 Nullable(UInt32),
                chamadas_p95 UInt64,
                calculado_em DateTime64(3, 'UTC')
            )
            ENGINE = ReplacingMergeTree(calculado_em)
            PARTITION BY toYYYYMM(dia)
            ORDER BY (nivel, server_org_id, dia, endpoint, http_method, versao)
            TTL dia + INTERVAL 13 MONTH
            """,
    ];

    public static async Task Aplicar(ClienteClickHouse cliente, OpcoesDoClickHouse opcoes, CancellationToken cancelamento)
    {
        ArgumentNullException.ThrowIfNull(cliente);
        ArgumentNullException.ThrowIfNull(opcoes);
        foreach (var sql in Todas(opcoes.Banco, opcoes.RetencaoEmDias))
        {
            await cliente.Executar(sql, cancelamento).ConfigureAwait(false);
        }
    }
}

/// <summary>Aplica as migrações na subida, tentando de novo enquanto o ClickHouse não responde.</summary>
public sealed partial class AplicacaoDasMigracoes(ClienteClickHouse cliente, OpcoesDoPcm opcoes, ILogger<AplicacaoDasMigracoes> log) : BackgroundService
{
    private readonly TaskCompletionSource _pronto = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Completa quando as tabelas existem.</summary>
    public Task Pronto => _pronto.Task;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await Migracoes.Aplicar(cliente, opcoes.ClickHouse, stoppingToken).ConfigureAwait(false);
                LogAplicadas(log);
                _pronto.TrySetResult();
                return;
            }
            catch (Exception erro) when (erro is HttpRequestException or ClickHouseException or TaskCanceledException && !stoppingToken.IsCancellationRequested)
            {
                LogTentativa(log, erro.Message);
                await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken).ConfigureAwait(false);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Tabelas do ClickHouse prontas")]
    private static partial void LogAplicadas(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "ClickHouse indisponível para as migrações, nova tentativa: {Motivo}")]
    private static partial void LogTentativa(ILogger logger, string motivo);
}
