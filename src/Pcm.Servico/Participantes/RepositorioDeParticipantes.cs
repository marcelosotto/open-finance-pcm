using System.Collections.Concurrent;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;
using MongoDB.Driver;
using Pcm.Dominio.Participantes;

namespace Pcm.Servico.Participantes;

/// <summary>O cadastro de participantes (RN81, data-model.md).</summary>
public interface IRepositorioDeParticipantes
{
    Task Gravar(IReadOnlyCollection<Participante> participantes, CancellationToken cancelamento);

    /// <summary>Uma página em ordem de <c>organisationId</c>, a partir do que vem depois de <paramref name="depois"/>.</summary>
    Task<IReadOnlyList<Participante>> Listar(Guid? depois, int limite, CancellationToken cancelamento);

    Task<Participante?> Obter(Guid organisationId, CancellationToken cancelamento);
}

/// <summary>O cadastro na memória da instância, quando não há MongoDB configurado.</summary>
public sealed class ParticipantesEmMemoria : IRepositorioDeParticipantes
{
    private readonly ConcurrentDictionary<Guid, Participante> _itens = new();

    public Task Gravar(IReadOnlyCollection<Participante> participantes, CancellationToken cancelamento)
    {
        ArgumentNullException.ThrowIfNull(participantes);
        foreach (var participante in participantes)
        {
            _itens[participante.OrganisationId] = participante;
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<Participante>> Listar(Guid? depois, int limite, CancellationToken cancelamento) =>
        Task.FromResult<IReadOnlyList<Participante>>(_itens.Values
            .Where(p => depois is null || string.CompareOrdinal(p.OrganisationId.ToString(), depois.Value.ToString()) > 0)
            .OrderBy(p => p.OrganisationId.ToString(), StringComparer.Ordinal)
            .Take(limite)
            .ToList());

    public Task<Participante?> Obter(Guid organisationId, CancellationToken cancelamento) =>
        Task.FromResult(_itens.GetValueOrDefault(organisationId));
}

/// <summary>O cadastro na coleção <c>participantes</c> do MongoDB, com upsert por <c>_id</c>.</summary>
public sealed class ParticipantesNoMongo(IMongoClient cliente, OpcoesDoPcm opcoes) : IRepositorioDeParticipantes
{
    private readonly IMongoCollection<Documento> _colecao = cliente.GetDatabase(opcoes.Mongo.Banco).GetCollection<Documento>("participantes");

    public async Task Gravar(IReadOnlyCollection<Participante> participantes, CancellationToken cancelamento)
    {
        ArgumentNullException.ThrowIfNull(participantes);
        if (participantes.Count == 0)
        {
            return;
        }

        var escritas = participantes.Select(p => new ReplaceOneModel<Documento>(
            Builders<Documento>.Filter.Eq(d => d.Id, p.OrganisationId.ToString()), Documento.De(p))
        { IsUpsert = true }).ToList();
        await _colecao.BulkWriteAsync(escritas, cancellationToken: cancelamento).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<Participante>> Listar(Guid? depois, int limite, CancellationToken cancelamento)
    {
        var filtro = depois is null ? Builders<Documento>.Filter.Empty : Builders<Documento>.Filter.Gt(d => d.Id, depois.Value.ToString());
        var documentos = await _colecao.Find(filtro).SortBy(d => d.Id).Limit(limite).ToListAsync(cancelamento).ConfigureAwait(false);
        return documentos.Select(d => d.Para()).ToList();
    }

    public async Task<Participante?> Obter(Guid organisationId, CancellationToken cancelamento)
    {
        var documento = await _colecao.Find(d => d.Id == organisationId.ToString()).FirstOrDefaultAsync(cancelamento).ConfigureAwait(false);
        return documento?.Para();
    }

    /// <summary>O documento da coleção, com os nomes do modelo de dados.</summary>
    [BsonIgnoreExtraElements]
    internal sealed class Documento
    {
        [BsonId]
        public string Id { get; set; } = "";

        [BsonElement("nome")]
        public string Nome { get; set; } = "";

        [BsonElement("papeis")]
        public List<string> Papeis { get; set; } = [];

        [BsonElement("origem")]
        public string Origem { get; set; } = "";

        [BsonElement("atualizadoEm")]
        public BsonDateTime AtualizadoEm { get; set; } = new(0);

        public static Documento De(Participante p) => new()
        {
            Id = p.OrganisationId.ToString(),
            Nome = p.Nome,
            Papeis = [.. p.Papeis],
            Origem = p.Origem,
            AtualizadoEm = new BsonDateTime(p.AtualizadoEm.UtcDateTime),
        };

        public Participante Para() =>
            new(Guid.Parse(Id), Nome, Papeis, Origem, new DateTimeOffset(AtualizadoEm.ToUniversalTime(), TimeSpan.Zero));
    }
}
