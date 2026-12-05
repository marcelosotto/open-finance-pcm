using Pcm.Dominio.Desempenho;
using Pcm.Dominio.Ocorrencias;

namespace Pcm.Testes.Unidade.Ocorrencias;

public sealed class RegrasTests
{
    private static readonly Guid Alfa = Guid.Parse(EventosDeTeste.BancoAlfa);
    private static readonly DateOnly Hoje = new(2026, 12, 4);
    private static readonly DateTimeOffset Agora = EventosDeTeste.Agora;
    private static readonly Guid Id = Guid.Parse("11111111-0000-4000-8000-000000000001");

    private static Falha F(DateOnly dia, long quantidade = 10, Severidade severidade = Severidade.Critica, params string[] evidencias) =>
        new("VAL-65", 1, Alfa, "/x", "GET", "v2", dia, quantidade, evidencias, severidade, "P95 acima");

    private static Ocorrencia Nova(params string[] evidencias) => Regras.Registrar(null, F(Hoje, 10, Severidade.Critica, evidencias), Agora, () => Id);

    [Fact]
    public void Primeira_falha_abre_com_ate_5_evidencias()
    {
        var o = Nova("a", "b", "c", "d", "e", "f");
        Assert.Equal(Id, o.Id);
        Assert.Equal(EstadoDaOcorrencia.Aberta, o.Estado);
        Assert.Equal(5, o.Evidencias.Count);
        Assert.Equal(10, o.Contagem);
        Assert.Equal((Hoje, Hoje), (o.PrimeiroDia, o.UltimoDia));
        Assert.Equal(Nivel.Vermelho, o.Nivel);
        Assert.Equal("\"v1\"", o.ETag);
        Assert.False(o.JaAlertou);
        Assert.Equal("VAL-65|bbbbbbbb-0000-4000-8000-00000000000b|/x|GET|v2", o.Chave.Texto);
    }

    [Fact]
    public void Mesma_falha_de_novo_nao_muda_nada_e_outro_dia_soma()
    {
        var o = Nova("a");
        Assert.Same(o, Regras.Registrar(o, F(Hoje, 10, Severidade.Critica, "a"), Agora, () => Guid.Empty));
        var dois = Regras.Registrar(o, F(Hoje.AddDays(-1), 5, Severidade.Critica, "b"), Agora.AddMinutes(1), () => Guid.Empty);
        Assert.Equal(15, dois.Contagem);
        Assert.Equal(["a", "b"], dois.Evidencias);
        Assert.Equal(2, dois.Versao);
        var maisNoDia = Regras.Registrar(dois, F(Hoje, 20, Severidade.Alta, "a"), Agora, () => Guid.Empty);
        Assert.Equal(25, maisNoDia.Contagem);
        Assert.Equal(Severidade.Alta, maisNoDia.Severidade);
    }

    [Fact]
    public void Resolvida_reabre_com_dia_novo_e_nao_com_dia_ja_visto()
    {
        var (_, resolvida) = Regras.Transicionar(Nova("a"), EstadoDaOcorrencia.Resolvida, "corrigido", 1, Agora);
        Assert.True(resolvida!.Encerrada);
        Assert.Equal(Hoje, resolvida.EncerradaAte);
        var mesmoDia = Regras.Registrar(resolvida, F(Hoje, 12, Severidade.Critica, "a"), Agora, () => Guid.Empty);
        Assert.Equal(EstadoDaOcorrencia.Resolvida, mesmoDia.Estado);
        var reaberta = Regras.Registrar(resolvida, F(Hoje.AddDays(1), 3, Severidade.Critica, "z"), Agora.AddDays(1), () => Guid.Empty);
        Assert.Equal(EstadoDaOcorrencia.Aberta, reaberta.Estado);
        Assert.Equal("z", reaberta.Evidencias[0]);
        Assert.Null(reaberta.EncerradaAte);
        Assert.Equal(Agora.AddDays(1), reaberta.AbertaEm);
    }

    [Fact]
    public void Encerrada_sem_data_reabre_com_qualquer_falha()
    {
        var superada = Nova() with { Estado = EstadoDaOcorrencia.SuperadaPorNovaVersao, EncerradaAte = null };
        Assert.Equal(EstadoDaOcorrencia.Aberta, Regras.Registrar(superada, F(Hoje), Agora, () => Guid.Empty).Estado);
    }

