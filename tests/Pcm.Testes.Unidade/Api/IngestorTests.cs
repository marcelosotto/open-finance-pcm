using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;

namespace Pcm.Testes.Unidade.Api;

/// <summary>Os códigos do ingestor (contracts/ingestao.md da spec 001), com o log em memória.</summary>
public sealed class IngestorTests : IDisposable
{
    private readonly FabricaDoPcm _fabrica = new("ingestor", new Dictionary<string, string>
    {
        ["Pcm:Ingestor:EventosPorSegundo"] = "100",
        ["Pcm:Ingestor:Rajada"] = "100",
        ["Pcm:Ingestor:Produtores:coletor"] = EventosDeTeste.Token,
        ["Pcm:Ingestor:Produtores:outro"] = "token-do-outro",
        ["Pcm:Ingestor:Fluxos:outro:0"] = "reporte.lote",
    });

    public void Dispose() => _fabrica.Dispose();

    private async Task<(HttpStatusCode Status, JsonNode? Corpo, HttpResponseMessage Resposta)> Enviar(HttpRequestMessage pedido)
    {
        using var cliente = _fabrica.CreateClient();
        var resposta = await cliente.SendAsync(pedido, TestContext.Current.CancellationToken);
        var texto = await resposta.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        return (resposta.StatusCode, texto.Length > 0 ? JsonNode.Parse(texto) : null, resposta);
    }

    [Fact]
    public async Task Lote_valido_recebe_202_com_lista_vazia_e_vai_ao_log_com_a_chegada()
    {
        var (status, corpo, _) = await Enviar(EventosDeTeste.Envio(EventosDeTeste.Lote(3).ToJsonString()));
        Assert.Equal(HttpStatusCode.Accepted, status);
        Assert.Empty(corpo!["rejected"]!.AsArray());
        Assert.Equal(3, _fabrica.Log.Gravados.Count);
        Assert.Equal(EventosDeTeste.BancoAlfa, _fabrica.Log.Gravados.First().Chave);
        Assert.NotNull(_fabrica.Log.Eventos()[0]["receivedAt"]);
    }

    [Fact]
    public async Task Recusa_aponta_a_posicao_a_partir_de_zero()
    {
        var lote = EventosDeTeste.Lote(3);
        lote[2]!["consentId"] = "x";
        var (status, corpo, _) = await Enviar(EventosDeTeste.Envio(lote.ToJsonString()));
        Assert.Equal(HttpStatusCode.Accepted, status);
        var recusa = Assert.Single(corpo!["rejected"]!.AsArray());
        Assert.Equal(2, recusa!["index"]!.GetValue<int>());
        Assert.Equal(2, _fabrica.Log.Gravados.Count);
    }

    [Fact]
    public async Task Lote_todo_recusado_nao_grava_nada()
    {
        var (status, corpo, _) = await Enviar(EventosDeTeste.Envio("[1]"));
        Assert.Equal(HttpStatusCode.Accepted, status);
        Assert.Single(corpo!["rejected"]!.AsArray());
        Assert.Empty(_fabrica.Log.Gravados);
    }

    [Theory]
    [InlineData("{\"a\":1}")]
    [InlineData("[]")]
    [InlineData("não é json")]
    public async Task Lote_que_nao_e_array_recebe_400(string json)
    {
        var (status, corpo, _) = await Enviar(EventosDeTeste.Envio(json));
        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Equal("urn:pcm:lote-invalido", corpo!["type"]!.GetValue<string>());
        Assert.Empty(_fabrica.Log.Gravados);
    }

    [Fact]
    public async Task Gzip_corrompido_recebe_400()
    {
        var pedido = EventosDeTeste.Envio("[]");
        pedido.Content = new ByteArrayContent([1, 2, 3]);
        pedido.Content.Headers.ContentEncoding.Add("gzip");
        Assert.Equal(HttpStatusCode.BadRequest, (await Enviar(pedido)).Status);
    }

    [Fact]
    public async Task Lote_sem_gzip_tambem_e_lido()
    {
        var pedido = EventosDeTeste.Envio("[]");
        pedido.Content = new StringContent(EventosDeTeste.Lote(1).ToJsonString(), Encoding.UTF8, "application/json");
        Assert.Equal(HttpStatusCode.Accepted, (await Enviar(pedido)).Status);
    }

    [Fact]
    public async Task Sem_credencial_recebe_401() =>
        Assert.Equal(HttpStatusCode.Unauthorized, (await Enviar(EventosDeTeste.Envio("[]", token: null))).Status);

    [Fact]
    public async Task Fluxo_desconhecido_recebe_404() =>
        Assert.Equal(HttpStatusCode.NotFound, (await Enviar(EventosDeTeste.Envio("[]", fluxo: "outro.fluxo"))).Status);

    [Fact]
    public async Task Produtor_sem_o_fluxo_recebe_403() =>
        Assert.Equal(HttpStatusCode.Forbidden, (await Enviar(EventosDeTeste.Envio("[]", token: "token-do-outro"))).Status);

    [Fact]
    public async Task Lote_acima_de_5000_eventos_recebe_413()
    {
        var json = "[" + string.Join(',', Enumerable.Repeat("{}", 5_001)) + "]";
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, (await Enviar(EventosDeTeste.Envio(json))).Status);
    }

    [Fact]
    public async Task Lote_acima_de_5_MB_recebe_413()
    {
        var json = "[\"" + new string('x', 5 * 1024 * 1024 + 10) + "\"]";
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, (await Enviar(EventosDeTeste.Envio(json))).Status);
    }

    [Fact]
    public async Task Acima_da_cota_recebe_429_com_Retry_After()
    {
        Assert.Equal(HttpStatusCode.Accepted, (await Enviar(EventosDeTeste.Envio(EventosDeTeste.Lote(100).ToJsonString()))).Status);
        var (status, _, resposta) = await Enviar(EventosDeTeste.Envio(EventosDeTeste.Lote(10).ToJsonString()));
        Assert.Equal(HttpStatusCode.TooManyRequests, status);
        Assert.NotNull(resposta.Headers.RetryAfter);
    }

    [Fact]
    public async Task Log_fora_do_ar_recebe_503()
    {
        _fabrica.Log.ForaDoAr = true;
        var (status, _, resposta) = await Enviar(EventosDeTeste.Envio(EventosDeTeste.Lote(1).ToJsonString()));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, status);
        Assert.Equal(TimeSpan.FromSeconds(5), resposta.Headers.RetryAfter!.Delta);
    }

    [Fact]
    public async Task Problema_devolve_o_correlationId()
    {
        var pedido = EventosDeTeste.Envio("[]", token: null);
        pedido.Headers.Add("X-Correlation-Id", "c-1");
        var (_, corpo, _) = await Enviar(pedido);
        Assert.Equal("c-1", corpo!["correlationId"]!.GetValue<string>());
    }

    [Fact]
    public async Task Saude_vivo_responde()
    {
        using var cliente = _fabrica.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await cliente.GetAsync(new Uri("/saude/vivo", UriKind.Relative), TestContext.Current.CancellationToken)).StatusCode);
    }

    [Fact]
    public async Task Credencial_errada_recebe_401()
    {
        var pedido = EventosDeTeste.Envio("[]");
        pedido.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "errado");
        Assert.Equal(HttpStatusCode.Unauthorized, (await Enviar(pedido)).Status);
    }
}
