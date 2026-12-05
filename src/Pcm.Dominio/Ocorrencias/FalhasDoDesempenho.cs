using System.Globalization;
using Pcm.Dominio.Desempenho;

namespace Pcm.Dominio.Ocorrencias;

/// <summary>Um dia de desempenho de um endpoint, com o grupo, para apontar as falhas.</summary>
public sealed record DiaDoEndpoint(Guid Transmissora, string Endpoint, string HttpMethod, string ApiVersion, DiaDeDesempenho Dia);

/// <summary>
/// As falhas de desempenho que viram ocorrência (VAL-65 a VAL-68, clarificação da spec 003): o dia não conforme no
/// tempo e na disponibilidade, o mês em risco e os 90 dias abaixo do mínimo. As evidências entram depois.
/// </summary>
public static class FalhasDoDesempenho
{
    public const int VersaoDaRegra = 1;

    /// <summary>VAL-65 e VAL-67 de cada dia; a quantidade é a base do número (as chamadas do P95 ou as válidas).</summary>
    public static IEnumerable<Falha> DosDias(IEnumerable<DiaDoEndpoint> dias)
    {
        ArgumentNullException.ThrowIfNull(dias);
        foreach (var d in dias)
        {
            if (d.Dia.SituacaoDoTempo == SituacaoDoTempo.NaoConforme)
            {
                yield return new Falha(
                    Validacoes.DiaNaoConforme, VersaoDaRegra, d.Transmissora, d.Endpoint, d.HttpMethod, d.ApiVersion, d.Dia.Dia,
                    d.Dia.ChamadasDoP95, [], Severidade.Critica,
                    string.Create(CultureInfo.InvariantCulture, $"P95 de {d.Dia.P95} ms acima do SLA de {d.Dia.Sla} ms com a tolerância de 20%"));
            }

            if (d.Dia.DisponibilidadeConforme == false)
            {
                yield return new Falha(
                    Validacoes.DisponibilidadeDiaria, VersaoDaRegra, d.Transmissora, d.Endpoint, d.HttpMethod, d.ApiVersion, d.Dia.Dia,
                    d.Dia.Totais.Validas, [], Severidade.Critica,
                    $"Disponibilidade do dia de {Percentual(d.Dia.Totais.Disponibilidade)} abaixo de 95%");
            }
        }
    }

    /// <summary>VAL-66: o endpoint em risco no mês aberto, no último dia com chamadas.</summary>
    public static Falha? DoMes(Guid transmissora, EndpointDoMes endpoint)
    {
        ArgumentNullException.ThrowIfNull(endpoint);
        if (!endpoint.EmRisco)
        {
            return null;
        }

        var tolerancia = endpoint.Dias.Count(d => d.SituacaoDoTempo == SituacaoDoTempo.DentroDaTolerancia);
        return new Falha(
            Validacoes.MesEmRisco, VersaoDaRegra, transmissora, endpoint.Endpoint, endpoint.HttpMethod, endpoint.Versao,
            endpoint.Dias.Max(d => d.Dia), tolerancia, [], Severidade.Alta,
            string.Create(CultureInfo.InvariantCulture, $"{tolerancia} dias dentro da tolerância: já passam de 10% dos dias com chamadas no mês"));
    }

    /// <summary>VAL-68: a disponibilidade dos 90 dias da transmissora abaixo de 99,5%.</summary>
    public static Falha? DaTransmissora(TransmissoraDoMes transmissora)
    {
        ArgumentNullException.ThrowIfNull(transmissora);
        if (transmissora.DisponibilidadeLongaConforme != false)
        {
            return null;
        }

        return new Falha(
            Validacoes.DisponibilidadeLonga, VersaoDaRegra, transmissora.OrganisationId, string.Empty, string.Empty, string.Empty,
            transmissora.Referencia, transmissora.DiasDosUltimos90.Count, [], Severidade.Critica,
            $"Disponibilidade de 90 dias de {Percentual(transmissora.DisponibilidadeLonga)} abaixo de 99,5%");
    }

    /// <summary>VAL-69: os limites (429, 423 e 529) de uma transmissora no dia acima da meta interna (spec 011).</summary>
    public static Falha? DosLimites(Guid transmissora, DiaDeDesempenho dia, double metaInterna)
    {
        ArgumentNullException.ThrowIfNull(dia);
        var limites = dia.Totais.Limite429 + dia.Totais.Limite423 + dia.Totais.Limite529;
        if (limites <= metaInterna)
        {
            return null;
        }

        return new Falha(
            Validacoes.LimitesAcimaDaMeta, VersaoDaRegra, transmissora, string.Empty, string.Empty, string.Empty, dia.Dia, limites, [], Severidade.Alta,
            string.Create(CultureInfo.InvariantCulture, $"{limites} limites no dia (429: {dia.Totais.Limite429}, 423: {dia.Totais.Limite423}, 529: {dia.Totais.Limite529}), acima da meta interna de {metaInterna}"));
    }

    /// <summary>"94,20%"; sem valor, "—".</summary>
    internal static string Percentual(double? fracao) =>
        fracao is { } f ? (f * 100).ToString("F2", CultureInfo.InvariantCulture).Replace('.', ',') + "%" : "—";
}
