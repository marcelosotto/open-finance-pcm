namespace Pcm.Dominio.Participantes;

/// <summary>Os papéis de um participante no cadastro (RN81).</summary>
public static class PapeisDoParticipante
{
    public const string Transmissora = "transmissora";
    public const string Receptora = "receptora";
}

/// <summary>De onde veio o registro do cadastro (research R6 da spec 001).</summary>
public static class OrigensDoParticipante
{
    public const string Coletor = "coletor";
    public const string Configuracao = "configuracao";
}

/// <summary>Um participante do cadastro, identificado pelo <c>organisationId</c> (RN81).</summary>
public sealed record Participante(Guid OrganisationId, string Nome, IReadOnlyList<string> Papeis, string Origem, DateTimeOffset AtualizadoEm)
{
    /// <summary>Uma transmissora da lista do Coletor; a que sumiu da lista continua no cadastro.</summary>
    public static Participante DoColetor(Guid organisationId, string nome, DateTimeOffset agora) =>
        new(organisationId, nome, [PapeisDoParticipante.Transmissora], OrigensDoParticipante.Coletor, agora);

    /// <summary>A própria instituição, da configuração, como receptora.</summary>
    public static Participante DaConfiguracao(Guid organisationId, string nome, DateTimeOffset agora) =>
        new(organisationId, nome, [PapeisDoParticipante.Receptora], OrigensDoParticipante.Configuracao, agora);
}
