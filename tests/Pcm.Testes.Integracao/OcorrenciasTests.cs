using Microsoft.Extensions.DependencyInjection;
using Pcm.Dominio.Ocorrencias;
using Pcm.Servico.Ocorrencias;

namespace Pcm.Testes.Integracao;

/// <summary>As ocorrências no MongoDB (spec 003): gravação com versão, índice único da chave, filtros e histórico.</summary>
public sealed class OcorrenciasTests(Infraestrutura infra)
{
    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    private static Falha Falha(string validacao, int dia, Severidade severidade = Severidade.Critica) =>
        new(validacao, 1, Guid.Parse(EventosDeTeste.BancoAlfa), "/x", "GET", "v2", new DateOnly(2026, 12, dia), 10, ["f1", "f2"], severidade, "P95 acima");

    [Fact]
    public async Task Grava_lista_e_guarda_historico_com_concorrencia_otimista()
    {
        await using var fabrica = new FabricaReal(infra, "pcm_" + Guid.NewGuid().ToString("N")[..10], "api");
        var repositorio = fabrica.Services.GetRequiredService<IRepositorioDeOcorrencias>();
        var mongo = Assert.IsType<OcorrenciasNoMongo>(repositorio);
        await mongo.CriarIndices(Cancelamento);

        var aberta = Regras.Registrar(null, Falha("VAL-65", 3), EventosDeTeste.Agora, Guid.NewGuid);
        await repositorio.Salvar(aberta, 0, new Mudanca(EventosDeTeste.Agora, "validador-pcm", "validador-pcm", "abriu", null, aberta.Estado, null), Cancelamento);
        var outra = Regras.Registrar(null, Falha("VAL-66", 3, Severidade.Alta), EventosDeTeste.Agora, Guid.NewGuid);
        await repositorio.Salvar(outra, 0, null, Cancelamento);
        await Assert.ThrowsAsync<VersaoMudouException>(() => repositorio.Salvar(Regras.Registrar(null, Falha("VAL-65", 3), EventosDeTeste.Agora, Guid.NewGuid), 0, null, Cancelamento));

        var lida = (await repositorio.PorChave(aberta.Chave, Cancelamento))!;
        Assert.Equal(aberta.Id, lida.Id);
        Assert.Equal(aberta.Dias, lida.Dias);
        Assert.Equal(aberta.AbertaEm, lida.AbertaEm);

        var alertada = Regras.Alertar(Regras.Registrar(lida, Falha("VAL-65", 4), EventosDeTeste.Agora, Guid.NewGuid), true, EventosDeTeste.Agora.AddMinutes(1))!;
        await repositorio.Salvar(alertada, lida.Versao, null, Cancelamento);
        await Assert.ThrowsAsync<VersaoMudouException>(() => repositorio.Salvar(alertada, lida.Versao, null, Cancelamento));
        var (_, resolvida) = Regras.Transicionar(alertada, EstadoDaOcorrencia.Resolvida, "corrigido", alertada.Versao, EventosDeTeste.Agora.AddMinutes(2));
        await repositorio.Salvar(resolvida!, alertada.Versao, new Mudanca(EventosDeTeste.Agora.AddMinutes(2), "helena", "engenharia", "corrigido", alertada.Estado, resolvida!.Estado, "c-1"), Cancelamento);

        var relida = (await repositorio.Obter(aberta.Id, Cancelamento))!;
        Assert.Equal((EstadoDaOcorrencia.Resolvida, 20L, true), (relida.Estado, relida.Contagem, relida.JaAlertou));
        Assert.Equal(new DateOnly(2026, 12, 4), relida.EncerradaAte);
        Assert.Equal([Destino.Painel, Destino.Chat, Destino.Incidentes, Destino.Conformidade], relida.Alertas[0].Destinos);
        var historico = await repositorio.Historico(aberta.Id, Cancelamento);
        Assert.Equal([(null, EstadoDaOcorrencia.Aberta), (EstadoDaOcorrencia.Aberta, EstadoDaOcorrencia.Resolvida)], historico.Select(h => ((EstadoDaOcorrencia?)h.Antes, h.Depois)));
        Assert.Equal("c-1", historico[1].CorrelationId);

        Assert.Equal([outra.Id], (await repositorio.Abertas(["VAL-65", "VAL-66"], Cancelamento)).Select(o => o.Id));
        Assert.Equal(2, (await repositorio.Listar(new FiltroDeOcorrencias(), 0, 10, Cancelamento)).Count);
        Assert.Single(await repositorio.Listar(new FiltroDeOcorrencias(), 1, 10, Cancelamento));
        var filtro = new FiltroDeOcorrencias(Severidade.Critica, Nivel.Vermelho, EstadoDaOcorrencia.Resolvida, "VAL-65", Guid.Parse(EventosDeTeste.BancoAlfa), "/x", new DateOnly(2026, 12, 4));
        Assert.Equal([aberta.Id], (await repositorio.Listar(filtro, 0, 10, Cancelamento)).Select(o => o.Id));
        Assert.Empty(await repositorio.Listar(new FiltroDeOcorrencias(Dia: new DateOnly(2026, 12, 9)), 0, 10, Cancelamento));
        Assert.Equal(2, (await repositorio.ComEvidencia("F1", Cancelamento)).Count);
        Assert.Empty(await repositorio.ComEvidencia("outra", Cancelamento));
        Assert.Null(await repositorio.Obter(Guid.NewGuid(), Cancelamento));
        Assert.Null(await repositorio.PorChave(outra.Chave with { Endpoint = "/y" }, Cancelamento));
    }
}

