using Microsoft.Extensions.Time.Testing;
using Pcm.Dominio.Ingestao;

namespace Pcm.Testes.Unidade.Ingestao;

public sealed class DetectorDeDocumentoTests
{
    [Theory]
    [InlineData("cpf 123.456.789-09")]
    [InlineData("11.222.333/0001-81")]
    [InlineData("x52998224725y")]
    [InlineData("11222333000181")]
    [InlineData("11222333000505")]
    public void Documento_e_encontrado(string texto) => Assert.True(DetectorDeDocumento.TemDocumento(texto));

    [Theory]
    [InlineData("12345678900")]
    [InlineData("11111111111")]
    [InlineData("11222333000100")]
    [InlineData("00000000000000")]
    [InlineData("123456789012")]
    [InlineData("bbbbbbbb-0000-4000-8000-00000000000b")]
    [InlineData("a52998224725")]
    [InlineData("urn:bancoalfa:C1DD33123")]
    public void Numero_que_nao_e_documento_passa(string texto) => Assert.False(DetectorDeDocumento.TemDocumento(texto));
}

public sealed class LimiteDeTaxaTests
{
    [Fact]
    public void Lote_dentro_da_rajada_passa_e_o_seguinte_espera()
    {
        var tempo = new FakeTimeProvider();
        var taxa = new LimiteDeTaxa(10, 20, tempo);
        Assert.Null(taxa.Consumir("coletor", 20));
        Assert.Equal(1, taxa.Consumir("coletor", 5));
        tempo.Advance(TimeSpan.FromSeconds(1));
        Assert.Null(taxa.Consumir("coletor", 5));
    }

    [Fact]
    public void Lote_maior_que_a_rajada_passa_com_o_balde_cheio()
    {
        var taxa = new LimiteDeTaxa(10, 20, new FakeTimeProvider());
        Assert.Null(taxa.Consumir("coletor", 100));
        Assert.Equal(2, taxa.Consumir("coletor", 20));
    }

    [Fact]
    public void Configuracao_invalida_e_recusada()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new LimiteDeTaxa(0, 1, new FakeTimeProvider()));
        Assert.Throws<ArgumentOutOfRangeException>(() => new LimiteDeTaxa(10, 5, new FakeTimeProvider()));
    }
}
