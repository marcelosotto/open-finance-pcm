namespace Pcm.Servico;

/// <summary>A seção <c>Pcm</c> da configuração (spec 001).</summary>
public sealed class OpcoesDoPcm
{
    public const string Secao = "Pcm";

    /// <summary>Papéis do processo, separados por vírgula: <c>ingestor</c>, <c>worker</c> e <c>api</c>.</summary>
    public string Papeis { get; set; } = "ingestor,worker,api";

    /// <summary>Token de serviço do BFF e do produtor padrão. No local, o token fixo de teste (PA31).</summary>
    public string TokenDeServico { get; set; } = "";

    /// <summary>O <c>environment</c> aceito na porta (RN09).</summary>
    public string Ambiente { get; set; } = "local";

    public OpcoesDoKafka Kafka { get; set; } = new();

    public OpcoesDoClickHouse ClickHouse { get; set; } = new();

    public OpcoesDoMongo Mongo { get; set; } = new();

    public OpcoesDoIngestor Ingestor { get; set; } = new();

    public OpcoesDoConsumidor Consumidor { get; set; } = new();

    public OpcoesDoColetor Coletor { get; set; } = new();

    public OpcoesDosParticipantes Participantes { get; set; } = new();

    public Ocorrencias.OpcoesDosAlertas Alertas { get; set; } = new();

    public bool Tem(string papel) =>
        Papeis.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Contains(papel, StringComparer.OrdinalIgnoreCase);
}

/// <summary>O log durável (ADR-002, research R4).</summary>
public sealed class OpcoesDoKafka
{
    public string Servidores { get; set; } = "";

    public string Topico { get; set; } = "pcm.chamada.capturada";

    public string Grupo { get; set; } = "pcm-gravacao";

    /// <summary>Cria o tópico na subida, se não existir. No ambiente local; em produção, a infraestrutura cria.</summary>
    public bool CriarTopicos { get; set; } = true;

    public int Particoes { get; set; } = 3;

    /// <summary>Log de ingestão por 30 dias (RNF08, pendente do jurídico).</summary>
    public int RetencaoEmDias { get; set; } = 30;

    /// <summary>Quanto o ingestor espera a confirmação do log antes de responder 503.</summary>
    public int TempoDeEntregaMs { get; set; } = 10_000;
}

/// <summary>O banco de eventos (modelo de dados).</summary>
public sealed class OpcoesDoClickHouse
{
    public Uri? Url { get; set; }

    public string Usuario { get; set; } = "default";

    public string Senha { get; set; } = "";

    public string Banco { get; set; } = "pcm";

    /// <summary>Eventos por 90 dias (RNF08, pendente do jurídico).</summary>
    public int RetencaoEmDias { get; set; } = 90;
}

/// <summary>O banco de cadastro. Sem conexão, o cadastro fica na memória da instância.</summary>
public sealed class OpcoesDoMongo
{
    public string Conexao { get; set; } = "";

    public string Banco { get; set; } = "pcm";
}

/// <summary>Os produtores do ingestor e a cota de cada um (ADR-002). O valor final depende do volume real (PA28).</summary>
public sealed class OpcoesDoIngestor
{
    public const string ProdutorPadrao = "coletor";

    public double EventosPorSegundo { get; set; } = 20_000;

    public double Rajada { get; set; } = 40_000;

    /// <summary>Nome → token. Vazio: o <c>TokenDeServico</c> vale como o produtor <c>coletor</c>.</summary>
    public Dictionary<string, string> Produtores { get; set; } = new(StringComparer.Ordinal);

    /// <summary>Produtor → fluxos permitidos. Sem entrada, o produtor escreve em <c>chamada.capturada</c>.</summary>
    public Dictionary<string, string[]> Fluxos { get; set; } = new(StringComparer.Ordinal);

    public IReadOnlyDictionary<string, string> ProdutoresOuPadrao(string tokenDeServico) =>
        Produtores.Count > 0 ? Produtores : new Dictionary<string, string>(StringComparer.Ordinal) { [ProdutorPadrao] = tokenDeServico };

    public bool PodeEscrever(string produtor, string fluxo) =>
        Fluxos.TryGetValue(produtor, out var permitidos) ? permitidos.Contains(fluxo, StringComparer.Ordinal) : fluxo == Dominio.Ingestao.TiposDeEvento.ChamadaCapturada;
}

/// <summary>O consumidor em lote (research R5).</summary>
public sealed class OpcoesDoConsumidor
{
    public int TamanhoDoLote { get; set; } = 5_000;

    public TimeSpan EsperaMaxima { get; set; } = TimeSpan.FromSeconds(1);

    public TimeSpan EsperaDepoisDeFalha { get; set; } = TimeSpan.FromSeconds(5);
}

/// <summary>A API de operação do Coletor, fonte das transmissoras no ambiente local (PA32, research R6).</summary>
public sealed class OpcoesDoColetor
{
    public Uri? Url { get; set; }

    public string Token { get; set; } = "";

    public TimeSpan Intervalo { get; set; } = TimeSpan.FromMinutes(5);
}

/// <summary>A própria instituição no cadastro, como receptora (research R6).</summary>
public sealed class OpcoesDosParticipantes
{
    public OpcoesDaInstituicaoPropria InstituicaoPropria { get; set; } = new();
}

public sealed class OpcoesDaInstituicaoPropria
{
    public Guid? OrganisationId { get; set; }

    public string Nome { get; set; } = "Instituição A";
}
