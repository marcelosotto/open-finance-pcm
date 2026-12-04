using Pcm.Ferramentas;
using Pcm.Ferramentas.Comandos;

namespace Pcm.Testes.Unidade.Ferramentas;

/// <summary>O portão pega cada falha (US4 da spec 001).</summary>
public sealed class FerramentasTests : IDisposable
{
    private readonly string _pasta = Directory.CreateTempSubdirectory("pcm-ferramentas-").FullName;

    public void Dispose() => Directory.Delete(_pasta, recursive: true);

    private string Arquivo(string nome, string texto)
    {
        var caminho = Path.Combine(_pasta, nome);
        File.WriteAllText(caminho, texto);
        return caminho;
    }

    [Fact]
    public void Termo_proibido_aponta_arquivo_e_linha_sem_repetir_o_termo()
    {
        var achados = VarrerAnonimato.Varrer(["Empresa Fictícia"], [("a.md", "linha um\nfala da empresa   fictícia aqui"), ("b.md", "empresafictícia junto não conta")]);
        Assert.Equal(["a.md:2"], achados);
    }

    [Fact]
    public async Task Varredura_por_lista_de_arquivos_falha_e_passa()
    {
        var termos = Arquivo("termos.txt", "# comentário\nproibido\n");
        Arquivo("com.txt", "um termo proibido aqui");
        Arquivo("sem.txt", "nada de mais");
        using var saida = new StringWriter();
        Assert.Equal(1, await Roteador.Executar(["anonimato", "varrer", "--termos", termos, "--raiz", _pasta, "--arquivos", "com.txt;sem.txt;falta.txt"], saida));
        Assert.Contains("FALHA termo proibido em com.txt:1", saida.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("um termo proibido", saida.ToString(), StringComparison.Ordinal);
        using var limpa = new StringWriter();
        Assert.Equal(0, await Roteador.Executar(["anonimato", "varrer", "--termos", termos, "--raiz", _pasta, "--arquivos", "sem.txt"], limpa));
    }

    [Fact]
    public async Task Varredura_sem_lista_ou_com_lista_vazia_falha()
    {
        using var saida = new StringWriter();
        Assert.Equal(1, await Roteador.Executar(["anonimato", "varrer", "--termos", Path.Combine(_pasta, "falta.txt")], saida));
        Assert.Equal(1, await Roteador.Executar(["anonimato", "varrer", "--termos", Arquivo("vazio.txt", "# só comentário\n")], saida));
    }

    private string Relatorio(string nome, string classe, int hits, string? ramos = null) => Arquivo(nome, $"""
        <coverage><sources><source>{_pasta}</source></sources><packages><package><classes>
        <class name="{classe}" filename="x.cs"><lines>
        <line number="1" hits="{hits}" {(ramos is null ? "" : $"condition-coverage=\"{ramos}\"")} />
        <line number="2" hits="1" />
        </lines></class></classes></package></packages></coverage>
        """);

    [Fact]
    public async Task Cobertura_abaixo_da_meta_falha()
    {
        var relatorio = Relatorio("dominio.cobertura.xml", "Pcm.Dominio.X", 0);
        using var saida = new StringWriter();
        Assert.Equal(1, await Roteador.Executar(["cobertura", "conferir", "--relatorios", relatorio, "--filtro-dominio", "Pcm.Dominio.*"], saida));
        Assert.Contains("FALHA domínio sem cobertura: Pcm.Dominio.X (x.cs:1)", saida.ToString(), StringComparison.Ordinal);
        Assert.Contains("FALHA total", saida.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Cobertura_completa_passa_e_ramo_parcial_falha()
    {
        using var saida = new StringWriter();
        Assert.Equal(0, await Roteador.Executar(["cobertura", "conferir", "--relatorios", Relatorio("ok.cobertura.xml", "Pcm.Dominio.X", 1, "100% (2/2)")], saida));
        Assert.Equal(1, await Roteador.Executar(["cobertura", "conferir", "--relatorios", Relatorio("ramo.cobertura.xml", "Pcm.Dominio.X", 1, "50% (1/2)"), "--total", "0"], saida));
        Assert.Equal(1, await Roteador.Executar(["cobertura", "conferir", "--relatorios", Path.Combine(_pasta, "nada", "*.xml")], saida));
        Assert.Equal(1, await Roteador.Executar(["cobertura", "conferir", "--relatorios", Path.Combine(_pasta, "falta.xml")], saida));
    }

    [Fact]
    public async Task Comando_desconhecido_mostra_a_ajuda()
    {
        using var saida = new StringWriter();
        Assert.Equal(2, await Roteador.Executar(["outro"], saida));
        Assert.Contains("anonimato varrer", saida.ToString(), StringComparison.Ordinal);
    }
}
