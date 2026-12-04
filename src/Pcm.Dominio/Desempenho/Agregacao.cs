namespace Pcm.Dominio.Desempenho;

/// <summary>Quantas chamadas de um minuto tiveram o mesmo status, <c>outcome</c> e validade de tempo (data-model.md).</summary>
public sealed record ContagemDoMinuto(DateTimeOffset Minuto, int? StatusCode, string Outcome, bool TempoValido, long Quantidade)
{
    public ClasseDaChamada Classe => Classificacao.Classificar(StatusCode, Outcome, TempoValido);
}

/// <summary>Os números de um dia (ou de uma hora) de um endpoint ou de uma transmissora.</summary>
public sealed record Totais(
    long Chamadas, long Sucessos, long Erros, long Recusas, long Excluidas,
    long Limite429, long Limite423, long Limite529, long Status202, int MinutosComValor, double? Disponibilidade)
{
    public static readonly Totais Vazio = new(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, null);

    public long Validas => Sucessos + Erros;

    /// <summary>Junta as contagens de um período: disponibilidade é a média dos minutos com valor (RN51, RN52).</summary>
    public static Totais De(IEnumerable<ContagemDoMinuto> contagens)
    {
        ArgumentNullException.ThrowIfNull(contagens);
        var lista = contagens.ToList();
        long Contar(Func<ContagemDoMinuto, bool> filtro) => lista.Where(filtro).Sum(c => c.Quantidade);
        var minutos = lista.GroupBy(c => c.Minuto)
            .Select(g => Desempenho.Disponibilidade.DoMinuto(
                g.Where(c => c.Classe == ClasseDaChamada.Sucesso).Sum(c => c.Quantidade),
                g.Where(c => c.Classe == ClasseDaChamada.Erro).Sum(c => c.Quantidade)))
            .OfType<double>()
            .ToList();
        return new Totais(
            Contar(_ => true),
            Contar(c => c.Classe == ClasseDaChamada.Sucesso),
            Contar(c => c.Classe == ClasseDaChamada.Erro),
            Contar(c => c.Classe == ClasseDaChamada.Recusa),
            Contar(c => c.Classe == ClasseDaChamada.Excluida),
            Contar(c => c.StatusCode == 429),
            Contar(c => c.StatusCode == 423),
            Contar(c => c.StatusCode == 529),
            Contar(c => c.StatusCode == 202),
            minutos.Count,
            Desempenho.Disponibilidade.Media(minutos.Select(m => (double?)m)));
    }
}

/// <summary>A disponibilidade pontual, diária e longa (RN51, RN52).</summary>
public static class Disponibilidade
{
    /// <summary><c>sucesso ÷ (sucesso + erro)</c>; sem chamada válida, sem valor.</summary>
    public static double? DoMinuto(long sucessos, long erros) => sucessos + erros == 0 ? null : (double)sucessos / (sucessos + erros);

    /// <summary>A média dos valores que existem; nenhum, sem valor.</summary>
    public static double? Media(IEnumerable<double?> valores)
    {
        ArgumentNullException.ThrowIfNull(valores);
        var existentes = valores.OfType<double>().ToList();
        return existentes.Count == 0 ? null : existentes.Average();
    }

    /// <summary>A longa: a média das diárias com valor nos 90 dias corridos até <paramref name="ate"/>, inclusive.</summary>
    public static double? Longa(IEnumerable<(DateOnly Dia, double? Valor)> diarias, DateOnly ate)
    {
        ArgumentNullException.ThrowIfNull(diarias);
        var inicio = ate.AddDays(-89);
        return Media(diarias.Where(d => d.Dia >= inicio && d.Dia <= ate).Select(d => d.Valor));
    }
}

/// <summary>Um dia de um endpoint (ou da transmissora), com o P95 e a classe de frequência.</summary>
public sealed record DiaDeDesempenho(DateOnly Dia, Totais Totais, long? P95, long ChamadasDoP95, string FrequencyClass)
{
    public int? Sla => Desempenho.Sla.DaClasse(FrequencyClass);

    public SituacaoDoTempo SituacaoDoTempo => Situacao.DoDia(P95, Sla);

    public bool? DisponibilidadeConforme => Situacao.DisponibilidadeConforme(Totais.Disponibilidade, Situacao.MinimoDiario);

    /// <summary>VAL-65 (dia não conforme no tempo) e VAL-67 (disponibilidade abaixo de 95%).</summary>
    public IReadOnlyList<string> Validacoes =>
    [
        .. SituacaoDoTempo == SituacaoDoTempo.NaoConforme ? [Desempenho.Validacoes.DiaNaoConforme] : Array.Empty<string>(),
        .. DisponibilidadeConforme == false ? [Desempenho.Validacoes.DisponibilidadeDiaria] : Array.Empty<string>(),
    ];
}

