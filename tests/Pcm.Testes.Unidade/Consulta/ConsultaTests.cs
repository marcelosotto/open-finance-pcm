using Pcm.Dominio.Consulta;
using Pcm.Dominio.Participantes;

namespace Pcm.Testes.Unidade.Consulta;

public sealed class CriterioDaConsultaTests
{
    private static readonly DateTimeOffset De = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly Pseudonimo Hash = new(new string('A', 64), "v1");

    private static PedidoDeConsulta Pedido(
        IReadOnlyList<Pseudonimo>? documentos = null, IReadOnlyList<Pseudonimo>? contas = null, string? consentimento = null,
        string? fapi = null, DateTimeOffset? de = null, DateTimeOffset? ate = null, string? role = null, int? limite = null, string? cursor = null) =>
        new(documentos, contas, consentimento, fapi, de ?? De, ate ?? De.AddDays(7), role, limite, cursor);

    private static IReadOnlyList<string> Campos(PedidoDeConsulta pedido) =>
        [.. CriterioDaConsulta.Conferir(pedido).Erros.Select(e => e.Campo)];

    [Fact]
    public void Consulta_por_consentimento_usa_os_padroes()
    {
        var (criterio, erros) = CriterioDaConsulta.Conferir(Pedido(consentimento: EventosDeTeste.ConsentimentoAlfa));
        Assert.Empty(erros);
        Assert.Equal(TipoDeCriterio.ConsentId, criterio!.Tipo);
        Assert.Equal([EventosDeTeste.ConsentimentoAlfa], criterio.Valores);
        Assert.Equal(100, criterio.Limite);
        Assert.Null(criterio.Depois);
    }

    [Fact]
    public void Hashes_saem_em_minusculas_e_sem_repeticao()
    {
        var (criterio, _) = CriterioDaConsulta.Conferir(Pedido(documentos: [Hash, Hash], role: "CLIENT", limite: 500));
        Assert.Equal(TipoDeCriterio.DocumentHashes, criterio!.Tipo);
        Assert.Equal([new string('a', 64)], criterio.Valores);
        Assert.Equal("CLIENT", criterio.Role);
    }

    [Fact]
    public void Contas_e_fapi_viram_criterio()
    {
        Assert.Equal(TipoDeCriterio.AccountHashes, CriterioDaConsulta.Conferir(Pedido(contas: [Hash])).Criterio!.Tipo);
        var fapi = CriterioDaConsulta.Conferir(Pedido(fapi: "6F1C2D3E-0000-4000-8000-000000000001")).Criterio!;
        Assert.Equal(TipoDeCriterio.FapiInteractionId, fapi.Tipo);
        Assert.Equal(["6f1c2d3e-0000-4000-8000-000000000001"], fapi.Valores);
    }

    [Fact]
    public void Cursor_valido_vira_posicao()
    {
        var posicao = new PosicaoDoCursor(De, Guid.NewGuid());
        Assert.Equal(posicao, CriterioDaConsulta.Conferir(Pedido(consentimento: "c", cursor: Cursor.Criar(posicao))).Criterio!.Depois);
    }

    [Fact]
    public void Nenhum_criterio_e_dois_criterios_sao_recusados()
    {
        Assert.Equal(["criterio"], Campos(Pedido()));
        Assert.Equal(["criterio"], Campos(Pedido(consentimento: "c", fapi: Guid.NewGuid().ToString())));
    }

    [Fact]
    public void Valores_invalidos_sao_recusados_por_campo()
    {
        Assert.Equal(["documentHashes"], Campos(Pedido(documentos: [])).Where(c => c != "criterio"));
        Assert.Equal(["accountHashes"], Campos(Pedido(contas: [new Pseudonimo("abc", "v1")])));
        Assert.Equal(["accountHashes"], Campos(Pedido(contas: [new Pseudonimo(null!, "v1")])));
        Assert.Equal(["accountHashes"], Campos(Pedido(contas: [new Pseudonimo(new string('a', 64), "")])));
        Assert.Equal(["consentId"], Campos(Pedido(consentimento: "")));
        Assert.Equal(["fapiInteractionId"], Campos(Pedido(fapi: "x")));
        Assert.Equal(["role"], Campos(Pedido(consentimento: "c", role: "OUTRO")));
        Assert.Equal(["limite"], Campos(Pedido(consentimento: "c", limite: 501)));
        Assert.Equal(["limite"], Campos(Pedido(consentimento: "c", limite: 0)));
        Assert.Equal(["cursor"], Campos(Pedido(consentimento: "c", cursor: "%%%")));
    }

    [Fact]
    public void Janela_e_validada()
    {
        Assert.Equal(["de"], Campos(new PedidoDeConsulta(null, null, "c", null, null, De, null, null, null)));
        Assert.Equal(["de"], Campos(new PedidoDeConsulta(null, null, "c", null, De, null, null, null, null)));
        Assert.Equal(["ate"], Campos(Pedido(consentimento: "c", ate: De)));
        Assert.Equal(["ate"], Campos(Pedido(consentimento: "c", ate: De.AddDays(91))));
        Assert.Empty(Campos(Pedido(consentimento: "c", ate: De.AddDays(90))));
    }

    [Fact]
    public void Pedido_nulo_e_recusado() => Assert.Throws<ArgumentNullException>(() => CriterioDaConsulta.Conferir(null!));
}

public sealed class CursorEPrefixoTests
{
    [Fact]
    public void Cursor_vai_e_volta()
    {
        var posicao = new PosicaoDoCursor(new DateTimeOffset(2026, 12, 4, 10, 0, 0, 123, TimeSpan.Zero), Guid.NewGuid());
        var texto = Cursor.Criar(posicao);
        Assert.DoesNotContain('=', texto);
        Assert.Equal(posicao, Cursor.Ler(texto));
    }

    [Theory]
    [InlineData("%%%")]
    [InlineData("YWJj")]
    [InlineData("eHx5")]
    [InlineData("MTIzfHg")]
    [InlineData("OTk5OTk5OTk5OTk5OTk5OTk5fDZmMWMyZDNlLTAwMDAtNDAwMC04MDAwLTAwMDAwMDAwMDAwMQ")]
    public void Cursor_invalido_e_nulo(string texto) => Assert.Null(Cursor.Ler(texto));

    [Fact]
    public void Prefixo_tem_oito_caracteres()
    {
        Assert.Equal("abcdef01", PrefixoDoHash.De("abcdef0123456789"));
        Assert.Equal("abc", PrefixoDoHash.De("abc"));
        Assert.Null(PrefixoDoHash.De(""));
        Assert.Null(PrefixoDoHash.De(null));
    }

    [Fact]
    public void Argumentos_nulos_sao_recusados()
    {
        Assert.Throws<ArgumentNullException>(() => Cursor.Criar(null!));
        Assert.Throws<ArgumentNullException>(() => Cursor.Ler(null!));
    }
}

public sealed class ParticipanteTests
{
    [Fact]
    public void Transmissora_do_Coletor_e_instituicao_da_configuracao()
    {
        var id = Guid.NewGuid();
        var agora = EventosDeTeste.Agora;
        var alfa = Participante.DoColetor(id, "Banco Alfa", agora);
        Assert.Equal([PapeisDoParticipante.Transmissora], alfa.Papeis);
        Assert.Equal(OrigensDoParticipante.Coletor, alfa.Origem);
        var a = Participante.DaConfiguracao(id, "Instituição A", agora);
        Assert.Equal([PapeisDoParticipante.Receptora], a.Papeis);
        Assert.Equal(OrigensDoParticipante.Configuracao, a.Origem);
    }
}
