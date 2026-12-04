using Confluent.Kafka;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using MongoDB.Bson;
using MongoDB.Driver;
using Pcm.Servico.Armazenamento;

namespace Pcm.Servico.Api;

/// <summary>Uma dependência do papel, conferida em <c>GET /saude/pronto</c> (T-10).</summary>
public interface IVerificacaoDeProntidao
{
    string Nome { get; }

    Task<bool> Pronta(CancellationToken cancelamento);
}

/// <summary>O log responde aos metadados em até 2 s.</summary>
public sealed class LogPronto(OpcoesDoPcm opcoes) : IVerificacaoDeProntidao
{
    public string Nome => "log";

    public Task<bool> Pronta(CancellationToken cancelamento) => Task.Run(
        () =>
        {
            try
            {
                using var admin = new AdminClientBuilder(new AdminClientConfig { BootstrapServers = opcoes.Kafka.Servidores }).Build();
                return admin.GetMetadata(TimeSpan.FromSeconds(2)).Brokers.Count > 0;
            }
            catch (KafkaException)
            {
                return false;
            }
        },
        cancelamento);
}

/// <summary>O banco de eventos responde a um <c>SELECT 1</c>.</summary>
public sealed class ClickHousePronto(ClienteClickHouse cliente) : IVerificacaoDeProntidao
{
    public string Nome => "clickhouse";

    public async Task<bool> Pronta(CancellationToken cancelamento)
    {
        try
        {
            await cliente.Executar("SELECT 1", cancelamento).ConfigureAwait(false);
            return true;
        }
        catch (Exception erro) when (erro is HttpRequestException or ClickHouseException or TaskCanceledException)
        {
            return false;
        }
    }
}

/// <summary>O banco de cadastro responde ao <c>ping</c>.</summary>
public sealed class MongoPronto(IMongoClient cliente, OpcoesDoPcm opcoes) : IVerificacaoDeProntidao
{
    public string Nome => "mongodb";

    public async Task<bool> Pronta(CancellationToken cancelamento)
    {
        try
        {
            using var limite = CancellationTokenSource.CreateLinkedTokenSource(cancelamento);
            limite.CancelAfter(TimeSpan.FromSeconds(2));
            await cliente.GetDatabase(opcoes.Mongo.Banco).RunCommandAsync<BsonDocument>(new BsonDocument("ping", 1), cancellationToken: limite.Token).ConfigureAwait(false);
            return true;
        }
        catch (Exception erro) when (erro is MongoException or TimeoutException or OperationCanceledException)
        {
            return false;
        }
    }
}

/// <summary><c>/saude/vivo</c> e <c>/saude/pronto</c>, fora de <c>/api/v1</c> e sem os cabeçalhos de usuário (T-10).</summary>
public static class Saude
{
    public static void Mapear(IEndpointRouteBuilder rotas)
    {
        rotas.MapGet("/saude/vivo", () => Results.Ok(new { estado = "vivo" }));
        rotas.MapGet("/saude/pronto", async (IEnumerable<IVerificacaoDeProntidao> verificacoes, MetricasDoPcm metricas, CancellationToken cancelamento) =>
        {
            var resultados = new Dictionary<string, bool>(StringComparer.Ordinal);
            foreach (var verificacao in verificacoes)
            {
                resultados[verificacao.Nome] = await verificacao.Pronta(cancelamento).ConfigureAwait(false);
            }

            var pronto = resultados.Values.All(v => v);
            return Results.Json(
                new { estado = pronto ? "pronto" : "indisponivel", dependencias = resultados, atrasoDoConsumidor = metricas.Atraso },
                statusCode: pronto ? StatusCodes.Status200OK : StatusCodes.Status503ServiceUnavailable);
        });
    }
}
