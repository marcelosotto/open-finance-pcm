using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Driver;
using Pcm.Dominio.Participantes;
using Pcm.Servico;
using Pcm.Servico.Api;
using Pcm.Servico.Armazenamento;
using Pcm.Servico.Ingestao;
using Pcm.Servico.Participantes;
using Testcontainers.ClickHouse;
using Testcontainers.MongoDb;
using Testcontainers.Redpanda;

[assembly: AssemblyFixture(typeof(Pcm.Testes.Integracao.Infraestrutura))]

namespace Pcm.Testes.Integracao;

/// <summary>Redpanda, ClickHouse e MongoDB descartáveis (RNF11). Sem Docker, os testes falham, nunca pulam.</summary>
public sealed class Infraestrutura : IAsyncLifetime
{
    public RedpandaContainer Redpanda { get; } = new RedpandaBuilder("docker.redpanda.com/redpandadata/redpanda:v25.2.9").Build();

    public ClickHouseContainer ClickHouse { get; } = new ClickHouseBuilder("clickhouse/clickhouse-server:25.8").Build();

    public MongoDbContainer Mongo { get; } = new MongoDbBuilder("mongo:8.0").Build();

    public async ValueTask InitializeAsync() => await Task.WhenAll(Redpanda.StartAsync(), ClickHouse.StartAsync(), Mongo.StartAsync());

    public async ValueTask DisposeAsync()
    {
        await Redpanda.DisposeAsync();
        await ClickHouse.DisposeAsync();
        await Mongo.DisposeAsync();
    }

    public string UrlDoClickHouse => $"http://{ClickHouse.Hostname}:{ClickHouse.GetMappedPublicPort(8123)}/";
}

/// <summary>O Validador PCM com os papéis pedidos, contra a infraestrutura descartável; cada teste usa o próprio banco e tópico.</summary>
internal sealed class FabricaReal(Infraestrutura infra, string banco, string papeis = "ingestor,worker,api") : WebApplicationFactory<Pcm.Host.MarcaDoHost>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("Pcm:Papeis", papeis);
        builder.UseSetting("Pcm:TokenDeServico", EventosDeTeste.Token);
        builder.UseSetting("Pcm:Ambiente", EventosDeTeste.Ambiente);
        builder.UseSetting("Pcm:Kafka:Servidores", infra.Redpanda.GetBootstrapAddress());
        builder.UseSetting("Pcm:Kafka:Topico", $"{banco}.chamada.capturada");
        builder.UseSetting("Pcm:Kafka:Grupo", $"{banco}-gravacao");
        builder.UseSetting("Pcm:ClickHouse:Url", infra.UrlDoClickHouse);
        builder.UseSetting("Pcm:ClickHouse:Usuario", ClickHouseBuilder.DefaultUsername);
        builder.UseSetting("Pcm:ClickHouse:Senha", ClickHouseBuilder.DefaultPassword);
        builder.UseSetting("Pcm:ClickHouse:Banco", banco);
        builder.UseSetting("Pcm:Mongo:Conexao", infra.Mongo.GetConnectionString());
        builder.UseSetting("Pcm:Mongo:Banco", banco);
        builder.UseSetting("Pcm:Consumidor:EsperaMaxima", "00:00:00.200");
        builder.UseSetting("Pcm:Participantes:InstituicaoPropria:OrganisationId", EventosDeTeste.InstituicaoA);
    }

    public HttpClient Cliente()
    {
        var cliente = CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", EventosDeTeste.Token);
        cliente.DefaultRequestHeaders.Add("X-Usuario", "julia");
        cliente.DefaultRequestHeaders.Add("X-Perfil", "engenharia");
        return cliente;
    }
}

public sealed class IngestaoPontaAPontaTests(Infraestrutura infra)
{
    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    private static string Banco() => "pcm_" + Guid.NewGuid().ToString("N")[..10];

    private static async Task<long> Contar(IServiceProvider servicos, string banco)
    {
        var cliente = servicos.GetRequiredService<ClienteClickHouse>();
        try
        {
            var linhas = await cliente.Consultar($"SELECT count() AS n FROM {banco}.eventos_medicao FINAL", new Dictionary<string, string>(), Cancelamento);
            return ClienteClickHouse.Inteiro(linhas[0]["n"]);
        }
        catch (ClickHouseException)
        {
            return -1;
        }
    }

