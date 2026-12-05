namespace Pcm.Dominio.Metas;

/// <summary>Para que lado o indicador melhora.</summary>
public enum Sentido
{
    MaiorMelhor,
    MenorMelhor,
}

/// <summary>Um indicador com meta (RN60, RN61): a oficial (o vermelho, só leitura) e a interna (o amarelo, editável).</summary>
public sealed record DefinicaoDoIndicador(string Codigo, string Nome, Sentido Sentido, double? MetaOficial, double MetaInternaPadrao);

/// <summary>A cor do indicador contra as metas (RN61).</summary>
public enum Cor
{
    Verde,
    Amarelo,
    Vermelho,
}

/// <summary>As metas vigentes, com a versão (o <c>ETag</c>).</summary>
public sealed record Metas(IReadOnlyDictionary<string, double> Internas, int Versao)
{
    public string ETag => $"\"v{Versao}\"";

    public double Interna(string indicador) =>
        Internas.TryGetValue(indicador, out var valor) ? valor : Catalogo.Definicao(indicador).MetaInternaPadrao;
}

/// <summary>Os indicadores do desempenho com meta (spec 011) e as regras de RN61.</summary>
public static class Catalogo
{
    public const string DisponibilidadeDiaria = "disponibilidade_diaria";
    public const string DisponibilidadeLonga = "disponibilidade_longa";
    public const string Sucesso = "sucesso";
    public const string LimitesPorDia = "limites_por_dia";

    public static readonly IReadOnlyList<DefinicaoDoIndicador> Indicadores =
    [
        new(DisponibilidadeDiaria, "Disponibilidade do dia", Sentido.MaiorMelhor, 0.95, 0.98),
        new(DisponibilidadeLonga, "Disponibilidade de 90 dias", Sentido.MaiorMelhor, 0.995, 0.997),
        new(Sucesso, "Chamadas com sucesso", Sentido.MaiorMelhor, null, 0.95),
        new(LimitesPorDia, "Limites recebidos no dia (429, 423 e 529)", Sentido.MenorMelhor, null, 50),
    ];

    public static Metas Padrao { get; } = new(new Dictionary<string, double>(), 1);

    public static DefinicaoDoIndicador Definicao(string codigo) =>
        Indicadores.FirstOrDefault(i => i.Codigo == codigo) ?? throw new ArgumentOutOfRangeException(nameof(codigo), codigo, "Indicador fora do catálogo.");

    public static bool Existe(string codigo) => Indicadores.Any(i => i.Codigo == codigo);

    /// <summary>A meta interna nunca é mais frouxa que a oficial (RN61, PR01); fração fica entre 0 e 1.</summary>
    public static string? Conferir(string codigo, double metaInterna)
    {
        if (!Existe(codigo))
        {
            return $"{codigo} não é um indicador com meta";
        }

        var d = Definicao(codigo);
        if (double.IsNaN(metaInterna) || metaInterna < 0 || (d.Sentido == Sentido.MaiorMelhor && metaInterna > 1))
        {
            return d.Sentido == Sentido.MaiorMelhor ? "a meta é uma fração de 0 a 1" : "a meta não pode ser negativa";
        }

        return d.MetaOficial is { } oficial && Pior(d.Sentido, metaInterna, oficial)
            ? $"a meta interna de {codigo} não pode ser mais frouxa que a oficial ({oficial})"
            : null;
    }

    /// <summary>Verde dentro da meta interna; amarelo entre ela e a oficial (ou fora dela, sem oficial); vermelho além da oficial.</summary>
    public static Cor CorDe(string codigo, double valor, double metaInterna)
    {
        var d = Definicao(codigo);
        if (!Pior(d.Sentido, valor, metaInterna))
        {
            return Cor.Verde;
        }

        var foraDaOficial = d.MetaOficial is { } oficial && Pior(d.Sentido, valor, oficial);
        return foraDaOficial ? Cor.Vermelho : Cor.Amarelo;
    }

    /// <summary>O valor está do lado ruim do limite, pelo sentido do indicador.</summary>
    private static bool Pior(Sentido sentido, double valor, double limite) =>
        sentido == Sentido.MaiorMelhor ? valor < limite : valor > limite;

    public static string Nome(Cor cor) => cor switch
    {
        Cor.Verde => "verde",
        Cor.Amarelo => "amarelo",
        _ => "vermelho",
    };
}
