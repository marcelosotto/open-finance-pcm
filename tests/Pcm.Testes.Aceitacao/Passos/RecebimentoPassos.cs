using System.Diagnostics.Metrics;
using System.Net;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Pcm.Servico;
using Pcm.Servico.Ingestao;
using Reqnroll;
using Reqnroll.UnitTestProvider;

namespace Pcm.Testes.Aceitacao.Passos;

/// <summary>
/// Passos de recebimento-de-eventos.feature (spec 001): o ingestor de verdade com o log em memória, e a gravação do
/// consumidor com a tabela em memória, que segue a regra do <c>ReplacingMergeTree</c>.
/// </summary>
[Binding]
public sealed class RecebimentoPassos(IUnitTestRuntimeProvider execucao) : IDisposable
{
    private readonly FabricaDoPcm _fabrica = new("ingestor", new Dictionary<string, string>
    {
        ["Pcm:Ingestor:EventosPorSegundo"] = "1",
        ["Pcm:Ingestor:Rajada"] = "1000",
    });

    private readonly GravadorEmMemoria _tabela = new();
    private readonly MetricasDoPcm _metricas = new(new Medidores());
    private JsonArray _lote = [];
    private string? _conteudo;
    private readonly List<(HttpStatusCode Status, JsonNode? Corpo, HttpResponseMessage Resposta)> _respostas = [];

    public void Dispose()
    {
        foreach (var (_, _, resposta) in _respostas)
        {
            resposta.Dispose();
        }

        _metricas.Dispose();
        _fabrica.Dispose();
    }

    [BeforeScenario("adiado")]
    public void PularAdiado() => execucao.TestIgnore("Adiado: papel SERVER sem produtor (RN03, PA19)");

    [BeforeScenario("pendente-pa25")]
    public void PularPendente() => execucao.TestIgnore("Depende do acesso ao lote do fornecedor (PA25): entra na spec da conciliação");

    private (HttpStatusCode Status, JsonNode? Corpo, HttpResponseMessage Resposta) Ultima => _respostas[^1];

    private JsonArray Recusas => Ultima.Corpo!["rejected"]!.AsArray();

    private async Task Enviar(string? conteudo = null)
    {
        using var cliente = _fabrica.CreateClient();
        var resposta = await cliente.SendAsync(EventosDeTeste.Envio(conteudo ?? _conteudo ?? _lote.ToJsonString()));
        var texto = await resposta.Content.ReadAsStringAsync();
        _respostas.Add((resposta.StatusCode, texto.Length > 0 ? JsonNode.Parse(texto) : null, resposta));
    }

    /// <summary>O consumidor grava o que está no log, como o worker faz.</summary>
    private async Task Consumir()
    {
        var gravacao = new GravacaoDasMedicoes(_tabela, _metricas, new FakeTimeProvider(EventosDeTeste.Agora));
        await gravacao.Gravar([.. _fabrica.Log.Gravados.Select(e => e.Valor)], CancellationToken.None);
    }

    [Given("um lote com {int} eventos {string} válidos, com role {string}")]
    public void DadoUmLoteValido(int quantidade, string tipo, string role)
    {
        Assert.Equal("chamada.capturada", tipo);
        _lote = EventosDeTeste.Lote(quantidade, _ => Evento(role));
    }

    private static JsonObject Evento(string role = "CLIENT")
    {
        var evento = EventosDeTeste.Chamada();
        evento["role"] = role;
        return evento;
    }

    [Given("um lote com {int} eventos em que o terceiro traz o documento {string} em claro")]
    public void DadoDocumentoEmClaro(int quantidade, string documento)
    {
        _lote = EventosDeTeste.Lote(quantidade);
        _lote[2]!["path"] = $"/open-banking/customers/v2/personal/identifications/{documento}";
    }

    [Given("um lote com {int} eventos em que o segundo traz o corpo da resposta")]
    public void DadoCorpoDaResposta(int quantidade)
    {
        _lote = EventosDeTeste.Lote(quantidade);
        _lote[1]!["responseBody"] = new JsonObject { ["data"] = new JsonArray() };
    }