/// <summary>Os limites de um período, como a API mostra (RN55).</summary>
public sealed record Limites(long L429, long L423, long L529, long S202)
{
    public static Limites De(Totais t)
    {
        ArgumentNullException.ThrowIfNull(t);
        return new(t.Limite429, t.Limite423, t.Limite529, t.Status202);
    }

    public static Limites Total(IEnumerable<Totais> totais)
    {
        ArgumentNullException.ThrowIfNull(totais);
        var lista = totais.ToList();
        return new(lista.Sum(t => t.Limite429), lista.Sum(t => t.Limite423), lista.Sum(t => t.Limite529), lista.Sum(t => t.Status202));
    }
}

/// <summary>Um endpoint no mês (UI11): situação do mês, risco, pior dia e a faixa de dias (RN54).</summary>
public sealed record EndpointDoMes(
    string Endpoint, string HttpMethod, string Versao, IReadOnlyList<DiaDeDesempenho> Dias, bool MesAberto)
{
    public string FrequencyClass => Dias.Select(d => d.FrequencyClass).LastOrDefault(c => c.Length > 0) ?? string.Empty;

    public int? Sla => Desempenho.Sla.DaClasse(FrequencyClass);

    public long Chamadas => Dias.Sum(d => d.Totais.Chamadas);

    public double? Disponibilidade => Desempenho.Disponibilidade.Media(Dias.Select(d => d.Totais.Disponibilidade));

    public long? P95DoPiorDia => Dias.Max(d => d.P95);

    private (bool Conforme, bool EmRisco) Mes => Situacao.DoMes([.. Dias.Select(d => d.SituacaoDoTempo)], MesAberto);

    public bool Conforme => Mes.Conforme;

    public bool EmRisco => Mes.EmRisco;

    /// <summary>VAL-66 quando em risco; as do dia ficam no dia.</summary>
    public IReadOnlyList<string> Validacoes => EmRisco ? [Desempenho.Validacoes.MesEmRisco] : [];

    public Limites Limites => Limites.Total(Dias.Select(d => d.Totais));

    /// <summary>Peso para "o pior primeiro": não conforme, depois em risco, depois o P95 mais alto contra o SLA.</summary>
    public (int, double) Gravidade => (EmRisco ? 1 : !Conforme ? 2 : 0, P95DoPiorDia is { } p && Sla is { } s ? (double)p / s : 0);
}

/// <summary>Uma transmissora no mês (UI10).</summary>
public sealed record TransmissoraDoMes(
    Guid OrganisationId, IReadOnlyList<EndpointDoMes> Endpoints, IReadOnlyList<DiaDeDesempenho> DiasDaTransmissora,
    IReadOnlyList<DiaDeDesempenho> DiasDosUltimos90, DateOnly Referencia)
{
    public long Chamadas => DiasDaTransmissora.Sum(d => d.Totais.Chamadas);

    /// <summary>Conformes e sem risco (research R6).</summary>
    public int Conformes => Endpoints.Count(e => e.Conforme && !e.EmRisco);

    /// <summary>Em risco: o mês aberto com dias na tolerância acima de 10% (VAL-66).</summary>
    public int DentroDaTolerancia => Endpoints.Count(e => e.EmRisco);

    public int NaoConformes => Endpoints.Count(e => !e.Conforme && !e.EmRisco);

    public double? DisponibilidadeDoMes => Disponibilidade.Media(DiasDaTransmissora.Select(d => d.Totais.Disponibilidade));

    public double? DisponibilidadeLonga => Disponibilidade.Longa(DiasDosUltimos90.Select(d => (d.Dia, d.Totais.Disponibilidade)), Referencia);

    public bool? DisponibilidadeLongaConforme => Situacao.DisponibilidadeConforme(DisponibilidadeLonga, Situacao.MinimoLongo);

    /// <summary>O endpoint com o pior P95 contra o SLA, ou nulo se nenhum tem SLA e P95.</summary>
    public EndpointDoMes? PiorP95 => Endpoints.Where(e => e.P95DoPiorDia is not null && e.Sla is not null)
        .OrderByDescending(e => (double)e.P95DoPiorDia!.Value / e.Sla!.Value).FirstOrDefault();

    public Limites Limites => Limites.Total(DiasDaTransmissora.Select(d => d.Totais));
}