    [Fact]
    public void Dado_atrasado_tira_dias_e_fecha_quando_nao_sobra_nenhum()
    {
        var o = Regras.Registrar(Nova(), F(Hoje.AddDays(-1)), Agora, () => Guid.Empty);
        Assert.Null(Regras.ConferirDias(o, new HashSet<DateOnly> { Hoje, Hoje.AddDays(-1) }, Hoje.AddDays(-7), Agora));
        Assert.Null(Regras.ConferirDias(o, new HashSet<DateOnly>(), Hoje.AddDays(1), Agora));
        var menos = Regras.ConferirDias(o, new HashSet<DateOnly> { Hoje }, Hoje.AddDays(-7), Agora)!;
        Assert.Equal([Hoje], menos.Dias.Keys);
        Assert.Equal(EstadoDaOcorrencia.Aberta, menos.Estado);
        var fechada = Regras.ConferirDias(menos, new HashSet<DateOnly>(), Hoje.AddDays(-7), Agora)!;
        Assert.Equal(EstadoDaOcorrencia.ResolvidaPorDadoAtrasado, fechada.Estado);
        Assert.Equal(Hoje, fechada.EncerradaAte);
        Assert.Null(Regras.ConferirDias(fechada, new HashSet<DateOnly>(), Hoje.AddDays(-7), Agora));
    }

    [Fact]
    public void Maquina_de_estados_exige_motivo_versao_e_transicao_valida()
    {
        var o = Nova();
        Assert.Equal(ResultadoDaTransicao.SemMotivo, Regras.Transicionar(o, EstadoDaOcorrencia.Aceita, " ", 1, Agora).Resultado);
        Assert.Equal(ResultadoDaTransicao.SemMotivo, Regras.Transicionar(o, EstadoDaOcorrencia.Aceita, null, 1, Agora).Resultado);
        Assert.Equal(ResultadoDaTransicao.VersaoMudou, Regras.Transicionar(o, EstadoDaOcorrencia.Aceita, "risco", 9, Agora).Resultado);
        Assert.Equal(ResultadoDaTransicao.ForaDaMaquina, Regras.Transicionar(o, EstadoDaOcorrencia.ResolvidaPorDadoAtrasado, "x", 1, Agora).Resultado);
        var (r, emTratamento) = Regras.Transicionar(o, EstadoDaOcorrencia.EmTratamento, "assumi", 1, Agora);
        Assert.Equal(ResultadoDaTransicao.Feita, r);
        Assert.Null(emTratamento!.EncerradaAte);
        var (_, devolvida) = Regras.Transicionar(emTratamento, EstadoDaOcorrencia.Aberta, "devolvo", 2, Agora);
        Assert.Equal(EstadoDaOcorrencia.Aberta, devolvida!.Estado);
        var (_, aceita) = Regras.Transicionar(emTratamento, EstadoDaOcorrencia.Aceita, "risco aceito", 2, Agora);
        Assert.Equal(ResultadoDaTransicao.ForaDaMaquina, Regras.Transicionar(aceita!, EstadoDaOcorrencia.Aberta, "x", 3, Agora).Resultado);
    }

    [Theory]
    [InlineData(Severidade.Baixa, Nivel.Informativo)]
    [InlineData(Severidade.Media, Nivel.Amarelo)]
    [InlineData(Severidade.Alta, Nivel.Amarelo)]
    [InlineData(Severidade.Critica, Nivel.Vermelho)]
    public void Nivel_pela_severidade(Severidade severidade, Nivel nivel) => Assert.Equal(nivel, Regras.NivelDa(severidade));

    [Fact]
    public void Destinos_pelo_nivel()
    {
        Assert.Equal([Destino.Painel], Regras.DestinosDo(Nivel.Informativo, true));
        Assert.Equal([Destino.Painel, Destino.Chat], Regras.DestinosDo(Nivel.Amarelo, true));
        Assert.Equal([Destino.Painel, Destino.Chat, Destino.Incidentes], Regras.DestinosDo(Nivel.Vermelho, false));
        Assert.Equal([Destino.Painel, Destino.Chat, Destino.Incidentes, Destino.Conformidade], Regras.DestinosDo(Nivel.Vermelho, true));
    }

    [Fact]
    public void Alerta_sai_uma_vez_por_abertura()
    {
        var alertada = Regras.Alertar(Nova(), impactoRegulatorio: true, Agora)!;
        Assert.True(alertada.JaAlertou);
        Assert.Equal(4, alertada.Alertas[0].Destinos.Count);
        Assert.Null(Regras.Alertar(alertada, true, Agora));
        var (_, resolvida) = Regras.Transicionar(alertada, EstadoDaOcorrencia.Resolvida, "ok", alertada.Versao, Agora);
        Assert.Null(Regras.Alertar(resolvida!, true, Agora));
        var reaberta = Regras.Registrar(resolvida, F(Hoje.AddDays(2)), Agora.AddDays(2), () => Guid.Empty);
        Assert.False(reaberta.JaAlertou);
        Assert.NotNull(Regras.Alertar(reaberta, true, Agora.AddDays(2)));
    }

