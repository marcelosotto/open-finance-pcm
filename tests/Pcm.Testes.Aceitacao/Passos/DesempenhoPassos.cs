using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Pcm.Dominio.Desempenho;
using Reqnroll;

namespace Pcm.Testes.Aceitacao.Passos;

/// <summary>
/// Passos de desempenho-das-transmissoras.feature (spec 002). As contas por chamada passam pela API real com o
/// desempenho calculado na memória pelas regras do domínio; as de dia e de mês já agregados vão direto ao domínio.
/// </summary>
[Binding]
public sealed class DesempenhoPassos : IDisposable
{
    private static readonly DateOnly Hoje = DateOnly.FromDateTime(EventosDeTeste.Agora.UtcDateTime);
    private readonly List<ChamadaMedida> _chamadas = [];
    private readonly List<JsonObject> _linhasDaConsulta = [];
    private FabricaDoPcm? _fabrica;
    private DateTimeOffset _agora = EventosDeTeste.Agora;
    private string _metodo = "GET";
    private string _endpoint = "";
    private string _classe = "";
    private Guid _banco = Guid.Parse(EventosDeTeste.BancoAlfa);
    private JsonObject? _resposta;
    private DiaDeDesempenho? _dia;
    private EndpointDoMes? _mes;
    private SituacaoDoTempo _situacao;
    private long _posicao;

    public void Dispose() => _fabrica?.Dispose();

    private ChamadaMedida Chamada(DateTimeOffset quando, int? status, string outcome = "response", long tempo = 300, string source = "coleta", string erro = "", string? fapi = null) =>
        new(_banco, _endpoint, _metodo, "v2", _classe, quando, status, outcome, tempo, source, ErrorCode: erro, Fapi: fapi);

    private void Adicionar(int quantidade, DateTimeOffset quando, int? status, string outcome = "response", string source = "coleta") =>
        _chamadas.AddRange(Enumerable.Range(0, quantidade).Select(_ => Chamada(quando, status, outcome, source: source)));

