namespace Pcm.Dominio.Desempenho;

/// <summary>A situação de um dia no tempo de resposta (RN54).</summary>
public enum SituacaoDoTempo
{
    Conforme,
    DentroDaTolerancia,
    NaoConforme,

    /// <summary>Endpoint sem classe de frequência conhecida: mostra o P95, mas não conta no mês.</summary>
    SemSla,

    /// <summary>Dia sem chamada 2XX válida: sem P95.</summary>
    SemChamada,
}

/// <summary>Os nomes da situação na API e as regras do dia, do mês e da disponibilidade (RN52, RN54, research R6).</summary>
public static class Situacao
{
    public const double MinimoDiario = 0.95;
    public const double MinimoLongo = 0.995;

    public static string Nome(SituacaoDoTempo situacao) => situacao switch
    {
        SituacaoDoTempo.Conforme => "conforme",
        SituacaoDoTempo.DentroDaTolerancia => "dentro-da-tolerancia",
        SituacaoDoTempo.NaoConforme => "nao-conforme",
        SituacaoDoTempo.SemSla => "sem-sla",
        _ => "sem-chamada",
    };

    public static SituacaoDoTempo DoDia(long? p95, int? sla)
    {
        if (p95 is not { } valor)
        {
            return SituacaoDoTempo.SemChamada;
        }

        if (sla is not { } limite)
        {
            return SituacaoDoTempo.SemSla;
        }

        return valor <= limite ? SituacaoDoTempo.Conforme
            : valor <= limite * Sla.Tolerancia ? SituacaoDoTempo.DentroDaTolerancia
            : SituacaoDoTempo.NaoConforme;
    }

    /// <summary>Disponibilidade conforme: com valor e no mínimo; sem valor, não há situação.</summary>
    public static bool? DisponibilidadeConforme(double? disponibilidade, double minimo) =>
        disponibilidade is { } valor ? valor >= minimo : null;

    /// <summary>O mínimo de dias conformes no mês: <c>arredondar(0,9 × dias)</c>, com o meio para cima (research R3).</summary>
    public static int MinimoDeDiasConformes(int dias) => ((9 * dias) + 5) / 10;

    /// <summary>O mês do endpoint pelas situações dos dias que contam (conforme, tolerância ou não conforme).</summary>
    public static (bool Conforme, bool EmRisco) DoMes(IReadOnlyCollection<SituacaoDoTempo> dias, bool mesAberto)
    {
        ArgumentNullException.ThrowIfNull(dias);
        var contam = dias.Where(d => d is SituacaoDoTempo.Conforme or SituacaoDoTempo.DentroDaTolerancia or SituacaoDoTempo.NaoConforme).ToList();
        var conformes = contam.Count(d => d == SituacaoDoTempo.Conforme);
        var tolerancia = contam.Count(d => d == SituacaoDoTempo.DentroDaTolerancia);
        var algumNaoConforme = contam.Contains(SituacaoDoTempo.NaoConforme);
        var conforme = !algumNaoConforme && conformes >= MinimoDeDiasConformes(contam.Count);
        var emRisco = mesAberto && !algumNaoConforme && tolerancia * 10 > contam.Count;
        return (conforme, emRisco);
    }
}

/// <summary>As validações que o desempenho aponta; a ocorrência de cada uma é da spec 003.</summary>
public static class Validacoes
{
    public const string DiaNaoConforme = "VAL-65";
    public const string MesEmRisco = "VAL-66";
    public const string DisponibilidadeDiaria = "VAL-67";
    public const string DisponibilidadeLonga = "VAL-68";
    public const string LimitesAcimaDaMeta = "VAL-69";
}