    [Fact]
    public void Nomes_vao_e_voltam()
    {
        foreach (var e in Enum.GetValues<EstadoDaOcorrencia>())
        {
            Assert.Equal(e, Regras.EstadoDe(Regras.Nome(e)));
        }

        foreach (var s in Enum.GetValues<Severidade>())
        {
            Assert.Equal(s, Regras.SeveridadeDe(Regras.Nome(s)));
        }

        foreach (var n in Enum.GetValues<Nivel>())
        {
            Assert.Equal(n, Regras.NivelDe(Regras.Nome(n)));
        }

        Assert.Equal(["painel", "chat", "incidentes", "conformidade"], Enum.GetValues<Destino>().Select(Regras.Nome));
        Assert.Null(Regras.EstadoDe("X"));
        Assert.Null(Regras.SeveridadeDe(null));
        Assert.Null(Regras.NivelDe("roxo"));
    }

    [Fact]
    public void Argumentos_nulos_sao_recusados()
    {
        Assert.Throws<ArgumentNullException>(() => Regras.Registrar(null, null!, Agora, Guid.NewGuid));
        Assert.Throws<ArgumentNullException>(() => Regras.Registrar(null, F(Hoje), Agora, null!));
        Assert.Throws<ArgumentNullException>(() => Regras.ConferirDias(null!, new HashSet<DateOnly>(), Hoje, Agora));
        Assert.Throws<ArgumentNullException>(() => Regras.ConferirDias(Nova(), null!, Hoje, Agora));
        Assert.Throws<ArgumentNullException>(() => Regras.Transicionar(null!, EstadoDaOcorrencia.Aceita, "x", 1, Agora));
        Assert.Throws<ArgumentNullException>(() => Regras.Alertar(null!, true, Agora));
        Assert.Throws<ArgumentNullException>(() => FalhasDoDesempenho.DosDias(null!).ToList());
        Assert.Throws<ArgumentNullException>(() => FalhasDoDesempenho.DoMes(Alfa, null!));
        Assert.Throws<ArgumentNullException>(() => FalhasDoDesempenho.DaTransmissora(null!));
    }
}

public sealed class FalhasDoDesempenhoTests
{
    private static readonly Guid Alfa = Guid.Parse(EventosDeTeste.BancoAlfa);

    private static DiaDeDesempenho Dia(int dia, long? p95, double? disponibilidade) =>
        new(new DateOnly(2026, 12, dia), Totais.Vazio with { Sucessos = 90, Erros = 10, Disponibilidade = disponibilidade }, p95, 90, "alta");

    [Fact]
    public void Dia_nao_conforme_e_disponibilidade_baixa_viram_criticas()
    {
        var falhas = FalhasDoDesempenho.DosDias([new DiaDoEndpoint(Alfa, "/x", "GET", "v2", Dia(1, 2_000, 0.9)), new DiaDoEndpoint(Alfa, "/x", "GET", "v2", Dia(2, 1_000, 1))]).ToList();
        Assert.Equal(["VAL-65", "VAL-67"], falhas.Select(f => f.Validacao));
        Assert.All(falhas, f => Assert.Equal(Severidade.Critica, f.Severidade));
        Assert.Equal(90, falhas[0].Quantidade);
        Assert.Equal(100, falhas[1].Quantidade);
        Assert.Equal("P95 de 2000 ms acima do SLA de 1500 ms com a tolerância de 20%", falhas[0].Descricao);
        Assert.Equal("Disponibilidade do dia de 90,00% abaixo de 95%", falhas[1].Descricao);
    }

    [Fact]
    public void Mes_em_risco_vira_alta_e_conforme_nao_vira()
    {
        var risco = new EndpointDoMes("/x", "GET", "v2", [Dia(1, 1_000, 1), Dia(2, 1_700, 1)], MesAberto: true);
        var falha = FalhasDoDesempenho.DoMes(Alfa, risco)!;
        Assert.Equal(("VAL-66", Severidade.Alta, new DateOnly(2026, 12, 2), 1L), (falha.Validacao, falha.Severidade, falha.Dia, falha.Quantidade));
        Assert.Null(FalhasDoDesempenho.DoMes(Alfa, new EndpointDoMes("/x", "GET", "v2", [Dia(1, 1_000, 1)], MesAberto: true)));
    }

    [Fact]
    public void Noventa_dias_abaixo_do_minimo_viram_critica()
    {
        var baixa = new TransmissoraDoMes(Alfa, [], [Dia(1, null, 0.98)], [Dia(1, null, 0.98)], new DateOnly(2026, 12, 1));
        var falha = FalhasDoDesempenho.DaTransmissora(baixa)!;
        Assert.Equal(("VAL-68", "", "Disponibilidade de 90 dias de 98,00% abaixo de 99,5%"), (falha.Validacao, falha.Endpoint, falha.Descricao));
        Assert.Null(FalhasDoDesempenho.DaTransmissora(baixa with { DiasDaTransmissora = [], DiasDosUltimos90 = [Dia(1, null, 1)] }));
        Assert.Equal("—", FalhasDoDesempenho.Percentual(null));
    }
}
