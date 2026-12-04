using Pcm.Dominio.Desempenho;

namespace Pcm.Testes.Unidade.Desempenho;

public sealed class ClassificacaoTests
{
    [Theory]
    [InlineData(200, "response", true, ClasseDaChamada.Sucesso)]
    [InlineData(202, "response", true, ClasseDaChamada.Sucesso)]
    [InlineData(200, "response", false, ClasseDaChamada.Excluida)]
    [InlineData(408, "timeout", true, ClasseDaChamada.Erro)]
    [InlineData(422, "response", true, ClasseDaChamada.Erro)]
    [InlineData(500, "response", true, ClasseDaChamada.Erro)]
    [InlineData(504, "response", true, ClasseDaChamada.Erro)]
    [InlineData(529, "response", true, ClasseDaChamada.Limite)]
    [InlineData(429, "response", false, ClasseDaChamada.Limite)]
    [InlineData(423, "response", true, ClasseDaChamada.Limite)]
    [InlineData(404, "response", true, ClasseDaChamada.Recusa)]
    [InlineData(301, "response", true, ClasseDaChamada.Recusa)]
    [InlineData(null, "connection-failure", true, ClasseDaChamada.Erro)]
    [InlineData(null, "timeout", true, ClasseDaChamada.Excluida)]
    [InlineData(200, "cancelled-before-send", true, ClasseDaChamada.Excluida)]
    public void Classifica_pela_regra_oficial(int? status, string outcome, bool tempoValido, ClasseDaChamada classe) =>
        Assert.Equal(classe, Classificacao.Classificar(status, outcome, tempoValido));

    [Theory]
    [InlineData("CLIENT", "coleta", true)]
    [InlineData("CLIENT", "trafego", true)]
    [InlineData("CLIENT", "carga", false)]
    [InlineData("SERVER", "coleta", false)]
    public void Recorte_so_CLIENT_de_trafego_e_coleta(string role, string source, bool entra) =>
        Assert.Equal(entra, Classificacao.EntraNoDesempenho(role, source));

    [Theory]
    [InlineData("v2", "v2")]
    [InlineData("2.4.0", "v2")]
    [InlineData("V10.1", "v10")]
    [InlineData("", "")]
    [InlineData(null, "")]
    [InlineData("beta", "")]
    public void Versao_major(string? versao, string esperada) => Assert.Equal(esperada, Classificacao.VersaoMajor(versao));

    [Fact]
    public void Expressoes_sql_usam_as_mesmas_constantes()
    {
        Assert.Equal("role = 'CLIENT' AND source IN ('trafego', 'coleta')", Classificacao.CondicaoSqlDoRecorte);
        Assert.Contains("extract(ifNull(api_version, ''), '[0-9]+')", Classificacao.ExpressaoSqlDaVersao("api_version"), StringComparison.Ordinal);
        Assert.Equal("intDiv(19 * n + 10, 20)", Percentil.ExpressaoSqlDaPosicao("n"));
    }
}

public sealed class PercentilESlaTests
{
    [Theory]
    [InlineData(10_555, 10_027)]
    [InlineData(30, 29)]
    [InlineData(10, 10)]
    [InlineData(1, 1)]
    [InlineData(20, 19)]
    public void Posicao_do_p95_arredonda_o_meio_para_cima(long n, long posicao) => Assert.Equal(posicao, Percentil.PosicaoDoP95(n));

    [Fact]
    public void P95_de_uma_lista()
    {
        Assert.Equal(19, Percentil.P95(Enumerable.Range(1, 20).Select(i => (long)i).Reverse()));
        Assert.Null(Percentil.P95([]));
        Assert.Throws<ArgumentOutOfRangeException>(() => Percentil.PosicaoDoP95(0));
    }

    [Theory]
    [InlineData("alta", 1_500)]
    [InlineData("media-alta", 1_500)]
    [InlineData("media", 2_000)]
    [InlineData("baixa", 4_000)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void Sla_pela_classe(string? classe, int? sla) => Assert.Equal(sla, Sla.DaClasse(classe));
}

public sealed class SituacaoTests
{
    [Theory]
    [InlineData(1_500L, 1_500, SituacaoDoTempo.Conforme)]
    [InlineData(1_800L, 1_500, SituacaoDoTempo.DentroDaTolerancia)]
    [InlineData(1_801L, 1_500, SituacaoDoTempo.NaoConforme)]
    [InlineData(1_000L, null, SituacaoDoTempo.SemSla)]
    [InlineData(null, 1_500, SituacaoDoTempo.SemChamada)]
    public void Dia_pelo_p95(long? p95, int? sla, SituacaoDoTempo situacao) => Assert.Equal(situacao, Situacao.DoDia(p95, sla));

