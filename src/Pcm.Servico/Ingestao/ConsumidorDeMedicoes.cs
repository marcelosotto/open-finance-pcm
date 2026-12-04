using Confluent.Kafka;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Pcm.Servico.Armazenamento;

namespace Pcm.Servico.Ingestao;

/// <summary>
/// O consumidor em lote (ADR-002, research R5): lê o tópico no grupo <c>pcm-gravacao</c>, grava o lote em
/// <c>eventos_medicao</c> e só então confirma o offset. Se a gravação falha, volta ao início do lote e tenta de novo.
/// </summary>
public sealed partial class ConsumidorDeMedicoes(
    OpcoesDoPcm opcoes, GravacaoDasMedicoes gravacao, AplicacaoDasMigracoes migracoes, ILogger<ConsumidorDeMedicoes> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await migracoes.Pronto.WaitAsync(stoppingToken).ConfigureAwait(false);
        await Task.Yield();
        using var consumidor = new ConsumerBuilder<string, byte[]>(new ConsumerConfig
        {
            BootstrapServers = opcoes.Kafka.Servidores,
            GroupId = opcoes.Kafka.Grupo,
            EnableAutoCommit = false,
            AutoOffsetReset = AutoOffsetReset.Earliest,
        }).Build();
        consumidor.Subscribe(opcoes.Kafka.Topico);
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                var lote = Ler(consumidor, stoppingToken);
                if (lote.Count == 0)
                {
                    continue;
                }

                try
                {
                    var (gravados, malformados) = await gravacao.Gravar(lote.Select(m => m.Message.Value).ToList(), stoppingToken).ConfigureAwait(false);
                    consumidor.Commit(lote.GroupBy(m => m.TopicPartition).Select(g => new TopicPartitionOffset(g.Key, g.Max(m => m.Offset.Value) + 1)));
                    LogLote(log, gravados, malformados);
                }
                catch (Exception erro) when (erro is HttpRequestException or ClickHouseException or KafkaException or TaskCanceledException && !stoppingToken.IsCancellationRequested)
                {
                    LogFalha(log, erro.Message);
                    foreach (var inicio in lote.GroupBy(m => m.TopicPartition).Select(g => g.MinBy(m => m.Offset.Value)!))
                    {
                        consumidor.Seek(new TopicPartitionOffset(inicio.TopicPartition, inicio.Offset));
                    }

                    await Task.Delay(opcoes.Consumidor.EsperaDepoisDeFalha, stoppingToken).ConfigureAwait(false);
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
        finally
        {
            consumidor.Close();
        }
    }

    private List<ConsumeResult<string, byte[]>> Ler(IConsumer<string, byte[]> consumidor, CancellationToken cancelamento)
    {
        var lote = new List<ConsumeResult<string, byte[]>>();
        var limite = DateTime.UtcNow + opcoes.Consumidor.EsperaMaxima;
        while (lote.Count < opcoes.Consumidor.TamanhoDoLote && DateTime.UtcNow < limite && !cancelamento.IsCancellationRequested)
        {
            var restante = limite - DateTime.UtcNow;
            var resultado = consumidor.Consume(restante > TimeSpan.Zero ? restante : TimeSpan.Zero);
            if (resultado is null)
            {
                break;
            }

            if (!resultado.IsPartitionEOF)
            {
                lote.Add(resultado);
            }
        }

        return lote;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Lote gravado: {Gravados} medições, {Malformados} malformadas puladas")]
    private static partial void LogLote(ILogger logger, int gravados, int malformados);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Gravação do lote falhou, o lote volta ao início: {Motivo}")]
    private static partial void LogFalha(ILogger logger, string motivo);
}
