using System.Globalization;
using Confluent.Kafka;
using Confluent.Kafka.Admin;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Pcm.Servico.Ingestor;

/// <summary>Um evento aceito para gravar no log: a chave de partição (<c>serverOrgId</c>) e os bytes.</summary>
public sealed record EventoParaOLog(string Chave, byte[] Valor);

/// <summary>O log indisponível: o ingestor responde 503 com <c>Retry-After</c> (RNF04).</summary>
public sealed class LogIndisponivelException(string mensagem, Exception? causa = null) : Exception(mensagem, causa);

/// <summary>O log durável (ADR-002). Só volta depois da confirmação de todos os eventos.</summary>
public interface ILogDeEventos
{
    /// <exception cref="LogIndisponivelException">O log não confirmou a gravação.</exception>
    Task Gravar(IReadOnlyList<EventoParaOLog> eventos, CancellationToken cancelamento);
}

/// <summary>O log no Redpanda, com <c>acks=all</c> e produtor idempotente (research R4).</summary>
public sealed partial class LogKafka : ILogDeEventos, IDisposable
{
    private readonly IProducer<string, byte[]> _produtor;
    private readonly string _topico;
    private readonly ILogger<LogKafka> _log;

    public LogKafka(OpcoesDoPcm opcoes, ILogger<LogKafka> log)
    {
        ArgumentNullException.ThrowIfNull(opcoes);
        _log = log;
        _topico = opcoes.Kafka.Topico;
        _produtor = new ProducerBuilder<string, byte[]>(new ProducerConfig
        {
            BootstrapServers = opcoes.Kafka.Servidores,
            Acks = Acks.All,
            EnableIdempotence = true,
            MessageTimeoutMs = opcoes.Kafka.TempoDeEntregaMs,
            CompressionType = CompressionType.Lz4,
            LingerMs = 5,
        }).Build();
    }

    public async Task Gravar(IReadOnlyList<EventoParaOLog> eventos, CancellationToken cancelamento)
    {
        ArgumentNullException.ThrowIfNull(eventos);
        try
        {
            await Task.WhenAll(eventos.Select(e =>
                _produtor.ProduceAsync(_topico, new Message<string, byte[]> { Key = e.Chave, Value = e.Valor }, cancelamento))).ConfigureAwait(false);
        }
        catch (KafkaException erro)
        {
            LogFalhou(_log, _topico, erro.Error.Reason);
            throw new LogIndisponivelException($"O log não confirmou: {erro.Error.Reason}", erro);
        }
    }

    public void Dispose() => _produtor.Dispose();

    [LoggerMessage(Level = LogLevel.Warning, Message = "Gravação no tópico {Topico} falhou: {Motivo}")]
    private static partial void LogFalhou(ILogger logger, string topico, string motivo);
}

/// <summary>Cria o tópico do Validador PCM na subida, quando configurado (ambiente local).</summary>
public sealed partial class CriacaoDosTopicos(OpcoesDoPcm opcoes, ILogger<CriacaoDosTopicos> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!opcoes.Kafka.CriarTopicos)
        {
            return;
        }

        using var admin = new AdminClientBuilder(new AdminClientConfig { BootstrapServers = opcoes.Kafka.Servidores }).Build();
        var topico = new TopicSpecification
        {
            Name = opcoes.Kafka.Topico,
            NumPartitions = opcoes.Kafka.Particoes,
            ReplicationFactor = 1,
            Configs = new Dictionary<string, string>
            {
                ["retention.ms"] = TimeSpan.FromDays(opcoes.Kafka.RetencaoEmDias).TotalMilliseconds.ToString(CultureInfo.InvariantCulture),
            },
        };
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await admin.CreateTopicsAsync([topico]).ConfigureAwait(false);
                return;
            }
            catch (CreateTopicsException erro) when (erro.Results.All(r => r.Error.Code is ErrorCode.NoError or ErrorCode.TopicAlreadyExists))
            {
                return;
            }
            catch (KafkaException erro)
            {
                LogTentativa(log, erro.Message);
                await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken).ConfigureAwait(false);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Criação do tópico falhou, nova tentativa: {Motivo}")]
    private static partial void LogTentativa(ILogger logger, string motivo);
}