    private async Task<JsonObject> Obter(string caminho)
    {
        if (_fabrica is null)
        {
            _fabrica = new FabricaDoPcm("api", agora: _agora);
            _fabrica.Desempenho.Chamadas.AddRange(_chamadas);
            _fabrica.Leitura.Linhas.AddRange(_linhasDaConsulta);
        }

        using var cliente = _fabrica.CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", EventosDeTeste.Token);
        var resposta = await cliente.GetAsync(new Uri(caminho, UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        return (await resposta.Content.ReadFromJsonAsync<JsonObject>())!;
    }

    private string Grupo => $"transmissora={_banco}&endpoint={Uri.EscapeDataString(_endpoint)}&metodo={_metodo}&versao=v2";

    private Task<JsonObject> DiaDeHoje() => Obter($"/api/v1/desempenho/dias?mes=2026-12&{Grupo}");

    private static DateTimeOffset Hora(string hora) =>
        new(Hoje.ToDateTime(TimeOnly.ParseExact(hora, "HH:mm", CultureInfo.InvariantCulture)), TimeSpan.Zero);

    private static long Numero(string texto) => long.Parse(texto.Replace(".", "", StringComparison.Ordinal), CultureInfo.InvariantCulture);

    [Given("o endpoint {string} de classe de frequência {string}")]
    public void DadoOEndpoint(string endpoint, string classe)
    {
        var partes = endpoint.Split(' ', 2);
        (_metodo, _endpoint, _classe) = (partes[0], partes[1], classe);
    }

    [Given("o Banco Alfa como transmissora com o serverOrgId {string}")]
    public void DadoOBanco(string id) => _banco = Guid.Parse(id);

    [Given(@"^(\d+) chamadas medidas ao Banco Alfa com source ""(\w+)"", (\d+) com source ""(\w+)"" e (\d+) com source ""(\w+)""$")]
    public void DadoChamadasPorSource(int a, string fa, int b, string fb, int c, string fc)
    {
        Adicionar(a, EventosDeTeste.Agora, 200, source: fa);
        Adicionar(b, EventosDeTeste.Agora, 200, source: fb);
        Adicionar(c, EventosDeTeste.Agora, 200, source: fc);
    }

    [When("o desempenho do dia é calculado")]
    public async Task QuandoODiaECalculado() => _resposta = await Obter("/api/v1/desempenho/transmissoras?mes=2026-12");

    [Then("o Banco Alfa deve ter {int} chamadas no dia")]
    public void EntaoChamadasNoDia(int chamadas) =>
        Assert.Equal(chamadas, _resposta!["itens"]!.AsArray().Single(i => i!["organisationId"]!.GetValue<string>() == _banco.ToString())!["chamadas"]!.GetValue<long>());

    [Given(@"^que no minuto (\d\d:\d\d) o Banco Alfa teve (\d+) chamadas 200, (\d+) chamadas 500 e (\d+) chamada 408$")]
    public void DadoMinutoComErros(string minuto, int ok, int erro500, int erro408)
    {
        Adicionar(ok, Hora(minuto), 200);
        Adicionar(erro500, Hora(minuto), 500);
        Adicionar(erro408, Hora(minuto), 408, "timeout");
    }

    [Given(@"^(\d+) chamadas 404 no mesmo minuto$")]
    public void DadoRecusas(int quantidade) => Adicionar(quantidade, _chamadas[^1].Timestamp, 404);

    [Given(@"^que no minuto (\d\d:\d\d) o Banco Alfa teve (\d+) chamadas 200 e 1 chamada com outcome ""([\w-]+)"" e sem statusCode$")]
    public void DadoFalhaDeConexao(string minuto, int ok, string outcome)
    {
        Adicionar(ok, Hora(minuto), 200);
        Adicionar(1, Hora(minuto), null, outcome);
    }

    [Given(@"^que no minuto (\d\d:\d\d) o Banco Alfa teve (\d+) chamadas 200 e (\d+) chamadas (\d+)$")]
    public void DadoLimites(string minuto, int ok, int quantidade, int status)
    {
        Adicionar(ok, Hora(minuto), 200);
        Adicionar(quantidade, Hora(minuto), status);
    }

    [Given(@"^(\d+) chamadas 200 e 1 chamada com outcome ""([\w-]+)"" ao Banco Alfa no mesmo minuto$")]
    public void DadoCancelada(int ok, string outcome)
    {
        Adicionar(ok, EventosDeTeste.Agora, 200);
        Adicionar(1, EventosDeTeste.Agora, null, outcome);
    }

    [When("a disponibilidade do minuto é calculada")]
    [When("o desempenho do minuto é calculado")]
    public async Task QuandoOMinutoECalculado()
    {
        var hora = _chamadas[^1].Timestamp.UtcDateTime.Hour;
        var horas = await Obter($"/api/v1/desempenho/horas?dia={Hoje:yyyy-MM-dd}&{Grupo}");
        _resposta = new JsonObject
        {
            ["hora"] = horas["itens"]![hora]!.DeepClone(),
            ["dia"] = (await DiaDeHoje())["itens"]![0]!.DeepClone(),
        };
    }

    [Then(@"^ela deve ser (\d+) dividido por (\d+)$")]
    public void EntaoDisponibilidadeFracao(int a, int b) => Assert.Equal((double)a / b, _resposta!["hora"]!["disponibilidade"]!.GetValue<double>(), 10);

    [Then(@"^ela deve ser (\d+)%$")]
    [Then(@"^a disponibilidade deve ser (\d+)%$")]
    public void EntaoDisponibilidadePercentual(int percentual) => Assert.Equal(percentual / 100.0, _resposta!["hora"]!["disponibilidade"]!.GetValue<double>(), 10);

    [Then(@"^as (\d+) chamadas 404 devem aparecer como recusas$")]
    public void EntaoRecusas(int quantidade) => Assert.Equal(quantidade, _resposta!["dia"]!["recusas"]!.GetValue<long>());

    [Then(@"^o quadro de limites deve mostrar (\d+) chamadas (\d+)$")]
    public void EntaoLimites(int quantidade, string status) => Assert.Equal(quantidade, _resposta!["dia"]!["limites"]![status]!.GetValue<long>());

    [Then(@"^o minuto deve ter (\d+) chamadas válidas$")]
    public void EntaoValidas(int quantidade) =>
        Assert.Equal(quantidade, _resposta!["dia"]!["sucessos"]!.GetValue<long>() + _resposta["dia"]!["erros"]!.GetValue<long>());

    [Given(@"^que a média das disponibilidades por minuto do Banco Alfa ontem foi ([\d,]+)%$")]
    public void DadoDisponibilidadeDeOntem(string valor)
    {
        var disponibilidade = double.Parse(valor, CultureInfo.GetCultureInfo("pt-BR")) / 100;
        _dia = new DiaDeDesempenho(Hoje.AddDays(-1), Totais.Vazio with { Disponibilidade = disponibilidade, MinutosComValor = 1440 }, 300, 1, _classe);
    }

    [When("o dia fecha")]
    public void QuandoODiaFecha()
    {
        if (_dia is null)
        {
            _situacao = Situacao.DoDia(_posicao, Sla.DaClasse(_classe));
        }
    }

    [Then(@"^o dia deve ficar ""não conforme"" na disponibilidade$")]
    public void EntaoDisponibilidadeNaoConforme() => Assert.False(_dia!.DisponibilidadeConforme);

    [Then(@"^o dia deve apontar a (VAL-\d+)$")]
    public void EntaoODiaAponta(string validacao) => Assert.Contains(validacao, _dia!.Validacoes);

    [Given(@"^([\d.]+) chamadas 200 ao endpoint no dia$")]
    public void DadoChamadasNoDia(string quantidade)
    {
        var n = Numero(quantidade);
        var aleatorio = new Random(42);
        for (var i = 1; i <= n; i++)
        {
            _chamadas.Add(Chamada(EventosDeTeste.Agora.AddSeconds(-aleatorio.Next(0, 3600)), 200, tempo: i));
        }
    }

    [When("o P95 do dia é calculado")]
    public async Task QuandoOP95() => _resposta = (await DiaDeHoje())["itens"]![0]!.AsObject();

    [Then(@"^o P95 deve ser o tempo na posição ([\d.]+) dos tempos em ordem crescente$")]
    public void EntaoP95NaPosicao(string posicao)
    {
        Assert.Equal(Numero(posicao), Percentil.PosicaoDoP95(_resposta!["chamadasDoP95"]!.GetValue<long>()));
        Assert.Equal(Numero(posicao), _resposta["p95"]!.GetValue<long>());
    }

    [Given(@"^que o P95 do endpoint no dia foi (\d+) ms$")]
    public void DadoP95(long p95) => _posicao = p95;

    [Then(@"^o dia deve ficar ""([^""]+)""$")]
    public void EntaoODiaFica(string situacao) => Assert.Equal(situacao, situacao switch
    {
        "conforme" => _situacao == SituacaoDoTempo.Conforme ? situacao : "",
        "dentro da tolerância" => _situacao == SituacaoDoTempo.DentroDaTolerancia ? situacao : "",
        _ => _situacao == SituacaoDoTempo.NaoConforme ? situacao : "",
    });

    private void Mes(int conformes, int tolerancia, int naoConformes, bool aberto)
    {
        var sla = Sla.DaClasse(_classe)!.Value;
        var tempos = Enumerable.Repeat((long)sla, conformes).Concat(Enumerable.Repeat((long)(sla * 1.1), tolerancia)).Concat(Enumerable.Repeat((long)(sla * 2), naoConformes));
        var dias = tempos.Select((p, i) => new DiaDeDesempenho(new DateOnly(2026, 12, 1).AddDays(i), Totais.Vazio, p, 10, _classe)).ToList();
        _mes = new EndpointDoMes(_endpoint, _metodo, "v2", dias, aberto);
    }

    [Given(@"^um mês com (\d+) dias de chamadas ao endpoint$")]
    public static void DadoUmMes(int dias) => Assert.InRange(dias, 28, 31);

    [Given(@"^(\d+) dias conformes e (\d+) dias dentro da tolerância$")]
    public void DadoDiasDoMes(int conformes, int tolerancia) => Mes(conformes, tolerancia, 0, aberto: false);

    [Given(@"^(\d+) dias conformes, (\d+) dentro da tolerância e (\d+) não conforme$")]
    public void DadoDiasComNaoConforme(int conformes, int tolerancia, int naoConformes) => Mes(conformes, tolerancia, naoConformes, aberto: false);

    [Given(@"^que até o dia (\d+) o endpoint teve (\d+) dias conformes e (\d+) dentro da tolerância$")]
    public void DadoMesAberto(int dia, int conformes, int tolerancia)
    {
        Assert.Equal(dia, conformes + tolerancia);
        Mes(conformes, tolerancia, 0, aberto: true);
    }

    [When("o mês fecha")]
    public void QuandoOMesFecha() => Assert.NotNull(_mes);

    [When(@"^o dia (\d+) fecha$")]
    public void QuandoODiaDoMesFecha(int dia) => Assert.Equal(dia, _mes!.Dias.Count);

    [Then(@"^o endpoint deve ficar ""(conforme|não conforme)"" no mês$")]
    public void EntaoOMes(string situacao) => Assert.Equal(situacao == "conforme", _mes!.Conforme);

    [Then("o endpoint deve ficar em risco no mês e apontar a VAL-66")]
    public void EntaoEmRisco()
    {
        Assert.True(_mes!.EmRisco);
        Assert.Equal([Validacoes.MesEmRisco], _mes.Validacoes);
    }

    [Given("chamadas medidas hoje ao Banco Alfa")]
    public void DadoChamadasDeHoje() => Adicionar(3, EventosDeTeste.Agora, 200);

    [When("a tela de desempenho é aberta")]
    public async Task QuandoATelaEAberta() => _resposta = await Obter("/api/v1/desempenho/transmissoras?mes=2026-12");

    [Then(@"^os números de hoje devem vir com situação ""(\w+)""$")]
    public async Task EntaoProvisorio(string situacao)
    {
        Assert.Equal(situacao, _resposta!["situacao"]!.GetValue<string>());
        Assert.Equal(situacao, (await DiaDeHoje())["itens"]![0]!["situacao"]!.GetValue<string>());
    }

    [When("o desempenho do Banco Alfa é consultado")]
    public async Task QuandoOBancoEConsultado()
    {
        Adicionar(5, EventosDeTeste.Agora, 200);
        _resposta = await Obter("/api/v1/desempenho/transmissoras?mes=2026-12");
    }

    [Then("cada número deve indicar que é pela medição da instituição")]
    public async Task EntaoBase()
    {
        Assert.Equal("medicao-da-instituicao", _resposta!["base"]!.GetValue<string>());
        Assert.Equal("medicao-da-instituicao", (await DiaDeHoje())["base"]!.GetValue<string>());
    }

    [Then("deve trazer a quantidade de chamadas em que se baseia")]
    public void EntaoQuantidade() => Assert.Equal(5, _resposta!["itens"]![0]!["chamadas"]!.GetValue<long>());

    [Given(@"^que o Banco Alfa respondeu (\d+) com errorCodes ""(\w+)"" entre (\d\d:\d\d) e (\d\d:\d\d) de hoje$")]
    public void DadoErrosEntre(int status, string codigo, string de, string ate)
    {
        for (var quando = Hora(de); quando <= Hora(ate); quando = quando.AddMinutes(5))
        {
            _chamadas.Add(Chamada(quando, status, erro: codigo));
        }
    }

    [Given(@"^agora são (\d\d:\d\d)$")]
    public void DadoAgora(string hora) => _agora = Hora(hora);

    [When("os erros da última hora do Banco Alfa são consultados")]
    public async Task QuandoOsErros()
    {
        var de = Uri.EscapeDataString(EventosDeTeste.Texto(_agora.AddHours(-1)));
        var ate = Uri.EscapeDataString(EventosDeTeste.Texto(_agora));
        _resposta = await Obter($"/api/v1/desempenho/erros?de={de}&ate={ate}&transmissora={_banco}");
    }

    [Then(@"^o erro (\d+) ""(\w+)"" deve vir com primeira ocorrência (\d\d:\d\d) e última (\d\d:\d\d)$")]
    public void EntaoOErro(int status, string codigo, string primeira, string ultima)
    {
        var erro = Assert.Single(_resposta!["itens"]!.AsArray())!;
        Assert.Equal(status, erro["statusCode"]!.GetValue<int>());
        Assert.Equal(codigo, erro["errorCode"]!.GetValue<string>());
        Assert.Equal("erro", erro["tipo"]!.GetValue<string>());
        Assert.Equal(EventosDeTeste.Texto(Hora(primeira)), erro["primeiraEm"]!.GetValue<string>());
        Assert.Equal(EventosDeTeste.Texto(Hora(ultima)), erro["ultimaEm"]!.GetValue<string>());
    }

    [Then(@"^não deve estar ""ainda acontecendo""$")]
    public void EntaoNaoAcontecendo() => Assert.False(_resposta!["itens"]![0]!["aindaAcontecendo"]!.GetValue<bool>());

    [Given(@"^um dia não conforme com (\d+) chamadas ao endpoint$")]
    public void DadoDiaLento(int quantidade)
    {
        for (var i = 1; i <= quantidade; i++)
        {
            _chamadas.Add(Chamada(EventosDeTeste.Agora.AddSeconds(-i), 200, tempo: 1_000 + (i * 10)));
        }
    }

    [When("as evidências do dia são pedidas com lentas")]
    public async Task QuandoAsEvidencias()
    {
        var dia = (await DiaDeHoje())["itens"]![0]!;
        Assert.Equal("nao-conforme", dia["situacaoDoTempo"]!.GetValue<string>());
        _resposta = await Obter($"/api/v1/desempenho/evidencias?dia={Hoje:yyyy-MM-dd}&{Grupo}&lentas=true");
    }

    [Then(@"^devem vir as (\d+) chamadas mais lentas, com o fapiInteractionId de cada uma$")]
    public void EntaoAsLentas(int quantidade)
    {
        var esperadas = _chamadas.OrderByDescending(c => c.ProcessTimespan).Take(quantidade).Select(c => c.FapiInteractionId);
        Assert.Equal(esperadas, _resposta!["itens"]!.AsArray().Select(i => i!["fapiInteractionId"]!.GetValue<string>()));
    }

    [Given(@"^a chamada ""([\w-]+)"" medida ao Banco Alfa com (\d+) depois de ([\d.]+) ms$")]
    public void DadoAChamada(string fapi, int status, string tempo) =>
        _linhasDaConsulta.Add(Chamada(EventosDeTeste.Agora, status, "timeout", Numero(tempo), fapi: fapi).LinhaDaConsulta());

    [When("a chamada é consultada pelo fapiInteractionId")]
    public async Task QuandoAChamada() => _resposta = await Obter($"/api/v1/chamadas/{_linhasDaConsulta[0]["fapi_interaction_id"]}");

    [Then(@"^deve vir a medição com statusCode (\d+), outcome ""(\w+)"", processTimespan (\d+) e attempt$")]
    public void EntaoAMedicao(int status, string outcome, long tempo)
    {
        var medicao = Assert.Single(_resposta!["medicoes"]!.AsArray())!;
        Assert.Equal(status, medicao["statusCode"]!.GetValue<long>());
        Assert.Equal(outcome, medicao["outcome"]!.GetValue<string>());
        Assert.Equal(tempo, medicao["processTimespan"]!.GetValue<long>());
        Assert.Equal(1, medicao["attempt"]!.GetValue<long>());
    }
}
