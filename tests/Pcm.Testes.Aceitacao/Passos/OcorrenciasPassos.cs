using Pcm.Dominio.Ocorrencias;
using Reqnroll;
using Reqnroll.UnitTestProvider;

namespace Pcm.Testes.Aceitacao.Passos;

/// <summary>Passos de alertas-e-tratamento.feature desta spec (003), no domínio das ocorrências.</summary>
[Binding]
public sealed class OcorrenciasPassos(IUnitTestRuntimeProvider execucao)
{
    private static readonly Guid Beta = Guid.Parse("bbbbbbbb-0000-4000-8000-00000000000c");
    private static readonly DateOnly Hoje = new(2026, 12, 4);
    private DateTimeOffset _agora = EventosDeTeste.Agora;
    private Ocorrencia? _ocorrencia;
    private ResultadoDaTransicao? _resultado;
    private IReadOnlyList<Destino> _destinos = [];
    private long _contagemAntes;
    private int _alertasAntes;

    [BeforeScenario("spec-004")]
    public void PularSpec004() => execucao.TestIgnore("Metas e regras versionadas: spec 004");

    [BeforeScenario("spec-007")]
    public void PularSpec007() => execucao.TestIgnore("Estimativa da contraparte: spec 007");

    [BeforeScenario("spec-009")]
    public void PularSpec009() => execucao.TestIgnore("Reprocessamento por versão: spec 009");

    private static Falha Falha(string validacao, DateOnly dia, long quantidade, Severidade severidade = Severidade.Alta, int evidencias = 0) =>
        new(validacao, 1, Beta, "/open-banking/accounts/v2/accounts", "GET", "v2", dia, quantidade,
            [.. Enumerable.Range(0, evidencias).Select(_ => Guid.NewGuid().ToString())], severidade, "falha de teste");

    [Given(@"^(\d+) itens do dia com a mesma falha ""(VAL-\d+)"" no mesmo endpoint e método$")]
    public void DadoItensComAFalha(int itens, string validacao)
    {
        // Cada item chega como uma falha do mesmo dia; a contagem do dia é o total visto.
        for (var i = 1; i <= itens; i++)
        {
            _ocorrencia = Regras.Registrar(_ocorrencia, Falha(validacao, Hoje, i, evidencias: 1) with { Evidencias = [.. _ocorrencia?.Evidencias ?? [], Guid.NewGuid().ToString()] }, _agora, Guid.NewGuid);
        }
    }

    [When("o Validador PCM abre as ocorrências")]
    public void QuandoAbre() => Assert.NotNull(_ocorrencia);

    [Then(@"^deve haver uma ocorrência com contagem (\d+)$")]
    public void EntaoContagem(long contagem)
    {
        Assert.Equal(contagem, _ocorrencia!.Contagem);
        Assert.Single(_ocorrencia.Dias);
    }

    [Then(@"^a evidência deve ter até (\d+) fapiInteractionId$")]
    public void EntaoEvidencias(int maximo) => Assert.Equal(maximo, _ocorrencia!.Evidencias.Count);

    [Given("uma ocorrência aberta")]
    public void DadoAberta() => _ocorrencia = Regras.Registrar(null, Falha("VAL-65", Hoje, 10), _agora, Guid.NewGuid);

    [When(@"^a Helena tenta marcá-la como ""(\w+)"" sem motivo$")]
    public void QuandoSemMotivo(string estado) =>
        _resultado = Regras.Transicionar(_ocorrencia!, Regras.EstadoDe(estado)!.Value, motivo: null, _ocorrencia!.Versao, _agora).Resultado;

    [Then("a mudança deve ser recusada")]
    public void EntaoRecusada() => Assert.Equal(ResultadoDaTransicao.SemMotivo, _resultado);

    [Given(@"^uma ocorrência ""RESOLVIDA"" da validação ""(VAL-\d+)""$")]
    public void DadoResolvida(string validacao)
    {
        var aberta = Regras.Registrar(null, Falha(validacao, Hoje, 10, evidencias: 2), _agora, Guid.NewGuid);
        _ocorrencia = Regras.Transicionar(aberta, EstadoDaOcorrencia.Resolvida, "corrigido pelo fornecedor", aberta.Versao, _agora).Nova;
    }

    [When("a mesma falha aparece no dia seguinte")]
    public void QuandoVoltaNoDiaSeguinte()
    {
        _agora = _agora.AddDays(1);
        _ocorrencia = Regras.Registrar(_ocorrencia, Falha(_ocorrencia!.Chave.Validacao, Hoje.AddDays(1), 7, evidencias: 1), _agora, Guid.NewGuid);
    }

    [Then(@"^a ocorrência deve voltar a ""ABERTA"" com a nova evidência$")]
    public void EntaoReaberta()
    {
        Assert.Equal(EstadoDaOcorrencia.Aberta, _ocorrencia!.Estado);
        Assert.Equal(17, _ocorrencia.Contagem);
        Assert.Equal(3, _ocorrencia.Evidencias.Count);
    }

    [Given(@"^uma ocorrência de severidade ""([^""]+)""$")]
    public void DadoSeveridade(string severidade)
    {
        var s = severidade switch { "baixa" => Severidade.Baixa, "média" => Severidade.Media, "alta" => Severidade.Alta, _ => Severidade.Critica };
        _ocorrencia = Regras.Registrar(null, Falha("VAL-65", Hoje, 10, s), _agora, Guid.NewGuid);
    }

    [When("o Validador PCM alerta")]
    public void QuandoAlerta() => _destinos = Regras.Alertar(_ocorrencia!, impactoRegulatorio: true, _agora)!.Alertas[^1].Destinos;

    [Then(@"^o alerta deve ir para ""([^""]+)""$")]
    public void EntaoDestino(string destino)
    {
        var nomes = new Dictionary<Destino, string> { [Destino.Painel] = "painel", [Destino.Chat] = "chat do time", [Destino.Incidentes] = "ferramenta de incidentes", [Destino.Conformidade] = "conformidade" };
        var partes = _destinos.Select(d => nomes[d]).ToList();
        var esperado = partes.Count == 1 ? partes[0] : string.Join(", ", partes.SkipLast(1)) + " e " + partes[^1];
        Assert.Equal(destino, esperado);
    }

    [Given("uma ocorrência crítica aberta que já gerou alerta")]
    public void DadoCriticaAlertada()
    {
        var aberta = Regras.Registrar(null, Falha("VAL-65", Hoje, 10, Severidade.Critica), _agora, Guid.NewGuid);
        _ocorrencia = Regras.Alertar(aberta, impactoRegulatorio: true, _agora);
        _contagemAntes = _ocorrencia!.Contagem;
        _alertasAntes = _ocorrencia.Alertas.Count;
    }

    [When("a mesma falha aparece de novo na hora seguinte")]
    public void QuandoVoltaNaHoraSeguinte()
    {
        _agora = _agora.AddHours(1);
        _ocorrencia = Regras.Registrar(_ocorrencia, Falha("VAL-65", Hoje, 25, Severidade.Critica), _agora, Guid.NewGuid);
    }

    [Then("nenhum novo alerta deve ser enviado")]
    public void EntaoSemNovoAlerta()
    {
        Assert.Null(Regras.Alertar(_ocorrencia!, impactoRegulatorio: true, _agora));
        Assert.Equal(_alertasAntes, _ocorrencia!.Alertas.Count);
    }

    [Then("a contagem da ocorrência deve aumentar")]
    public void EntaoContagemAumenta() => Assert.True(_ocorrencia!.Contagem > _contagemAntes);
}
