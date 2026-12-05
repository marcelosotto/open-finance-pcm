namespace Pcm.Dominio.Desempenho;

/// <summary>Como uma chamada entra no desempenho (RN50, RN51, RN55; research R7 da spec 002).</summary>
public enum ClasseDaChamada
{
    /// <summary>2XX: sucesso na disponibilidade; entra no P95 se o tempo for válido.</summary>
    Sucesso,

    /// <summary>408, 5XX (menos 529), 422 e falha de conexão sem status.</summary>
    Erro,

    /// <summary>Demais 4XX: não entram na conta e aparecem como recusas no zoom.</summary>
    Recusa,

    /// <summary>423, 429 e 529: contados à parte (RN55).</summary>
    Limite,

    /// <summary>Não saiu da instituição, tempo inválido ou sem status explicável: fora de tudo (RN50).</summary>
    Excluida,
}

/// <summary>A classificação de uma chamada e o recorte do desempenho.</summary>
public static class Classificacao
{
    public const string Papel = "CLIENT";

    /// <summary>As fontes que entram no desempenho (RN48): a carga não entra (RN09).</summary>
    public static readonly IReadOnlyList<string> Fontes = ["trafego", "coleta"];

    public static bool EntraNoDesempenho(string role, string source) => role == Papel && Fontes.Contains(source);

    public static bool EhLimite(int? statusCode) => statusCode is 423 or 429 or 529;

    public static ClasseDaChamada Classificar(int? statusCode, string outcome, bool tempoValido)
    {
        if (outcome == "cancelled-before-send")
        {
            return ClasseDaChamada.Excluida;
        }

        if (EhLimite(statusCode))
        {
            return ClasseDaChamada.Limite;
        }

        if (!tempoValido)
        {
            return ClasseDaChamada.Excluida;
        }

        return statusCode switch
        {
            null => outcome == "connection-failure" ? ClasseDaChamada.Erro : ClasseDaChamada.Excluida,
            >= 200 and < 300 => ClasseDaChamada.Sucesso,
            408 or 422 or >= 500 => ClasseDaChamada.Erro,
            _ => ClasseDaChamada.Recusa,
        };
    }

    /// <summary>A versão <i>major</i> da API (<c>v2</c>): o primeiro número de <c>v2</c>, <c>2.4.0</c>; sem número, vazio.</summary>
    public static string VersaoMajor(string? apiVersion)
    {
        var digitos = new string((apiVersion ?? string.Empty).SkipWhile(c => !char.IsAsciiDigit(c)).TakeWhile(char.IsAsciiDigit).ToArray());
        return digitos.Length == 0 ? string.Empty : "v" + digitos;
    }

    /// <summary>A mesma versão <i>major</i> em SQL do ClickHouse.</summary>
    public static string ExpressaoSqlDaVersao(string coluna) =>
        $"if(extract(ifNull({coluna}, ''), '[0-9]+') = '', '', concat('v', extract(ifNull({coluna}, ''), '[0-9]+')))";

    /// <summary>O recorte RN48 em SQL.</summary>
    public static string CondicaoSqlDoRecorte =>
        $"role = '{Papel}' AND source IN ({string.Join(", ", Fontes.Select(f => $"'{f}'"))})";

    /// <summary>A chamada que entra no P95 (sucesso pela <see cref="Classificar"/>) em SQL.</summary>
    /// <summary>A chamada que conta como erro na disponibilidade (pela <see cref="Classificar"/>) em SQL, para as evidências.</summary>
    public const string CondicaoSqlDoErro =
        "ifNull(status_code IN (408, 422) OR (status_code >= 500 AND status_code != 529) OR (status_code IS NULL AND outcome = 'connection-failure'), 0) AND process_timespan > 0 AND outcome != 'cancelled-before-send'";

    public const string CondicaoSqlDoSucesso =
        "status_code BETWEEN 200 AND 299 AND process_timespan > 0 AND outcome != 'cancelled-before-send'";
}

/// <summary>O P95 pelo método oficial (RN53): a posição <c>arredondar(0,95 × n)</c>, com o meio para cima (research R3).</summary>
public static class Percentil
{
    /// <summary>A posição (a partir de 1) do P95 numa lista de <paramref name="n"/> tempos.</summary>
    public static long PosicaoDoP95(long n)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(n);
        return ((19 * n) + 10) / 20;
    }

    /// <summary>A mesma posição em SQL do ClickHouse, sobre a expressão de contagem <paramref name="n"/>.</summary>
    public static string ExpressaoSqlDaPosicao(string n) => $"intDiv(19 * {n} + 10, 20)";

    /// <summary>O P95 de uma lista de tempos, ou nulo se vazia.</summary>
    public static long? P95(IEnumerable<long> tempos)
    {
        ArgumentNullException.ThrowIfNull(tempos);
        var ordenados = tempos.Order().ToList();
        return ordenados.Count == 0 ? null : ordenados[(int)PosicaoDoP95(ordenados.Count) - 1];
    }
}

/// <summary>O SLA do tempo de resposta pela classe de frequência do endpoint (RN53, F02).</summary>
public static class Sla
{
    public const double Tolerancia = 1.2;

    public static int? DaClasse(string? frequencyClass) => frequencyClass switch
    {
        "alta" or "media-alta" => 1_500,
        "media" => 2_000,
        "baixa" => 4_000,
        _ => null,
    };
}
