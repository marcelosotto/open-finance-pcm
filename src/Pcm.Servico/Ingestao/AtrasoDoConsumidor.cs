using Confluent.Kafka;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Pcm.Servico.Ingestao;

/// <summary>Quantas mensagens do log o consumidor ainda não gravou (RNF10). Nulo quando o log não responde.</summary>
public interface IAtrasoDoConsumidor
{
    long? Medir();
}

/// <summary>O atraso pelo Kafka: o fim de cada partição menos o offset confirmado pelo grupo do consumidor.</summary>
public sealed class AtrasoNoKafka(OpcoesDoPcm opcoes) : IAtrasoDoConsumidor, IDisposable
{
    private readonly IConsumer<Ignore, Ignore> _leitor = new ConsumerBuilder<Ignore, Ignore>(new ConsumerConfig
    {
        BootstrapServers = opcoes.Kafka.Servidores,
        GroupId = opcoes.Kafka.Grupo,
        EnableAutoCommit = false,
    }).Build();

    private readonly IAdminClient _admin = new AdminClientBuilder(new AdminClientConfig { BootstrapServers = opcoes.Kafka.Servidores }).Build();

    public long? Medir()
    {
        try
        {
            var topico = _admin.GetMetadata(opcoes.Kafka.Topico, TimeSpan.FromSeconds(2)).Topics.SingleOrDefault();
            if (topico is null || topico.Error.IsError)
            {
                return null;
            }

            var particoes = topico.Partitions.Select(p => new TopicPartition(opcoes.Kafka.Topico, p.PartitionId)).ToList();
            var confirmados = _leitor.Committed(particoes, TimeSpan.FromSeconds(2));
            return confirmados.Sum(c =>
            {
                var fim = _leitor.QueryWatermarkOffsets(c.TopicPartition, TimeSpan.FromSeconds(2));
                var inicio = c.Offset == Offset.Unset ? fim.Low.Value : c.Offset.Value;
                return Math.Max(0, fim.High.Value - inicio);
            });
        }
        catch (KafkaException)
        {
            return null;
        }
    }

    public void Dispose()
    {
        _leitor.Dispose();
        _admin.Dispose();
    }
}

/// <summary>Atualiza a métrica <c>pcm.consumidor.atraso</c> a cada 15 segundos, no papel <c>api</c>.</summary>
public sealed partial class MedicaoDoAtraso(IAtrasoDoConsumidor atraso, MetricasDoPcm metricas, TimeProvider tempo, ILogger<MedicaoDoAtraso> log) : BackgroundService
{
    public static readonly TimeSpan Intervalo = TimeSpan.FromSeconds(15);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();
        while (!stoppingToken.IsCancellationRequested)
        {
            await Task.Run(Medir, stoppingToken).ConfigureAwait(false);
            await Task.Delay(Intervalo, tempo, stoppingToken).ConfigureAwait(false);
        }
    }

    /// <summary>Uma medição: verdadeiro quando o log respondeu e a métrica foi atualizada.</summary>
    public bool Medir()
    {
        if (atraso.Medir() is { } mensagens)
        {
            metricas.RegistrarAtraso(mensagens);
            return true;
        }

        LogSemLog(log);
        return false;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "O log não respondeu à medição do atraso do consumidor")]
    private static partial void LogSemLog(ILogger logger);
}