    [Given("um evento de timeout com statusCode {int}")]
    public void DadoTimeoutComStatus(int status)
    {
        var evento = EventosDeTeste.Chamada();
        evento["outcome"] = "timeout";
        evento["statusCode"] = status;
        _lote = [evento];
    }

    [Given("um evento {string} CLIENT com additionalInfo contendo consentId {string} e personType {string}")]
    public void DadoAdditionalInfo(string tipo, string consentimento, string pessoa)
    {
        Assert.Equal("chamada.capturada", tipo);
        var evento = EventosDeTeste.Chamada();
        evento["additionalInfo"] = new JsonObject { ["consentId"] = consentimento, ["personType"] = pessoa };
        _lote = [evento];
    }

    [Given("um lote com {int} eventos em que o segundo traz consentId no primeiro nível, fora do additionalInfo")]
    public void DadoConsentimentoForaDoObjeto(int quantidade)
    {
        _lote = EventosDeTeste.Lote(quantidade);
        _lote[1]!["consentId"] = EventosDeTeste.ConsentimentoAlfa;
    }

    [Given("um lote com {int} eventos em que o primeiro traz environment de outro ambiente")]
    public void DadoOutroAmbiente(int quantidade)
    {
        _lote = EventosDeTeste.Lote(quantidade);
        _lote[0]!["environment"] = "producao";
    }

    [Given("um lote com {int} eventos {string} com source {string}")]
    public void DadoLoteComSource(int quantidade, string tipo, string source)
    {
        Assert.Equal("chamada.capturada", tipo);
        _lote = EventosDeTeste.Lote(quantidade, _ =>
        {
            var evento = EventosDeTeste.Chamada();
            evento["source"] = source;
            return evento;
        });
    }

    [Given("que um lote de {int} eventos já foi aceito")]
    public async Task DadoLoteJaAceito(int quantidade)
    {
        _lote = EventosDeTeste.Lote(quantidade);
        await Enviar();
        Assert.Equal(HttpStatusCode.Accepted, Ultima.Status);
    }

    [Given("um lote cujo conteúdo, depois do gzip, é um objeto JSON e não um array")]
    public void DadoObjetoEmVezDeArray() => _conteudo = EventosDeTeste.Chamada().ToJsonString();

    [Given("que a biblioteca passou da cota de ingestão do minuto")]
    public async Task DadoCotaExcedida()
    {
        _lote = EventosDeTeste.Lote(1000);
        await Enviar();
        Assert.Equal(HttpStatusCode.Accepted, Ultima.Status);
        _lote = EventosDeTeste.Lote(10);
    }

    [Given("que o consumidor do Validador PCM está parado")]
    public static void DadoConsumidorParado()
    {
        // O host dos testes não roda tarefas de fundo: o consumidor só grava quando o passo o chama.
    }

    [When("a biblioteca de medição envia o lote ao ingestor")]
    [When("a biblioteca envia o lote")]
    [When("envia mais um lote")]
    public Task QuandoEnvia() => Enviar();

    [When("a biblioteca reenvia o mesmo lote, com os mesmos eventId")]
    public Task QuandoReenvia() => Enviar();

    [When("a biblioteca envia {int} lotes")]
    public async Task QuandoEnviaVariosLotes(int quantidade)
    {
        for (var i = 0; i < quantidade; i++)
        {
            _lote = EventosDeTeste.Lote(10);
            await Enviar();
        }
    }

    [Then("a resposta deve ser {int}")]
    public void EntaoAResposta(int status) => Assert.Equal(status, (int)Ultima.Status);

    [Then("a resposta deve ser {int} com {string}")]
    public void EntaoARespostaComCabecalho(int status, string cabecalho)
    {
        EntaoAResposta(status);
        Assert.True(Ultima.Resposta.Headers.Contains(cabecalho));
    }

    [Then("todos devem receber {int}")]
    public void EntaoTodosRecebem(int status) => Assert.All(_respostas, r => Assert.Equal(status, (int)r.Status));

    [Then("os {int} eventos devem estar no log")]
    public void EntaoNoLog(int quantidade) => Assert.Equal(quantidade, _fabrica.Log.Gravados.Count);

