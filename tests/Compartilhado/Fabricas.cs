using System.Collections.Concurrent;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Pcm.Dominio.Consulta;
using Pcm.Servico.Api;
using Pcm.Servico.Armazenamento;
using Pcm.Servico.Ingestao;
using Pcm.Servico.Ingestor;

namespace Pcm.Testes;

/// <summary>Um log em memória, que pode estar fora do ar.</summary>
internal sealed class LogEmMemoria : ILogDeEventos
{
    public ConcurrentQueue<EventoParaOLog> Gravados { get; } = new();

    public bool ForaDoAr { get; set; }

    public Task Gravar(IReadOnlyList<EventoParaOLog> eventos, CancellationToken cancelamento)
    {
        if (ForaDoAr)
        {
            throw new LogIndisponivelException("fora do ar");
        }

        foreach (var evento in eventos)
        {
            Gravados.Enqueue(evento);
        }

        return Task.CompletedTask;
    }

    public IReadOnlyList<JsonObject> Eventos() => [.. Gravados.Select(e => JsonNode.Parse(e.Valor)!.AsObject())];
}

/// <summary>
/// A tabela em memória, com a regra do <c>ReplacingMergeTree</c>: a última linha de cada <c>event_id</c> vale (research R2).
/// </summary>
internal sealed class GravadorEmMemoria : IGravadorDeLinhas
{
    private readonly ConcurrentDictionary<string, JsonObject> _linhas = new();

    public bool ForaDoAr { get; set; }

    public Task Inserir(string tabela, IReadOnlyCollection<JsonObject> linhas, CancellationToken cancelamento)
    {
        if (ForaDoAr)
        {
            throw new ClickHouseException("fora do ar");
        }

        foreach (var linha in linhas)
        {
            _linhas[linha["event_id"]!.GetValue<string>()] = linha;
        }

        return Task.CompletedTask;
    }

    public IReadOnlyList<JsonObject> Linhas => [.. _linhas.Values];
}

/// <summary>Uma leitura fixa das chamadas, para os testes da API sem ClickHouse.</summary>
internal sealed class LeituraFixa : ILeituraDeChamadas
{
    public List<JsonObject> Linhas { get; } = [];

    public CriterioDaConsulta? Ultimo { get; private set; }

    public Task<PaginaDeChamadas> Consultar(CriterioDaConsulta criterio, CancellationToken cancelamento)
    {
        Ultimo = criterio;
        IReadOnlyList<JsonObject> linhas = criterio.Tipo == TipoDeCriterio.FapiInteractionId
            ? [.. Linhas.Where(l => l["fapi_interaction_id"]!.GetValue<string>() == criterio.Valores[0])]
            : Linhas;
        return Task.FromResult(LeituraNoClickHouse.Pagina(linhas, criterio.Limite));
    }
}

/// <summary>O host com os papéis pedidos, sem tarefas de fundo e com os adaptadores em memória.</summary>
internal sealed class FabricaDoPcm(string papeis, IReadOnlyDictionary<string, string>? configuracao = null, DateTimeOffset? agora = null) : WebApplicationFactory<Pcm.Host.MarcaDoHost>
{
    public LogEmMemoria Log { get; } = new();

    public LeituraFixa Leitura { get; } = new();

    public DesempenhoEmMemoria Desempenho { get; } = new();

    public Microsoft.Extensions.Time.Testing.FakeTimeProvider Relogio { get; } = new(agora ?? EventosDeTeste.Agora);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.UseSetting("Pcm:Papeis", papeis);
        builder.UseSetting("Pcm:TokenDeServico", EventosDeTeste.Token);
        builder.UseSetting("Pcm:Ambiente", EventosDeTeste.Ambiente);
        builder.UseSetting("Pcm:Kafka:CriarTopicos", "false");
        builder.UseSetting("Pcm:ClickHouse:Url", "http://127.0.0.1:1/");
        foreach (var (chave, valor) in configuracao ?? new Dictionary<string, string>())
        {
            builder.UseSetting(chave, valor);
        }

        builder.ConfigureServices(s =>
        {
            s.RemoveAll<IHostedService>();
            s.AddSingleton<ILogDeEventos>(Log);
            s.AddSingleton<ILeituraDeChamadas>(Leitura);
            s.AddSingleton<Pcm.Servico.Desempenho.ILeituraDoDesempenho>(Desempenho);
            s.AddSingleton<TimeProvider>(Relogio);
            s.AddSingleton<IAtrasoDoConsumidor>(new AtrasoFixo());
        });
    }

    private sealed class AtrasoFixo : IAtrasoDoConsumidor
    {
        public long? Medir() => 0;
    }
}
