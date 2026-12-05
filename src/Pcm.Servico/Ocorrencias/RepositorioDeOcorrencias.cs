using System.Collections.Concurrent;
using System.Globalization;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;
using MongoDB.Driver;
using Pcm.Dominio.Ocorrencias;

namespace Pcm.Servico.Ocorrencias;

/// <summary>Os filtros da lista (P-06).</summary>
public sealed record FiltroDeOcorrencias(
    Severidade? Severidade = null, Nivel? Nivel = null, EstadoDaOcorrencia? Estado = null, string? Validacao = null,
    Guid? Organizacao = null, string? Endpoint = null, DateOnly? Dia = null)
{
    public bool Aceita(Ocorrencia o)
    {
        ArgumentNullException.ThrowIfNull(o);
        return (Severidade is null || o.Severidade == Severidade)
            && (Nivel is null || o.Nivel == Nivel)
            && (Estado is null || o.Estado == Estado)
            && (Validacao is null || o.Chave.Validacao == Validacao)
            && (Organizacao is null || o.Chave.Organizacao == Organizacao)
            && (Endpoint is null || o.Chave.Endpoint == Endpoint)
            && (Dia is null || o.Dias.ContainsKey(Dia.Value));
    }
}

/// <summary>A gravação perdeu a corrida: a versão lida não é mais a gravada (T-04).</summary>
public sealed class VersaoMudouException() : Exception("A ocorrência mudou desde a leitura.");

/// <summary>As ocorrências e o histórico delas (RN70, RN72, RN80).</summary>
public interface IRepositorioDeOcorrencias
{
    Task<Ocorrencia?> Obter(Guid id, CancellationToken cancelamento);

    Task<Ocorrencia?> PorChave(ChaveDaOcorrencia chave, CancellationToken cancelamento);

    /// <summary>As abertas (não encerradas) das validações dadas, para a avaliação.</summary>
    Task<IReadOnlyList<Ocorrencia>> Abertas(IReadOnlyCollection<string> validacoes, CancellationToken cancelamento);

    /// <summary>Uma página, das atualizadas mais recentemente; o cursor é o deslocamento.</summary>
    Task<IReadOnlyList<Ocorrencia>> Listar(FiltroDeOcorrencias filtro, int deslocamento, int limite, CancellationToken cancelamento);

    /// <summary>Grava a ocorrência se a gravada ainda está na versão <paramref name="versaoAnterior"/> (0 para nova), com a mudança no histórico.</summary>
    /// <exception cref="VersaoMudouException">Outra gravação passou na frente.</exception>
    Task Salvar(Ocorrencia ocorrencia, int versaoAnterior, Mudanca? mudanca, CancellationToken cancelamento);

    Task<IReadOnlyList<Mudanca>> Historico(Guid id, CancellationToken cancelamento);

    /// <summary>As ocorrências que têm a chamada entre as evidências (a investigação da chamada, UC12).</summary>
    Task<IReadOnlyList<Ocorrencia>> ComEvidencia(string fapiInteractionId, CancellationToken cancelamento);
}

/// <summary>Na memória da instância, quando não há MongoDB (e nos testes).</summary>
public sealed class OcorrenciasEmMemoria : IRepositorioDeOcorrencias
{
    private readonly ConcurrentDictionary<Guid, Ocorrencia> _itens = new();
    private readonly ConcurrentDictionary<Guid, List<Mudanca>> _historico = new();
    private readonly Lock _trava = new();

    public Task<Ocorrencia?> Obter(Guid id, CancellationToken cancelamento) => Task.FromResult(_itens.GetValueOrDefault(id));

    public Task<Ocorrencia?> PorChave(ChaveDaOcorrencia chave, CancellationToken cancelamento) =>
        Task.FromResult(_itens.Values.FirstOrDefault(o => o.Chave == chave));

    public Task<IReadOnlyList<Ocorrencia>> Abertas(IReadOnlyCollection<string> validacoes, CancellationToken cancelamento) =>
        Task.FromResult<IReadOnlyList<Ocorrencia>>([.. _itens.Values.Where(o => !o.Encerrada && validacoes.Contains(o.Chave.Validacao))]);

    public Task<IReadOnlyList<Ocorrencia>> Listar(FiltroDeOcorrencias filtro, int deslocamento, int limite, CancellationToken cancelamento) =>
        Task.FromResult<IReadOnlyList<Ocorrencia>>([.. _itens.Values.Where(filtro.Aceita).OrderByDescending(o => o.AtualizadaEm).ThenBy(o => o.Id).Skip(deslocamento).Take(limite)]);