    private static async Task<long> Esperar(Func<Task<long>> contar, long esperado)
    {
        var limite = DateTime.UtcNow.AddSeconds(60);
        long atual;
        while ((atual = await contar()) != esperado && DateTime.UtcNow < limite)
        {
            await Task.Delay(300, Cancelamento);
        }

        return atual;
    }

    private static Task<HttpResponseMessage> Enviar(HttpClient cliente, JsonArray lote) => EnviarComoOColetor(cliente, lote.ToJsonString());

    /// <summary>Envia como o Coletor: em 503 (o log ainda subindo o tópico), reenvia o lote inteiro (contrato de entrada).</summary>
    internal static async Task<HttpResponseMessage> EnviarComoOColetor(HttpClient cliente, string json)
    {
        for (var tentativa = 1; ; tentativa++)
        {
            using var pedido = EventosDeTeste.Envio(json);
            var resposta = await cliente.SendAsync(pedido, Cancelamento);
            if (resposta.StatusCode != HttpStatusCode.ServiceUnavailable || tentativa == 10)
            {
                return resposta;
            }

            resposta.Dispose();
            await Task.Delay(1000, Cancelamento);
        }
    }

    [Fact]
    public async Task Eventos_aceitos_chegam_a_tabela_sem_duplicar_e_saem_na_consulta()
    {
        var banco = Banco();
        await using var fabrica = new FabricaReal(infra, banco);
        using var cliente = fabrica.Cliente();
        // Hora real: a tabela tem TTL de 90 dias, e um evento velho demais poderia sumir na fusão.
        var agora = DateTimeOffset.FromUnixTimeMilliseconds(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        var de = EventosDeTeste.Texto(agora.AddDays(-1));
        var ate = EventosDeTeste.Texto(agora.AddDays(1));
        var lote = EventosDeTeste.Lote(500, i =>
        {
            var evento = EventosDeTeste.Chamada(agora.AddSeconds(-i));
            evento["documentHash"] = new string('a', 64);
            evento["hmacKeyVersion"] = "v1";
            return evento;
        });
        Assert.Equal(HttpStatusCode.Accepted, (await Enviar(cliente, lote)).StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, (await Enviar(cliente, lote)).StatusCode);

        Assert.Equal(500, await Esperar(() => Contar(fabrica.Services, banco), 500));
        await Task.Delay(1000, Cancelamento);
        Assert.Equal(500, await Contar(fabrica.Services, banco));

        var resposta = await cliente.PostAsJsonAsync("/api/v1/chamadas/consultas", new
        {
            consentId = EventosDeTeste.ConsentimentoAlfa,
            de,
            ate,
            limite = 200,
        }, Cancelamento);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var corpo = (await resposta.Content.ReadFromJsonAsync<JsonObject>(Cancelamento))!;
        Assert.Equal(200, corpo["itens"]!.AsArray().Count);
        var primeiro = corpo["itens"]![0]!;
        Assert.Equal(EventosDeTeste.Texto(agora), primeiro["timestamp"]!.GetValue<string>());
        foreach (var campo in new[] { "role", "family", "statusCode", "outcome", "statusOrigin", "clientOrgId", "serverOrgId" })
        {
            Assert.NotNull(primeiro[campo]);
        }

        Assert.Equal(EventosDeTeste.ConsentimentoAlfa, primeiro["additionalInfo"]!["consentId"]!.GetValue<string>());
        Assert.Equal("aaaaaaaa", primeiro["documentHashPrefixo"]!.GetValue<string>());
        Assert.DoesNotContain(new string('a', 64), corpo.ToJsonString(), StringComparison.Ordinal);

        var segunda = await cliente.PostAsJsonAsync("/api/v1/chamadas/consultas", new
        {
            documentHashes = new[] { new { hash = new string('a', 64), hmacKeyVersion = "v1" } },
            de,
            ate,
            limite = 500,
            cursor = corpo["proximoCursor"]!.GetValue<string>(),
        }, Cancelamento);
        var restante = (await segunda.Content.ReadFromJsonAsync<JsonObject>(Cancelamento))!;
        Assert.Equal(300, restante["itens"]!.AsArray().Count);
        Assert.Null(restante["proximoCursor"]);

        var porFapi = await cliente.PostAsJsonAsync("/api/v1/chamadas/consultas", new
        {
            fapiInteractionId = primeiro["fapiInteractionId"]!.GetValue<string>(),
            de,
            ate,
            role = "CLIENT",
        }, Cancelamento);
        Assert.Single((await porFapi.Content.ReadFromJsonAsync<JsonObject>(Cancelamento))!["itens"]!.AsArray());

        var pronto = await cliente.GetAsync(new Uri("/saude/pronto", UriKind.Relative), Cancelamento);
        Assert.Equal(HttpStatusCode.OK, pronto.StatusCode);
        Assert.True(fabrica.Services.GetRequiredService<IAtrasoDoConsumidor>().Medir() is >= 0);
    }

    [Fact]
    public async Task Consumidor_parado_nao_atrasa_o_produtor_e_nada_se_perde()
    {
        var banco = Banco();
        await using (var soIngestor = new FabricaReal(infra, banco, "ingestor"))
        {
            using var cliente = soIngestor.Cliente();
            for (var i = 0; i < 10; i++)
            {
                Assert.Equal(HttpStatusCode.Accepted, (await Enviar(cliente, EventosDeTeste.Lote(50, _ => EventosDeTeste.Chamada(DateTimeOffset.UtcNow)))).StatusCode);
            }
        }

        await using var completo = new FabricaReal(infra, banco, "worker,api");
        using var api = completo.Cliente();
        Assert.Equal(500, await Esperar(() => Contar(completo.Services, banco), 500));
    }

    [Fact]
    public async Task Cadastro_no_MongoDB_e_a_instituicao_da_configuracao()
    {
        var banco = Banco();
        await using var fabrica = new FabricaReal(infra, banco, "worker,api");
        using var cliente = fabrica.Cliente();
        var repositorio = fabrica.Services.GetRequiredService<IRepositorioDeParticipantes>();
        Assert.IsType<ParticipantesNoMongo>(repositorio);
        await repositorio.Gravar([Participante.DoColetor(Guid.Parse(EventosDeTeste.BancoAlfa), "Banco Alfa", EventosDeTeste.Agora)], Cancelamento);
        await repositorio.Gravar([Participante.DoColetor(Guid.Parse(EventosDeTeste.BancoAlfa), "Banco Alfa S.A.", EventosDeTeste.Agora)], Cancelamento);
        await repositorio.Gravar([], Cancelamento);
        await fabrica.Services.GetRequiredService<SincronizadorDoColetor>().Sincronizar(Cancelamento);

        var lista = await cliente.GetFromJsonAsync<JsonObject>("/api/v1/participantes?limite=500", Cancelamento);
        var nomes = lista!["itens"]!.AsArray().Select(i => i!["nome"]!.GetValue<string>()).ToList();
        Assert.Equal(["Instituição A", "Banco Alfa S.A."], nomes);
        var alfa = await repositorio.Obter(Guid.Parse(EventosDeTeste.BancoAlfa), Cancelamento);
        Assert.Equal(EventosDeTeste.Agora, alfa!.AtualizadoEm);
        Assert.Null(await repositorio.Obter(Guid.NewGuid(), Cancelamento));
        Assert.Single(await repositorio.Listar(Guid.Parse(EventosDeTeste.InstituicaoA), 10, Cancelamento));
    }

    [Fact]
    public async Task Prontidao_indisponivel_sem_as_dependencias()
    {
        var opcoes = new OpcoesDoPcm
        {
            Kafka = new OpcoesDoKafka { Servidores = "127.0.0.1:1" },
            ClickHouse = new OpcoesDoClickHouse { Url = new Uri("http://127.0.0.1:1/") },
        };
        Assert.False(await new LogPronto(opcoes).Pronta(Cancelamento));
        using var http = new HttpClient();
        Assert.False(await new ClickHousePronto(new ClienteClickHouse(http, opcoes)).Pronta(Cancelamento));
        var mongo = new MongoClient(new MongoClientSettings { Server = new MongoServerAddress("127.0.0.1", 1), ServerSelectionTimeout = TimeSpan.FromMilliseconds(500) });
        Assert.False(await new MongoPronto(mongo, opcoes).Pronta(Cancelamento));
        using var atraso = new AtrasoNoKafka(opcoes);
        Assert.Null(atraso.Medir());
    }
}
