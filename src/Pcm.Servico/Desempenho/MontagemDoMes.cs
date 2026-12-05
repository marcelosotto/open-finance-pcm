using Pcm.Dominio.Desempenho;

namespace Pcm.Servico.Desempenho;

/// <summary>Monta as transmissoras do mês a partir das linhas de <c>desempenho_dia</c> (a API P-11 e a avaliação das ocorrências).</summary>
public static class MontagemDoMes
{
    /// <summary>O primeiro dia a ler: o início do mês ou os 90 dias antes da referência, o que vier antes.</summary>
    public static DateOnly InicioDaLeitura(DateOnly inicio, DateOnly fim, DateOnly hoje)
    {
        var referencia = fim < hoje ? fim : hoje;
        return referencia.AddDays(-89) < inicio ? referencia.AddDays(-89) : inicio;
    }

    public static IReadOnlyList<TransmissoraDoMes> Transmissoras(IReadOnlyList<LinhaDoDesempenho> linhas, DateOnly inicio, DateOnly fim, DateOnly hoje)
    {
        ArgumentNullException.ThrowIfNull(linhas);
        var referencia = fim < hoje ? fim : hoje;
        var aberto = hoje >= inicio && hoje <= fim;
        bool NoMes(LinhaDoDesempenho l) => l.Dia.Dia >= inicio && l.Dia.Dia <= fim;
        return [.. linhas.Where(l => NoMes(l) && l.Nivel == "transmissora" && l.Dia.Totais.Chamadas > 0)
            .Select(l => l.Grupo.Transmissora)
            .Distinct()
            .Select(id => new TransmissoraDoMes(
                id,
                [.. linhas.Where(l => l.Nivel == "endpoint" && l.Grupo.Transmissora == id && NoMes(l))
                    .GroupBy(l => l.Grupo)
                    .Select(g => new EndpointDoMes(g.Key.Endpoint, g.Key.HttpMethod, g.Key.Versao, [.. g.Select(l => l.Dia).OrderBy(d => d.Dia)], aberto))],
                [.. linhas.Where(l => l.Nivel == "transmissora" && l.Grupo.Transmissora == id && NoMes(l)).Select(l => l.Dia)],
                [.. linhas.Where(l => l.Nivel == "transmissora" && l.Grupo.Transmissora == id).Select(l => l.Dia)],
                referencia))];
    }
}