    public Task Salvar(Ocorrencia ocorrencia, int versaoAnterior, Mudanca? mudanca, CancellationToken cancelamento)
    {
        ArgumentNullException.ThrowIfNull(ocorrencia);
        lock (_trava)
        {
            var gravada = _itens.GetValueOrDefault(ocorrencia.Id)?.Versao ?? 0;
            if (gravada != versaoAnterior)
            {
                throw new VersaoMudouException();
            }

            _itens[ocorrencia.Id] = ocorrencia;
            if (mudanca is not null)
            {
                _historico.GetOrAdd(ocorrencia.Id, _ => []).Add(mudanca);
            }
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<Mudanca>> Historico(Guid id, CancellationToken cancelamento) =>
        Task.FromResult<IReadOnlyList<Mudanca>>([.. _historico.GetValueOrDefault(id) ?? []]);

    public Task<IReadOnlyList<Ocorrencia>> ComEvidencia(string fapiInteractionId, CancellationToken cancelamento) =>
        Task.FromResult<IReadOnlyList<Ocorrencia>>([.. _itens.Values.Where(o => o.Evidencias.Contains(fapiInteractionId, StringComparer.OrdinalIgnoreCase))]);
}

/// <summary>No MongoDB: <c>ocorrencias</c> (com a versão para a concorrência otimista) e <c>historico</c>.</summary>
public sealed class OcorrenciasNoMongo(IMongoClient cliente, OpcoesDoPcm opcoes) : IRepositorioDeOcorrencias
{
    private readonly IMongoCollection<DocumentoDaOcorrencia> _ocorrencias = cliente.GetDatabase(opcoes.Mongo.Banco).GetCollection<DocumentoDaOcorrencia>("ocorrencias");
    private readonly IMongoCollection<DocumentoDoHistorico> _historico = cliente.GetDatabase(opcoes.Mongo.Banco).GetCollection<DocumentoDoHistorico>("historico");

    public async Task<Ocorrencia?> Obter(Guid id, CancellationToken cancelamento) =>
        (await _ocorrencias.Find(d => d.Id == id.ToString()).FirstOrDefaultAsync(cancelamento).ConfigureAwait(false))?.Para();

    public async Task<Ocorrencia?> PorChave(ChaveDaOcorrencia chave, CancellationToken cancelamento)
    {
        ArgumentNullException.ThrowIfNull(chave);
        return (await _ocorrencias.Find(d => d.Chave == chave.Texto).FirstOrDefaultAsync(cancelamento).ConfigureAwait(false))?.Para();
    }

    public async Task<IReadOnlyList<Ocorrencia>> Abertas(IReadOnlyCollection<string> validacoes, CancellationToken cancelamento)
    {
        var encerrados = Regras.Encerrados.Select(Regras.Nome).ToList();
        var filtro = Builders<DocumentoDaOcorrencia>.Filter.In(d => d.Validacao, validacoes) & Builders<DocumentoDaOcorrencia>.Filter.Nin(d => d.Estado, encerrados);
        return [.. (await _ocorrencias.Find(filtro).ToListAsync(cancelamento).ConfigureAwait(false)).Select(d => d.Para())];
    }

    public async Task<IReadOnlyList<Ocorrencia>> Listar(FiltroDeOcorrencias filtro, int deslocamento, int limite, CancellationToken cancelamento)
    {
        ArgumentNullException.ThrowIfNull(filtro);
        var f = Builders<DocumentoDaOcorrencia>.Filter;
        var condicao = f.Empty;
        if (filtro.Severidade is { } severidade)
        {
            condicao &= f.Eq(d => d.Severidade, Regras.Nome(severidade));
        }

        if (filtro.Nivel is { } nivel)
        {
            condicao &= f.In(d => d.Severidade, Enum.GetValues<Severidade>().Where(s => Regras.NivelDa(s) == nivel).Select(Regras.Nome));
        }

        if (filtro.Estado is { } estado)
        {
            condicao &= f.Eq(d => d.Estado, Regras.Nome(estado));
        }

        if (filtro.Validacao is { } validacao)
        {
            condicao &= f.Eq(d => d.Validacao, validacao);
        }

        if (filtro.Organizacao is { } organizacao)
        {
            condicao &= f.Eq(d => d.Organizacao, organizacao.ToString());
        }

        if (filtro.Endpoint is { } endpoint)
        {
            condicao &= f.Eq(d => d.Endpoint, endpoint);
        }

        if (filtro.Dia is { } dia)
        {
            condicao &= f.ElemMatch(d => d.Dias, x => x.Dia == DocumentoDaOcorrencia.Texto(dia));
        }

        var documentos = await _ocorrencias.Find(condicao).SortByDescending(d => d.AtualizadaEm).ThenBy(d => d.Id).Skip(deslocamento).Limit(limite)
            .ToListAsync(cancelamento).ConfigureAwait(false);
        return [.. documentos.Select(d => d.Para())];
    }

    public async Task Salvar(Ocorrencia ocorrencia, int versaoAnterior, Mudanca? mudanca, CancellationToken cancelamento)
    {
        ArgumentNullException.ThrowIfNull(ocorrencia);
        var documento = DocumentoDaOcorrencia.De(ocorrencia);
        if (versaoAnterior == 0)
        {
            try
            {
                await _ocorrencias.InsertOneAsync(documento, cancellationToken: cancelamento).ConfigureAwait(false);
            }
            catch (MongoWriteException erro) when (erro.WriteError.Category == ServerErrorCategory.DuplicateKey)
            {
                throw new VersaoMudouException();
            }
        }
        else
        {
            var resultado = await _ocorrencias.ReplaceOneAsync(d => d.Id == documento.Id && d.Versao == versaoAnterior, documento, cancellationToken: cancelamento).ConfigureAwait(false);
            if (resultado.MatchedCount == 0)
            {
                throw new VersaoMudouException();
            }
        }

        if (mudanca is not null)
        {
            await _historico.InsertOneAsync(DocumentoDoHistorico.De(ocorrencia.Id, mudanca), cancellationToken: cancelamento).ConfigureAwait(false);
        }
    }

    public async Task<IReadOnlyList<Mudanca>> Historico(Guid id, CancellationToken cancelamento)
    {
        var documentos = await _historico.Find(d => d.Chave == id.ToString()).SortBy(d => d.Quando).ToListAsync(cancelamento).ConfigureAwait(false);
        return [.. documentos.Select(d => d.Para())];
    }

    public async Task<IReadOnlyList<Ocorrencia>> ComEvidencia(string fapiInteractionId, CancellationToken cancelamento)
    {
        ArgumentNullException.ThrowIfNull(fapiInteractionId);
        var documentos = await _ocorrencias.Find(d => d.Evidencias.Contains(fapiInteractionId.ToLowerInvariant())).ToListAsync(cancelamento).ConfigureAwait(false);
        return [.. documentos.Select(d => d.Para())];
    }

    /// <summary>Garante o índice único da chave (uma ocorrência por chave).</summary>
    public Task CriarIndices(CancellationToken cancelamento) =>
        _ocorrencias.Indexes.CreateOneAsync(
            new CreateIndexModel<DocumentoDaOcorrencia>(Builders<DocumentoDaOcorrencia>.IndexKeys.Ascending(d => d.Chave), new CreateIndexOptions { Unique = true }),
            cancellationToken: cancelamento);

    [BsonIgnoreExtraElements]
    internal sealed class DocumentoDaOcorrencia
    {
        [BsonId]
        public string Id { get; set; } = "";

        [BsonElement("chave")]
        public string Chave { get; set; } = "";

        [BsonElement("validacao")]
        public string Validacao { get; set; } = "";

        [BsonElement("versaoDaRegra")]
        public int VersaoDaRegra { get; set; }

        [BsonElement("organizacao")]
        public string Organizacao { get; set; } = "";

        [BsonElement("endpoint")]
        public string Endpoint { get; set; } = "";

        [BsonElement("httpMethod")]
        public string HttpMethod { get; set; } = "";

        [BsonElement("apiVersion")]
        public string ApiVersion { get; set; } = "";

        [BsonElement("severidade")]
        public string Severidade { get; set; } = "";

        [BsonElement("estado")]
        public string Estado { get; set; } = "";

        [BsonElement("descricao")]
        public string Descricao { get; set; } = "";

        [BsonElement("dias")]
        public List<DiaComFalha> Dias { get; set; } = [];

        [BsonElement("evidencias")]
        public List<string> Evidencias { get; set; } = [];

        [BsonElement("alertas")]
        public List<Alerta> Alertas { get; set; } = [];

        [BsonElement("abertaEm")]
        public DateTime AbertaEm { get; set; }

        [BsonElement("atualizadaEm")]
        public DateTime AtualizadaEm { get; set; }

        [BsonElement("versao")]
        public int Versao { get; set; }

        [BsonElement("encerradaAte")]
        public string? EncerradaAte { get; set; }

        public static string Texto(DateOnly dia) => dia.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        private static DateOnly Dia(string texto) => DateOnly.ParseExact(texto, "yyyy-MM-dd", CultureInfo.InvariantCulture);

        public static DocumentoDaOcorrencia De(Ocorrencia o) => new()
        {
            Id = o.Id.ToString(),
            Chave = o.Chave.Texto,
            Validacao = o.Chave.Validacao,
            VersaoDaRegra = o.VersaoDaRegra,
            Organizacao = o.Chave.Organizacao.ToString(),
            Endpoint = o.Chave.Endpoint,
            HttpMethod = o.Chave.HttpMethod,
            ApiVersion = o.Chave.ApiVersion,
            Severidade = Regras.Nome(o.Severidade),
            Estado = Regras.Nome(o.Estado),
            Descricao = o.Descricao,
            Dias = [.. o.Dias.OrderBy(d => d.Key).Select(d => new DiaComFalha { Dia = Texto(d.Key), Quantidade = d.Value })],
            Evidencias = [.. o.Evidencias],
            Alertas = [.. o.Alertas.Select(a => new Alerta { Quando = a.Quando.UtcDateTime, Nivel = Regras.Nome(a.Nivel), Destinos = [.. a.Destinos.Select(Regras.Nome)] })],
            AbertaEm = o.AbertaEm.UtcDateTime,
            AtualizadaEm = o.AtualizadaEm.UtcDateTime,
            Versao = o.Versao,
            EncerradaAte = o.EncerradaAte is { } ate ? Texto(ate) : null,
        };

        public Ocorrencia Para() => new(
            Guid.Parse(Id),
            new ChaveDaOcorrencia(Validacao, Guid.Parse(Organizacao), Endpoint, HttpMethod, ApiVersion),
            VersaoDaRegra,
            Regras.SeveridadeDe(Severidade) ?? Dominio.Ocorrencias.Severidade.Baixa,
            Regras.EstadoDe(Estado) ?? EstadoDaOcorrencia.Aberta,
            Descricao,
            Dias.ToDictionary(d => Dia(d.Dia), d => d.Quantidade),
            Evidencias,
            [.. Alertas.Select(a => new AlertaEnviado(
                new DateTimeOffset(DateTime.SpecifyKind(a.Quando, DateTimeKind.Utc)),
                Regras.NivelDe(a.Nivel) ?? Nivel.Informativo,
                [.. a.Destinos.Select(d => Enum.GetValues<Destino>().First(x => Regras.Nome(x) == d))]))],
            new DateTimeOffset(DateTime.SpecifyKind(AbertaEm, DateTimeKind.Utc)),
            new DateTimeOffset(DateTime.SpecifyKind(AtualizadaEm, DateTimeKind.Utc)),
            Versao,
            EncerradaAte is { } ate ? Dia(ate) : null);
    }

    internal sealed class DiaComFalha
    {
        [BsonElement("dia")]
        public string Dia { get; set; } = "";

        [BsonElement("quantidade")]
        public long Quantidade { get; set; }
    }

    internal sealed class Alerta
    {
        [BsonElement("quando")]
        public DateTime Quando { get; set; }

        [BsonElement("nivel")]
        public string Nivel { get; set; } = "";

        [BsonElement("destinos")]
        public List<string> Destinos { get; set; } = [];
    }

    /// <summary>O histórico comum (RN80), com o cadastro "ocorrencias".</summary>
    [BsonIgnoreExtraElements]
    internal sealed class DocumentoDoHistorico
    {
        [BsonId]
        public ObjectId Id { get; set; }

        [BsonElement("cadastro")]
        public string Cadastro { get; set; } = "ocorrencias";

        [BsonElement("chave")]
        public string Chave { get; set; } = "";

        [BsonElement("quando")]
        public DateTime Quando { get; set; }

        [BsonElement("usuario")]
        public string Usuario { get; set; } = "";

        [BsonElement("perfil")]
        public string Perfil { get; set; } = "";

        [BsonElement("motivo")]
        public string Motivo { get; set; } = "";

        [BsonElement("antes")]
        public string? Antes { get; set; }

        [BsonElement("depois")]
        public string Depois { get; set; } = "";

        [BsonElement("correlationId")]
        public string? CorrelationId { get; set; }

        public static DocumentoDoHistorico De(Guid id, Mudanca m) => new()
        {
            Chave = id.ToString(),
            Quando = m.Quando.UtcDateTime,
            Usuario = m.Usuario,
            Perfil = m.Perfil,
            Motivo = m.Motivo,
            Antes = m.Antes is { } antes ? Regras.Nome(antes) : null,
            Depois = Regras.Nome(m.Depois),
            CorrelationId = m.CorrelationId,
        };

        public Mudanca Para() => new(
            new DateTimeOffset(DateTime.SpecifyKind(Quando, DateTimeKind.Utc)), Usuario, Perfil, Motivo,
            Regras.EstadoDe(Antes), Regras.EstadoDe(Depois) ?? EstadoDaOcorrencia.Aberta, CorrelationId);
    }
}