    [Then("os outros {int} eventos devem estar no log")]
    public void EntaoOsOutrosNoLog(int quantidade) => EntaoNoLog(quantidade);

    [Then("nenhum evento do lote deve estar no log")]
    public void EntaoNadaNoLog() => Assert.Empty(_fabrica.Log.Gravados);

    [Then("a lista rejected deve apontar só a posição {int}")]
    public void EntaoRecusaNaPosicao(int posicao)
    {
        var recusa = Assert.Single(Recusas);
        Assert.Equal(posicao - 1, recusa!["index"]!.GetValue<int>());
    }

    [Then("a lista rejected deve apontar o evento")]
    public void EntaoRecusaOEvento() => EntaoRecusaNaPosicao(1);

    [Then("o motivo deve dizer que o timeout de 15 segundos é 408 e que a falha sem status deixa o campo vazio")]
    public void EntaoMotivoDoTimeout()
    {
        var motivo = Recusas[0]!["reason"]!.GetValue<string>();
        Assert.Contains("timeout de 15 segundos é 408", motivo, StringComparison.Ordinal);
        Assert.Contains("falha sem status deixa statusCode vazio", motivo, StringComparison.Ordinal);
    }

    [Then("o motivo deve dizer que consentId vai dentro de additionalInfo")]
    public void EntaoMotivoDoConsentimento() => Assert.Equal("consentId vai dentro de additionalInfo", Recusas[0]!["reason"]!.GetValue<string>());

    [Then("o evento deve ser gravado com o additionalInfo como chegou")]
    public async Task EntaoAdditionalInfoComoChegou()
    {
        await Consumir();
        var linha = Assert.Single(_tabela.Linhas);
        Assert.Equal(_lote[0]!["additionalInfo"]!.ToJsonString(), linha["additional_info"]!.GetValue<string>());
    }

    [Then("o consentId deve ficar disponível para o pareamento")]
    public void EntaoConsentimentoDisponivel()
    {
        // A coluna consent_id é MATERIALIZED de additional_info (data-model.md); aqui, o que a alimenta está no texto gravado.
        var info = JsonNode.Parse(_tabela.Linhas[0]["additional_info"]!.GetValue<string>())!;
        Assert.Equal(_lote[0]!["additionalInfo"]!["consentId"]!.GetValue<string>(), info["consentId"]!.GetValue<string>());
    }

    [Then("os {int} eventos devem ser gravados com source {string}")]
    public async Task EntaoGravadosComSource(int quantidade, string source)
    {
        await Consumir();
        Assert.Equal(quantidade, _tabela.Linhas.Count(l => l["source"]!.GetValue<string>() == source));
    }

    [Then("nenhum deles deve entrar em conciliação, indicadores ou ocorrências")]
    public void EntaoForaDaConciliacao()
    {
        // Esta spec só grava a marca; as specs de desempenho e conciliação filtram source = carga (RN09, data-model.md).
        Assert.All(_tabela.Linhas, l => Assert.Equal("carga", l["source"]!.GetValue<string>()));
    }

    [Then("deve haver só {int} eventos gravados para esse lote")]
    public async Task EntaoSemDuplicata(int quantidade)
    {
        await Consumir();
        Assert.Equal(2 * quantidade, _fabrica.Log.Gravados.Count);
        Assert.Equal(quantidade, _tabela.Linhas.Count);
    }

    [Then("o atraso do consumidor deve aparecer na observabilidade")]
    public void EntaoAtrasoVisivel()
    {
        var medicao = new MedicaoDoAtraso(new AtrasoEmMemoria(_fabrica.Log, _tabela), _metricas, TimeProvider.System, NullLogger<MedicaoDoAtraso>.Instance);
        Assert.True(medicao.Medir());
        Assert.Equal(100, _metricas.Atraso);
    }

    private sealed class AtrasoEmMemoria(LogEmMemoria log, GravadorEmMemoria tabela) : IAtrasoDoConsumidor
    {
        public long? Medir() => log.Gravados.Count - tabela.Linhas.Count;
    }

    private sealed class Medidores : IMeterFactory
    {
        public Meter Create(MeterOptions options) => new(options);

        public void Dispose()
        {
        }
    }
}