    [Theory]
    [InlineData(SituacaoDoTempo.Conforme, "conforme")]
    [InlineData(SituacaoDoTempo.DentroDaTolerancia, "dentro-da-tolerancia")]
    [InlineData(SituacaoDoTempo.NaoConforme, "nao-conforme")]
    [InlineData(SituacaoDoTempo.SemSla, "sem-sla")]
    [InlineData(SituacaoDoTempo.SemChamada, "sem-chamada")]
    public void Nomes_da_api(SituacaoDoTempo situacao, string nome) => Assert.Equal(nome, Situacao.Nome(situacao));

    [Fact]
    public void Mes_conforme_nao_conforme_e_em_risco()
    {
        var c = SituacaoDoTempo.Conforme;
        var t = SituacaoDoTempo.DentroDaTolerancia;
        Assert.Equal((true, false), Situacao.DoMes([.. Enumerable.Repeat(c, 27), t, t, t, SituacaoDoTempo.SemSla], mesAberto: false));
        Assert.Equal((false, false), Situacao.DoMes([.. Enumerable.Repeat(c, 26), t, t, t, t], mesAberto: false));
        Assert.Equal((false, false), Situacao.DoMes([c, SituacaoDoTempo.NaoConforme], mesAberto: true));
        Assert.Equal((false, true), Situacao.DoMes([.. Enumerable.Repeat(c, 9), t, t, t], mesAberto: true));
        Assert.Equal((true, false), Situacao.DoMes([], mesAberto: true));
        Assert.Equal(11, Situacao.MinimoDeDiasConformes(12));
        Assert.Equal(27, Situacao.MinimoDeDiasConformes(30));
        Assert.Equal(28, Situacao.MinimoDeDiasConformes(31));
    }

    [Fact]
    public void Disponibilidade_conforme_pelo_minimo()
    {
        Assert.True(Situacao.DisponibilidadeConforme(0.95, Situacao.MinimoDiario));
        Assert.False(Situacao.DisponibilidadeConforme(0.942, Situacao.MinimoDiario));
        Assert.Null(Situacao.DisponibilidadeConforme(null, Situacao.MinimoDiario));
    }
}

public sealed class AgregacaoTests
{
    private static readonly DateTimeOffset Minuto = EventosDeTeste.Agora;

    private static ContagemDoMinuto C(int? status, long quantidade, string outcome = "response", bool tempo = true, int minuto = 0) =>
        new(Minuto.AddMinutes(minuto), status, outcome, tempo, quantidade);

    [Fact]
    public void Totais_contam_cada_classe_e_a_disponibilidade_e_a_media_dos_minutos()
    {
        var totais = Totais.De([C(200, 9), C(null, 1, "connection-failure"), C(404, 2), C(429, 3), C(423, 1), C(529, 1), C(202, 1, minuto: 1), C(200, 1, "cancelled-before-send", minuto: 2)]);
        Assert.Equal(19, totais.Chamadas);
        Assert.Equal(10, totais.Sucessos);
        Assert.Equal(1, totais.Erros);
        Assert.Equal(2, totais.Recusas);
        Assert.Equal(1, totais.Excluidas);
        Assert.Equal((3, 1, 1, 1), (totais.Limite429, totais.Limite423, totais.Limite529, totais.Status202));
        Assert.Equal(2, totais.MinutosComValor);
        Assert.Equal((0.9 + 1.0) / 2, totais.Disponibilidade!.Value, 10);
        Assert.Equal(11, totais.Validas);
        Assert.Equal(new Limites(3, 1, 1, 1), Limites.De(totais));
    }

    [Fact]
    public void Disponibilidade_sem_valor_e_longa_de_90_dias()
    {
        Assert.Null(Disponibilidade.DoMinuto(0, 0));
        Assert.Null(Disponibilidade.Media([null]));
        var hoje = new DateOnly(2026, 12, 4);
        Assert.Equal(0.99, Disponibilidade.Longa([(hoje, 0.99), (hoje.AddDays(-89), 0.99), (hoje.AddDays(-90), 0.5), (hoje.AddDays(1), 0.1)], hoje)!.Value, 10);
    }

