using Pcm.Dominio.Desempenho;

namespace Pcm.Dominio.Metas;

/// <summary>Um indicador calculado, com as metas e a cor (P-04).</summary>
public sealed record IndicadorCalculado(string Indicador, double Valor, double MetaInterna, double? MetaOficial, Cor Cor);

/// <summary>Os indicadores de desempenho de uma transmissora num dia (RN60, RN61), a partir do desempenho já calculado.</summary>
public static class IndicadoresDoDia
{
    public static IReadOnlyList<IndicadorCalculado> Calcular(DiaDeDesempenho dia, IEnumerable<DiaDeDesempenho> diasDaTransmissora, Metas metas)
    {
        ArgumentNullException.ThrowIfNull(dia);
        ArgumentNullException.ThrowIfNull(diasDaTransmissora);
        ArgumentNullException.ThrowIfNull(metas);
        var valores = new List<(string Codigo, double? Valor)>
        {
            (Catalogo.DisponibilidadeDiaria, dia.Totais.Disponibilidade),
            (Catalogo.DisponibilidadeLonga, Disponibilidade.Longa(diasDaTransmissora.Select(d => (d.Dia, d.Totais.Disponibilidade)), dia.Dia)),
            (Catalogo.Sucesso, dia.Totais.Validas == 0 ? null : (double)dia.Totais.Sucessos / dia.Totais.Validas),
            (Catalogo.LimitesPorDia, dia.Totais.Limite429 + dia.Totais.Limite423 + dia.Totais.Limite529),
        };
        return [.. valores.Where(v => v.Valor is not null).Select(v =>
        {
            var interna = metas.Interna(v.Codigo);
            return new IndicadorCalculado(v.Codigo, v.Valor!.Value, interna, Catalogo.Definicao(v.Codigo).MetaOficial, Catalogo.CorDe(v.Codigo, v.Valor.Value, interna));
        })];
    }
}
