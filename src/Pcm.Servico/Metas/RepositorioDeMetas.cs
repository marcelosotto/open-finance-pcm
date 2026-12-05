using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;
using MongoDB.Driver;
using Pcm.Dominio.Metas;
using Pcm.Servico.Ocorrencias;

namespace Pcm.Servico.Metas;

/// <summary>Uma mudança das metas, para o histórico (RN80): quem, quando, motivo, antes e depois.</summary>
public sealed record MudancaDeMetas(DateTimeOffset Quando, string Usuario, string Perfil, string Motivo, IReadOnlyDictionary<string, double> Antes, IReadOnlyDictionary<string, double> Depois, string? CorrelationId);

/// <summary>As metas internas vigentes (P-09), com a versão para a concorrência otimista.</summary>
public interface IRepositorioDeMetas
{
    Task<Dominio.Metas.Metas> Obter(CancellationToken cancelamento);

    /// <exception cref="VersaoMudouException">A versão gravada não é mais a lida.</exception>
    Task Salvar(Dominio.Metas.Metas metas, int versaoAnterior, MudancaDeMetas mudanca, CancellationToken cancelamento);

    Task<IReadOnlyList<MudancaDeMetas>> Historico(CancellationToken cancelamento);
}

public sealed class MetasEmMemoria : IRepositorioDeMetas
{
    private readonly Lock _trava = new();
    private readonly List<MudancaDeMetas> _historico = [];
    private Dominio.Metas.Metas _atual = Catalogo.Padrao;

    public Task<Dominio.Metas.Metas> Obter(CancellationToken cancelamento) => Task.FromResult(_atual);

    public Task Salvar(Dominio.Metas.Metas metas, int versaoAnterior, MudancaDeMetas mudanca, CancellationToken cancelamento)
    {
        lock (_trava)
        {
            if (_atual.Versao != versaoAnterior)
            {
                throw new VersaoMudouException();
            }

            _atual = metas;
            _historico.Add(mudanca);
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<MudancaDeMetas>> Historico(CancellationToken cancelamento) => Task.FromResult<IReadOnlyList<MudancaDeMetas>>([.. _historico]);
}

/// <summary>No MongoDB: um documento em <c>metas</c> e o histórico comum, com o cadastro "metas".</summary>
public sealed class MetasNoMongo(IMongoClient cliente, OpcoesDoPcm opcoes) : IRepositorioDeMetas
{
    private const string Id = "vigentes";
    private readonly IMongoCollection<Documento> _metas = cliente.GetDatabase(opcoes.Mongo.Banco).GetCollection<Documento>("metas");
    private readonly IMongoCollection<RegistroDoHistorico> _historico = cliente.GetDatabase(opcoes.Mongo.Banco).GetCollection<RegistroDoHistorico>("historico");

    public async Task<Dominio.Metas.Metas> Obter(CancellationToken cancelamento)
    {
        var documento = await _metas.Find(d => d.Id == Id).FirstOrDefaultAsync(cancelamento).ConfigureAwait(false);
        return documento is null ? Catalogo.Padrao : new Dominio.Metas.Metas(documento.Internas, documento.Versao);
    }

    public async Task Salvar(Dominio.Metas.Metas metas, int versaoAnterior, MudancaDeMetas mudanca, CancellationToken cancelamento)
    {
        ArgumentNullException.ThrowIfNull(metas);
        ArgumentNullException.ThrowIfNull(mudanca);
        var documento = new Documento { Id = Id, Internas = new Dictionary<string, double>(metas.Internas), Versao = metas.Versao };
        try
        {
            // A primeira gravação parte da versão padrão (1), que não existe no banco.
            var filtro = versaoAnterior == Catalogo.Padrao.Versao
                ? Builders<Documento>.Filter.Eq(d => d.Id, Id) & (Builders<Documento>.Filter.Eq(d => d.Versao, versaoAnterior) | Builders<Documento>.Filter.Exists(d => d.Versao, false))
                : Builders<Documento>.Filter.Eq(d => d.Id, Id) & Builders<Documento>.Filter.Eq(d => d.Versao, versaoAnterior);
            var resultado = await _metas.ReplaceOneAsync(filtro, documento, new ReplaceOptions { IsUpsert = versaoAnterior == Catalogo.Padrao.Versao }, cancelamento).ConfigureAwait(false);
            if (resultado.MatchedCount == 0 && resultado.UpsertedId is null)
            {
                throw new VersaoMudouException();
            }
        }
        catch (MongoWriteException erro) when (erro.WriteError.Category == ServerErrorCategory.DuplicateKey)
        {
            throw new VersaoMudouException();
        }

        await _historico.InsertOneAsync(new RegistroDoHistorico
        {
            Quando = mudanca.Quando.UtcDateTime,
            Usuario = mudanca.Usuario,
            Perfil = mudanca.Perfil,
            Motivo = mudanca.Motivo,
            Antes = new Dictionary<string, double>(mudanca.Antes),
            Depois = new Dictionary<string, double>(mudanca.Depois),
            CorrelationId = mudanca.CorrelationId,
        }, cancellationToken: cancelamento).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<MudancaDeMetas>> Historico(CancellationToken cancelamento)
    {
        var registros = await _historico.Find(r => r.Cadastro == "metas").SortBy(r => r.Quando).ToListAsync(cancelamento).ConfigureAwait(false);
        return [.. registros.Select(r => new MudancaDeMetas(new DateTimeOffset(DateTime.SpecifyKind(r.Quando, DateTimeKind.Utc)), r.Usuario, r.Perfil, r.Motivo, r.Antes, r.Depois, r.CorrelationId))];
    }

    [BsonIgnoreExtraElements]
    internal sealed class Documento
    {
        [BsonId]
        public string Id { get; set; } = "vigentes";

        [BsonElement("internas")]
        public Dictionary<string, double> Internas { get; set; } = [];

        [BsonElement("versao")]
        public int Versao { get; set; }
    }

    [BsonIgnoreExtraElements]
    internal sealed class RegistroDoHistorico
    {
        [BsonId]
        public ObjectId Id { get; set; }

        [BsonElement("cadastro")]
        public string Cadastro { get; set; } = "metas";

        [BsonElement("chave")]
        public string Chave { get; set; } = "metas";

        [BsonElement("quando")]
        public DateTime Quando { get; set; }

        [BsonElement("usuario")]
        public string Usuario { get; set; } = "";

        [BsonElement("perfil")]
        public string Perfil { get; set; } = "";

        [BsonElement("motivo")]
        public string Motivo { get; set; } = "";

        [BsonElement("antesMetas")]
        public Dictionary<string, double> Antes { get; set; } = [];

        [BsonElement("depoisMetas")]
        public Dictionary<string, double> Depois { get; set; } = [];

        [BsonElement("correlationId")]
        public string? CorrelationId { get; set; }
    }
}