    private static DiaDeDesempenho Dia(int dia, long? p95, double? disponibilidade = 1, string classe = "alta", long chamadas = 10) =>
        new(new DateOnly(2026, 12, dia), Totais.Vazio with { Chamadas = chamadas, Disponibilidade = disponibilidade, Limite429 = 1 }, p95, 10, classe);

    [Fact]
    public void Dia_aponta_as_validacoes()
    {
        Assert.Equal([Validacoes.DiaNaoConforme, Validacoes.DisponibilidadeDiaria], Dia(1, 2_000, 0.9).Validacoes);
        Assert.Empty(Dia(1, 1_000).Validacoes);
        Assert.Equal(1_500, Dia(1, 1_000).Sla);
    }

    [Fact]
    public void Endpoint_e_transmissora_do_mes()
    {
        var conforme = new EndpointDoMes("/a", "GET", "v2", [Dia(1, 1_000), Dia(2, 1_400, classe: "")], MesAberto: true);
        var risco = new EndpointDoMes("/b", "GET", "v2", [Dia(1, 1_000), Dia(2, 1_700)], MesAberto: true);
        var ruim = new EndpointDoMes("/c", "GET", "v2", [Dia(1, 1_000), Dia(2, 3_000)], MesAberto: true);
        var semSla = new EndpointDoMes("/d", "GET", "v2", [Dia(1, 1_000, classe: "")], MesAberto: true);
        Assert.Equal("alta", conforme.FrequencyClass);
        Assert.Equal(20, conforme.Chamadas);
        Assert.Equal(1.0, conforme.Disponibilidade);
        Assert.Equal(1_400, conforme.P95DoPiorDia);
        Assert.Empty(conforme.Validacoes);
        Assert.Equal([Validacoes.MesEmRisco], risco.Validacoes);
        Assert.Equal(new Limites(2, 0, 0, 0), risco.Limites);
        Assert.True(ruim.Gravidade.CompareTo(risco.Gravidade) > 0);
        Assert.True(risco.Gravidade.CompareTo(conforme.Gravidade) > 0);
        Assert.Equal(0, semSla.Gravidade.Item2);
        Assert.Equal(string.Empty, semSla.FrequencyClass);

        var transmissora = new TransmissoraDoMes(
            Guid.NewGuid(), [conforme, risco, ruim, semSla], [Dia(1, null, 0.99), Dia(2, null, 0.98)], [Dia(1, null, 0.99), Dia(2, null, 0.98)], new DateOnly(2026, 12, 2));
        Assert.Equal((2, 1, 1), (transmissora.Conformes, transmissora.DentroDaTolerancia, transmissora.NaoConformes));
        Assert.Equal(20, transmissora.Chamadas);
        Assert.Equal(0.985, transmissora.DisponibilidadeDoMes!.Value, 10);
        Assert.False(transmissora.DisponibilidadeLongaConforme);
        Assert.Same(ruim, transmissora.PiorP95);
        Assert.Equal(new Limites(2, 0, 0, 0), transmissora.Limites);
        Assert.Null(new TransmissoraDoMes(Guid.NewGuid(), [semSla], [], [], new DateOnly(2026, 12, 2)).PiorP95);
        var semP95 = new EndpointDoMes("/e", "GET", "v2", [Dia(1, null)], MesAberto: true);
        Assert.Null(new TransmissoraDoMes(Guid.NewGuid(), [semP95], [], [], new DateOnly(2026, 12, 2)).PiorP95);
    }

    [Fact]
    public void Argumentos_nulos_sao_recusados()
    {
        Assert.Throws<ArgumentNullException>(() => Totais.De(null!));
        Assert.Throws<ArgumentNullException>(() => Limites.De(null!));
        Assert.Throws<ArgumentNullException>(() => Limites.Total(null!));
        Assert.Throws<ArgumentNullException>(() => Disponibilidade.Media(null!));
        Assert.Throws<ArgumentNullException>(() => Disponibilidade.Longa(null!, default));
        Assert.Throws<ArgumentNullException>(() => Situacao.DoMes(null!, false));
        Assert.Throws<ArgumentNullException>(() => Percentil.P95(null!));
    }
}
