using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MongoDB.Driver;
using Pcm.Dominio.Ingestao;
using Pcm.Servico.Api;
using Pcm.Servico.Armazenamento;
using Pcm.Servico.Ingestao;
using Pcm.Servico.Ingestor;
using Pcm.Servico.Participantes;

namespace Pcm.Servico;

/// <summary>Liga os papéis do processo, da mesma imagem: <c>ingestor</c>, <c>worker</c> e <c>api</c> (ADR-006).</summary>
public static class Composicao
{
    public static OpcoesDoPcm Adicionar(WebApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var opcoes = builder.Configuration.GetSection(OpcoesDoPcm.Secao).Get<OpcoesDoPcm>() ?? new OpcoesDoPcm();
        var servicos = builder.Services;
        servicos.AddSingleton(opcoes);
        servicos.TryAddSingleton(TimeProvider.System);
        servicos.AddProblemDetails();
        servicos.AddMetrics();
        servicos.AddSingleton<MetricasDoPcm>();

        if (opcoes.Tem("ingestor"))
        {
            servicos.TryAddSingleton<ILogDeEventos, LogKafka>();
            servicos.AddHostedService<CriacaoDosTopicos>();
            servicos.AddSingleton(sp => new LimiteDeTaxa(opcoes.Ingestor.EventosPorSegundo, opcoes.Ingestor.Rajada, sp.GetRequiredService<TimeProvider>()));
            servicos.TryAddEnumerable(ServiceDescriptor.Singleton<IVerificacaoDeProntidao, LogPronto>());
        }

        if (opcoes.Tem("worker") || opcoes.Tem("api"))
        {
            servicos.AddHttpClient<ClienteClickHouse>(c => c.Timeout = TimeSpan.FromSeconds(30));
            servicos.TryAddSingleton<IGravadorDeLinhas>(sp => sp.GetRequiredService<ClienteClickHouse>());
            servicos.TryAddEnumerable(ServiceDescriptor.Singleton<IVerificacaoDeProntidao, ClickHousePronto>());
            servicos.TryAddSingleton<Desempenho.ILeituraDoDesempenho, Desempenho.LeituraDoDesempenhoNoClickHouse>();
            if (opcoes.Mongo.Conexao.Length == 0)
            {
                servicos.TryAddSingleton<IRepositorioDeParticipantes, ParticipantesEmMemoria>();
                servicos.TryAddSingleton<Ocorrencias.IRepositorioDeOcorrencias, Ocorrencias.OcorrenciasEmMemoria>();
                servicos.TryAddSingleton<Metas.IRepositorioDeMetas, Metas.MetasEmMemoria>();
            }
            else
            {
                servicos.TryAddSingleton<IMongoClient>(_ => new MongoClient(opcoes.Mongo.Conexao));
                servicos.TryAddSingleton<IRepositorioDeParticipantes, ParticipantesNoMongo>();
                servicos.TryAddSingleton<Ocorrencias.IRepositorioDeOcorrencias, Ocorrencias.OcorrenciasNoMongo>();
                servicos.TryAddSingleton<Metas.IRepositorioDeMetas, Metas.MetasNoMongo>();
                servicos.TryAddEnumerable(ServiceDescriptor.Singleton<IVerificacaoDeProntidao, MongoPronto>());
            }
        }

        if (opcoes.Tem("worker"))
        {
            servicos.AddSingleton<AplicacaoDasMigracoes>();
            servicos.AddHostedService(sp => sp.GetRequiredService<AplicacaoDasMigracoes>());
            servicos.AddSingleton<GravacaoDasMedicoes>();
            servicos.AddHostedService<ConsumidorDeMedicoes>();
            servicos.AddHttpClient<SincronizadorDoColetor>(c => c.Timeout = TimeSpan.FromSeconds(10));
            servicos.AddHostedService(sp => sp.GetRequiredService<SincronizadorDoColetor>());
            servicos.AddSingleton<Desempenho.CalculoDoDesempenho>();
            servicos.AddHostedService(sp => sp.GetRequiredService<Desempenho.CalculoDoDesempenho>());
            servicos.AddHttpClient<Ocorrencias.INotificador, Ocorrencias.NotificadorPorWebhook>(c => c.Timeout = TimeSpan.FromSeconds(10));
            servicos.AddSingleton<Ocorrencias.AvaliacaoDasOcorrencias>();
            servicos.AddHostedService(sp => sp.GetRequiredService<Ocorrencias.AvaliacaoDasOcorrencias>());
        }

        if (opcoes.Tem("api"))
        {
            servicos.TryAddSingleton<ILeituraDeChamadas, LeituraNoClickHouse>();
            servicos.TryAddSingleton<IAtrasoDoConsumidor, AtrasoNoKafka>();
            servicos.AddHostedService<MedicaoDoAtraso>();
        }

        return opcoes;
    }

    public static void Mapear(WebApplication app, OpcoesDoPcm opcoes)
    {
        ArgumentNullException.ThrowIfNull(app);
        ArgumentNullException.ThrowIfNull(opcoes);
        Saude.Mapear(app);
        if (opcoes.Tem("ingestor"))
        {
            RotasDoIngestor.Mapear(app);
        }

        if (opcoes.Tem("api"))
        {
            RotasDaApi.Mapear(app);
            Contrato.Publicar(app);
        }
    }
}
