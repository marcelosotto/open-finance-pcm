namespace Pcm.Dominio.Ocorrencias;

/// <summary>O resultado de pedir uma transição de estado (RN72).</summary>
public enum ResultadoDaTransicao
{
    Feita,
    SemMotivo,
    ForaDaMaquina,
    VersaoMudou,
}

/// <summary>As regras das ocorrências: nível, destinos, máquina de estados, agregação, reabertura e encerramento.</summary>
public static class Regras
{
    public static readonly IReadOnlySet<EstadoDaOcorrencia> Encerrados = new HashSet<EstadoDaOcorrencia>
    {
        EstadoDaOcorrencia.Resolvida, EstadoDaOcorrencia.Aceita, EstadoDaOcorrencia.FalsoPositivo,
        EstadoDaOcorrencia.ResolvidaPorDadoAtrasado, EstadoDaOcorrencia.SuperadaPorNovaVersao,
    };

    /// <summary>As transições que uma pessoa pode pedir (RN72); as do sistema não passam por aqui.</summary>
    private static readonly Dictionary<EstadoDaOcorrencia, EstadoDaOcorrencia[]> Permitidas = new()
    {
        [EstadoDaOcorrencia.Aberta] = [EstadoDaOcorrencia.EmTratamento, EstadoDaOcorrencia.Resolvida, EstadoDaOcorrencia.Aceita, EstadoDaOcorrencia.FalsoPositivo],
        [EstadoDaOcorrencia.EmTratamento] = [EstadoDaOcorrencia.Resolvida, EstadoDaOcorrencia.Aceita, EstadoDaOcorrencia.FalsoPositivo, EstadoDaOcorrencia.Aberta],
    };

    public static bool Encerrado(EstadoDaOcorrencia estado) => Encerrados.Contains(estado);

    /// <summary>baixa → informativo; média e alta → amarelo; crítica → vermelho (RN73).</summary>
    public static Nivel NivelDa(Severidade severidade) => severidade switch
    {
        Severidade.Critica => Nivel.Vermelho,
        Severidade.Alta or Severidade.Media => Nivel.Amarelo,
        _ => Nivel.Informativo,
    };

    /// <summary>Os destinos do nível; a conformidade recebe cópia do vermelho com impacto regulatório (RN73, PA09).</summary>
    public static IReadOnlyList<Destino> DestinosDo(Nivel nivel, bool impactoRegulatorio) => nivel switch
    {
        Nivel.Vermelho => impactoRegulatorio ? [Destino.Painel, Destino.Chat, Destino.Incidentes, Destino.Conformidade] : [Destino.Painel, Destino.Chat, Destino.Incidentes],
        Nivel.Amarelo => [Destino.Painel, Destino.Chat],
        _ => [Destino.Painel],
    };

    /// <summary>
    /// Junta as falhas de um dia novo à ocorrência (ou cria): guarda a contagem do dia, completa as evidências até 5 e
    /// reabre a encerrada quando o dia é posterior ao encerramento (RN70, RN72).
    /// </summary>
    public static Ocorrencia Registrar(Ocorrencia? atual, Falha falha, DateTimeOffset agora, Func<Guid> novoId)
    {
        ArgumentNullException.ThrowIfNull(falha);
        ArgumentNullException.ThrowIfNull(novoId);
        if (atual is null)
        {
            return new Ocorrencia(
                novoId(), falha.Chave, falha.VersaoDaRegra, falha.Severidade, EstadoDaOcorrencia.Aberta, falha.Descricao,
                new Dictionary<DateOnly, long> { [falha.Dia] = falha.Quantidade }, [.. falha.Evidencias.Take(Ocorrencia.MaximoDeEvidencias)],
                [], agora, agora, 1, null);
        }

        var dias = new Dictionary<DateOnly, long>(atual.Dias) { [falha.Dia] = falha.Quantidade };
        var reabrir = atual.Encerrada && (atual.EncerradaAte is not { } ate || falha.Dia > ate);
        var evidencias = reabrir
            ? falha.Evidencias.Concat(atual.Evidencias).Distinct(StringComparer.Ordinal).Take(Ocorrencia.MaximoDeEvidencias).ToList()
            : atual.Evidencias.Concat(falha.Evidencias).Distinct(StringComparer.Ordinal).Take(Ocorrencia.MaximoDeEvidencias).ToList();
        var mudou = !atual.Dias.TryGetValue(falha.Dia, out var antes) || antes != falha.Quantidade || reabrir
            || !evidencias.SequenceEqual(atual.Evidencias, StringComparer.Ordinal) || atual.Severidade != falha.Severidade;
        if (!mudou)
        {
            return atual;
        }

        return atual with
        {
            Dias = dias,
            Evidencias = evidencias,
            Severidade = falha.Severidade,
            Descricao = falha.Descricao,
            Estado = reabrir ? EstadoDaOcorrencia.Aberta : atual.Estado,
            AbertaEm = reabrir ? agora : atual.AbertaEm,
            EncerradaAte = reabrir ? null : atual.EncerradaAte,
            AtualizadaEm = agora,
            Versao = atual.Versao + 1,
        };
    }

