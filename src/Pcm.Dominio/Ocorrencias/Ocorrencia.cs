namespace Pcm.Dominio.Ocorrencias;

/// <summary>Severidade da ocorrência (RN71).</summary>
public enum Severidade
{
    Baixa,
    Media,
    Alta,
    Critica,
}

/// <summary>Nível do alerta (RN73).</summary>
public enum Nivel
{
    Informativo,
    Amarelo,
    Vermelho,
}

/// <summary>Estados da ocorrência (RN72).</summary>
public enum EstadoDaOcorrencia
{
    Aberta,
    EmTratamento,
    Resolvida,
    Aceita,
    FalsoPositivo,
    ResolvidaPorDadoAtrasado,
    SuperadaPorNovaVersao,
}

/// <summary>Os destinos de um alerta (RN73).</summary>
public enum Destino
{
    Painel,
    Chat,
    Incidentes,
    Conformidade,
}

/// <summary>Uma falha apontada por uma validação num dia, antes de virar ocorrência (RN70).</summary>
public sealed record Falha(
    string Validacao, int VersaoDaRegra, Guid Organizacao, string Endpoint, string HttpMethod, string ApiVersion,
    DateOnly Dia, long Quantidade, IReadOnlyList<string> Evidencias, Severidade Severidade, string Descricao)
{
    public ChaveDaOcorrencia Chave => new(Validacao, Organizacao, Endpoint, HttpMethod, ApiVersion);
}

/// <summary>A chave que agrupa as falhas (clarificação da spec 003): o dia fica dentro da ocorrência.</summary>
public sealed record ChaveDaOcorrencia(string Validacao, Guid Organizacao, string Endpoint, string HttpMethod, string ApiVersion)
{
    /// <summary>Um identificador estável da chave, para achar a ocorrência sem varrer.</summary>
    public string Texto => string.Join('|', Validacao, Organizacao.ToString("D"), Endpoint, HttpMethod, ApiVersion);
}

/// <summary>Um alerta enviado: quando e por quais destinos (RN73).</summary>
public sealed record AlertaEnviado(DateTimeOffset Quando, Nivel Nivel, IReadOnlyList<Destino> Destinos);

/// <summary>Uma mudança de estado ou de conteúdo, para o histórico (RN72, RN80).</summary>
public sealed record Mudanca(DateTimeOffset Quando, string Usuario, string Perfil, string Motivo, EstadoDaOcorrencia? Antes, EstadoDaOcorrencia Depois, string? CorrelationId);

/// <summary>
/// A ocorrência (RN70 a RN73): a chave, a severidade, o estado, os dias com falha e a contagem de cada um, até 5
/// evidências, os alertas enviados e a versão que muda a cada alteração (o <c>ETag</c>).
/// </summary>
public sealed record Ocorrencia(
    Guid Id,
    ChaveDaOcorrencia Chave,
    int VersaoDaRegra,
    Severidade Severidade,
    EstadoDaOcorrencia Estado,
    string Descricao,
    IReadOnlyDictionary<DateOnly, long> Dias,
    IReadOnlyList<string> Evidencias,
    IReadOnlyList<AlertaEnviado> Alertas,
    DateTimeOffset AbertaEm,
    DateTimeOffset AtualizadaEm,
    int Versao,
    /// <summary>Até que dia a falha já tinha sido vista quando a ocorrência foi encerrada; só dia depois disso reabre.</summary>
    DateOnly? EncerradaAte)
{
    public const int MaximoDeEvidencias = 5;

    public Nivel Nivel => Regras.NivelDa(Severidade);

    public long Contagem => Dias.Values.Sum();

    public DateOnly UltimoDia => Dias.Keys.Max();

    public DateOnly PrimeiroDia => Dias.Keys.Min();

    public bool Encerrada => Regras.Encerrado(Estado);

    /// <summary>Já alertou desde a última abertura (RN73: não repete enquanto aberta).</summary>
    public bool JaAlertou => Alertas.Any(a => a.Quando >= AbertaEm);

    public string ETag => $"\"v{Versao}\"";
}
