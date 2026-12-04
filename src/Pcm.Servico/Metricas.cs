using System.Diagnostics.Metrics;

namespace Pcm.Servico;

/// <summary>As métricas do Validador PCM em OpenTelemetry (RNF10, research R9).</summary>
public sealed class MetricasDoPcm : IDisposable
{
    public const string Nome = "Pcm";

    private readonly Meter _medidor;
    private long _atraso;

    public MetricasDoPcm(IMeterFactory fabrica)
    {
        ArgumentNullException.ThrowIfNull(fabrica);
        _medidor = fabrica.Create(Nome);
        Eventos = _medidor.CreateCounter<long>("pcm.ingestor.eventos", description: "Eventos recebidos, por resultado (aceito ou recusado) e motivo");
        Lotes = _medidor.CreateCounter<long>("pcm.ingestor.lotes", description: "Lotes recebidos, por status HTTP");
        Gravados = _medidor.CreateCounter<long>("pcm.consumidor.gravados", description: "Eventos gravados no banco de eventos");
        Sincronizacoes = _medidor.CreateCounter<long>("pcm.participantes.sincronizacao", description: "Sincronizações do cadastro de participantes, por resultado");
        _medidor.CreateObservableGauge("pcm.consumidor.atraso", () => Interlocked.Read(ref _atraso), description: "Mensagens do log ainda não gravadas");
    }

    public Counter<long> Eventos { get; }

    public Counter<long> Lotes { get; }

    public Counter<long> Gravados { get; }

    public Counter<long> Sincronizacoes { get; }

    public long Atraso => Interlocked.Read(ref _atraso);

    public void RegistrarAtraso(long mensagens) => Interlocked.Exchange(ref _atraso, Math.Max(0, mensagens));

    public void Dispose() => _medidor.Dispose();
}