    /// <summary>
    /// O dado atrasado consertou o número: a ocorrência aberta cujos dias deixaram todos de falhar fecha sozinha (RN72);
    /// os dias que não falham mais saem da contagem.
    /// </summary>
    public static Ocorrencia? ConferirDias(Ocorrencia atual, IReadOnlySet<DateOnly> diasQueAindaFalham, DateOnly avaliadoDesde, DateTimeOffset agora)
    {
        ArgumentNullException.ThrowIfNull(atual);
        ArgumentNullException.ThrowIfNull(diasQueAindaFalham);
        var sairam = atual.Dias.Keys.Where(d => d >= avaliadoDesde && !diasQueAindaFalham.Contains(d)).ToList();
        if (sairam.Count == 0 || atual.Encerrada)
        {
            return null;
        }

        var dias = atual.Dias.Where(d => !sairam.Contains(d.Key)).ToDictionary(d => d.Key, d => d.Value);
        if (dias.Count > 0)
        {
            return atual with { Dias = dias, AtualizadaEm = agora, Versao = atual.Versao + 1 };
        }

        return atual with
        {
            Estado = EstadoDaOcorrencia.ResolvidaPorDadoAtrasado,
            EncerradaAte = atual.UltimoDia,
            AtualizadaEm = agora,
            Versao = atual.Versao + 1,
        };
    }

    /// <summary>Uma transição pedida por uma pessoa: com motivo, dentro da máquina e na versão lida (RN72, T-04).</summary>
    public static (ResultadoDaTransicao Resultado, Ocorrencia? Nova) Transicionar(Ocorrencia atual, EstadoDaOcorrencia para, string? motivo, int versaoLida, DateTimeOffset agora)
    {
        ArgumentNullException.ThrowIfNull(atual);
        if (string.IsNullOrWhiteSpace(motivo))
        {
            return (ResultadoDaTransicao.SemMotivo, null);
        }

        if (versaoLida != atual.Versao)
        {
            return (ResultadoDaTransicao.VersaoMudou, null);
        }

        if (!Permitidas.TryGetValue(atual.Estado, out var destinos) || !destinos.Contains(para))
        {
            return (ResultadoDaTransicao.ForaDaMaquina, null);
        }

        return (ResultadoDaTransicao.Feita, atual with
        {
            Estado = para,
            EncerradaAte = Encerrado(para) ? atual.UltimoDia : null,
            AtualizadaEm = agora,
            Versao = atual.Versao + 1,
        });
    }

    /// <summary>Registra o alerta da abertura (ou reabertura), uma vez só (RN73).</summary>
    public static Ocorrencia? Alertar(Ocorrencia atual, bool impactoRegulatorio, DateTimeOffset agora)
    {
        ArgumentNullException.ThrowIfNull(atual);
        if (atual.Encerrada || atual.JaAlertou)
        {
            return null;
        }

        var alerta = new AlertaEnviado(agora, atual.Nivel, DestinosDo(atual.Nivel, impactoRegulatorio));
        return atual with { Alertas = [.. atual.Alertas, alerta], AtualizadaEm = agora, Versao = atual.Versao + 1 };
    }

    /// <summary>Os nomes da API (contrato P-06).</summary>
    public static string Nome(EstadoDaOcorrencia estado) => estado switch
    {
        EstadoDaOcorrencia.Aberta => "ABERTA",
        EstadoDaOcorrencia.EmTratamento => "EM_TRATAMENTO",
        EstadoDaOcorrencia.Resolvida => "RESOLVIDA",
        EstadoDaOcorrencia.Aceita => "ACEITA",
        EstadoDaOcorrencia.FalsoPositivo => "FALSO_POSITIVO",
        EstadoDaOcorrencia.ResolvidaPorDadoAtrasado => "RESOLVIDA_POR_DADO_ATRASADO",
        _ => "SUPERADA_POR_NOVA_VERSAO",
    };

    public static EstadoDaOcorrencia? EstadoDe(string? nome) =>
        Enum.GetValues<EstadoDaOcorrencia>().Cast<EstadoDaOcorrencia?>().FirstOrDefault(e => Nome(e!.Value) == nome);

    public static string Nome(Severidade severidade) => severidade switch
    {
        Severidade.Critica => "critica",
        Severidade.Alta => "alta",
        Severidade.Media => "media",
        _ => "baixa",
    };

    public static Severidade? SeveridadeDe(string? nome) =>
        Enum.GetValues<Severidade>().Cast<Severidade?>().FirstOrDefault(s => Nome(s!.Value) == nome);

    public static string Nome(Nivel nivel) => nivel switch
    {
        Nivel.Vermelho => "vermelho",
        Nivel.Amarelo => "amarelo",
        _ => "informativo",
    };

    public static Nivel? NivelDe(string? nome) =>
        Enum.GetValues<Nivel>().Cast<Nivel?>().FirstOrDefault(n => Nome(n!.Value) == nome);

    public static string Nome(Destino destino) => destino switch
    {
        Destino.Chat => "chat",
        Destino.Incidentes => "incidentes",
        Destino.Conformidade => "conformidade",
        _ => "painel",
    };
}
