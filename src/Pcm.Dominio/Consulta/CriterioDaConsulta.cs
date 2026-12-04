using System.Text.RegularExpressions;

namespace Pcm.Dominio.Consulta;

/// <summary>Um pseudônimo com a versão da chave HMAC que o gerou (ADR-004).</summary>
public sealed record Pseudonimo(string Hash, string HmacKeyVersion);

/// <summary>Um erro de campo do <c>422</c>, no formato <c>errors[]</c> das regras gerais da API (T-05).</summary>
public sealed record ErroDeCampo(string Campo, string Mensagem);

/// <summary>O tipo de critério de uma consulta de chamadas (P-02).</summary>
public enum TipoDeCriterio
{
    DocumentHashes,
    AccountHashes,
    ConsentId,
    FapiInteractionId,
}

/// <summary>O pedido de <c>POST /chamadas/consultas</c> como chegou, antes da conferência.</summary>
public sealed record PedidoDeConsulta(
    IReadOnlyList<Pseudonimo>? DocumentHashes,
    IReadOnlyList<Pseudonimo>? AccountHashes,
    string? ConsentId,
    string? FapiInteractionId,
    DateTimeOffset? De,
    DateTimeOffset? Ate,
    string? Role,
    int? Limite,
    string? Cursor);

/// <summary>
/// A consulta conferida (P-02, T-06, T-07): exatamente um critério, janela de até 90 dias com <c>de</c> antes de
/// <c>ate</c>, <c>limite</c> de 1 a 500 (padrão 100) e o cursor opaco.
/// </summary>
public sealed partial record CriterioDaConsulta(
    TipoDeCriterio Tipo,
    IReadOnlyList<string> Valores,
    DateTimeOffset De,
    DateTimeOffset Ate,
    string? Role,
    int Limite,
    PosicaoDoCursor? Depois)
{
    public const int LimitePadrao = 100;
    public const int LimiteMaximo = 500;
    public static readonly TimeSpan JanelaMaxima = TimeSpan.FromDays(90);

    /// <summary>A consulta conferida, ou os erros de campo do <c>422</c>.</summary>
    public static (CriterioDaConsulta? Criterio, IReadOnlyList<ErroDeCampo> Erros) Conferir(PedidoDeConsulta pedido)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        var erros = new List<ErroDeCampo>();
        var criterios = new List<(TipoDeCriterio Tipo, IReadOnlyList<string> Valores)>();

        AdicionarHashes(pedido.DocumentHashes, "documentHashes", TipoDeCriterio.DocumentHashes, criterios, erros);
        AdicionarHashes(pedido.AccountHashes, "accountHashes", TipoDeCriterio.AccountHashes, criterios, erros);
        if (pedido.ConsentId is not null)
        {
            if (pedido.ConsentId.Length == 0)
            {
                erros.Add(new("consentId", "consentId não pode ser vazio"));
            }

            criterios.Add((TipoDeCriterio.ConsentId, [pedido.ConsentId]));
        }

        if (pedido.FapiInteractionId is not null)
        {
            if (!Guid.TryParseExact(pedido.FapiInteractionId, "D", out _))
            {
                erros.Add(new("fapiInteractionId", "fapiInteractionId deve ser UUID"));
            }

            criterios.Add((TipoDeCriterio.FapiInteractionId, [pedido.FapiInteractionId.ToLowerInvariant()]));
        }

        if (criterios.Count != 1)
        {
            erros.Add(new("criterio", "informe exatamente um critério: documentHashes, accountHashes, consentId ou fapiInteractionId"));
        }

        if (pedido.De is not { } de || pedido.Ate is not { } ate)
        {
            erros.Add(new("de", "de e ate são obrigatórios"));
            de = ate = default;
        }
        else if (de >= ate)
        {
            erros.Add(new("ate", "ate deve ser depois de de"));
        }
        else if (ate - de > JanelaMaxima)
        {
            erros.Add(new("ate", "a janela entre de e ate vai até 90 dias"));
        }

        if (pedido.Role is not (null or "CLIENT" or "SERVER"))
        {
            erros.Add(new("role", "role deve ser CLIENT ou SERVER"));
        }

        var limite = pedido.Limite ?? LimitePadrao;
        if (limite is < 1 or > LimiteMaximo)
        {
            erros.Add(new("limite", "limite vai de 1 a 500"));
        }

        PosicaoDoCursor? depois = null;
        if (pedido.Cursor is not null && (depois = Cursor.Ler(pedido.Cursor)) is null)
        {
            erros.Add(new("cursor", "cursor inválido"));
        }

        return erros.Count > 0
            ? (null, erros)
            : (new CriterioDaConsulta(criterios[0].Tipo, criterios[0].Valores, de, ate, pedido.Role, limite, depois), erros);
    }

    private static void AdicionarHashes(
        IReadOnlyList<Pseudonimo>? hashes, string campo, TipoDeCriterio tipo,
        List<(TipoDeCriterio, IReadOnlyList<string>)> criterios, List<ErroDeCampo> erros)
    {
        if (hashes is null)
        {
            return;
        }

        if (hashes.Count == 0 || hashes.Any(h => h.Hash is null || !Hash().IsMatch(h.Hash) || string.IsNullOrEmpty(h.HmacKeyVersion)))
        {
            erros.Add(new(campo, $"{campo} precisa de ao menos um item com hash de 64 hexadecimais e hmacKeyVersion"));
        }

        criterios.Add((tipo, hashes.Select(h => (h.Hash ?? string.Empty).ToLowerInvariant()).Distinct().ToList()));
    }

    [GeneratedRegex("^[0-9a-fA-F]{64}$", RegexOptions.None, 1000)]
    private static partial Regex Hash();
}