/// <summary>As metas no MongoDB (spec 011): a primeira gravação parte da padrão, a versão é conferida e o histórico guarda o antes e o depois.</summary>
public sealed class MetasTests(Infraestrutura infra)
{
    [Fact]
    public async Task Grava_com_versao_e_historico()
    {
        var cancelamento = TestContext.Current.CancellationToken;
        await using var fabrica = new FabricaReal(infra, "pcm_" + Guid.NewGuid().ToString("N")[..10], "api");
        var repositorio = fabrica.Services.GetRequiredService<Pcm.Servico.Metas.IRepositorioDeMetas>();
        Assert.IsType<Pcm.Servico.Metas.MetasNoMongo>(repositorio);
        Assert.Equal(1, (await repositorio.Obter(cancelamento)).Versao);
        var mudanca = new Pcm.Servico.Metas.MudancaDeMetas(EventosDeTeste.Agora, "helena", "engenharia", "ajuste", new Dictionary<string, double> { ["sucesso"] = 0.95 }, new Dictionary<string, double> { ["sucesso"] = 0.97 }, "c-1");
        await repositorio.Salvar(new Pcm.Dominio.Metas.Metas(new Dictionary<string, double> { ["sucesso"] = 0.97 }, 2), 1, mudanca, cancelamento);
        await Assert.ThrowsAsync<VersaoMudouException>(() => repositorio.Salvar(new Pcm.Dominio.Metas.Metas(new Dictionary<string, double>(), 2), 1, mudanca, cancelamento));
        await repositorio.Salvar(new Pcm.Dominio.Metas.Metas(new Dictionary<string, double> { ["sucesso"] = 0.99 }, 3), 2, mudanca, cancelamento);
        await Assert.ThrowsAsync<VersaoMudouException>(() => repositorio.Salvar(new Pcm.Dominio.Metas.Metas(new Dictionary<string, double>(), 4), 2, mudanca, cancelamento));
        var lidas = await repositorio.Obter(cancelamento);
        Assert.Equal((3, 0.99), (lidas.Versao, lidas.Interna("sucesso")));
        var historico = await repositorio.Historico(cancelamento);
        Assert.Equal(2, historico.Count);
        Assert.Equal((0.95, 0.97, "c-1"), (historico[0].Antes["sucesso"], historico[0].Depois["sucesso"], historico[0].CorrelationId));
    }
}
