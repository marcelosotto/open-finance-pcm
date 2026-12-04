using System.Globalization;
using System.Text;

namespace Pcm.Dominio.Consulta;

/// <summary>Onde a página anterior parou: o <c>timestamp</c> e o <c>eventId</c> da última linha (research R8).</summary>
public sealed record PosicaoDoCursor(DateTimeOffset Timestamp, Guid EventId);

/// <summary>O cursor opaco das listas (T-06): a posição em base64url.</summary>
public static class Cursor
{
    public static string Criar(PosicaoDoCursor posicao)
    {
        ArgumentNullException.ThrowIfNull(posicao);
        var texto = string.Create(CultureInfo.InvariantCulture, $"{posicao.Timestamp.ToUnixTimeMilliseconds()}|{posicao.EventId:D}");
        return Convert.ToBase64String(Encoding.UTF8.GetBytes(texto)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    /// <summary>A posição, ou nulo quando o texto não é um cursor deste módulo.</summary>
    public static PosicaoDoCursor? Ler(string cursor)
    {
        ArgumentNullException.ThrowIfNull(cursor);
        var base64 = cursor.Replace('-', '+').Replace('_', '/');
        base64 = base64.PadRight(base64.Length + ((4 - (base64.Length % 4)) % 4), '=');
        var bytes = new byte[base64.Length];
        if (!Convert.TryFromBase64String(base64, bytes, out var tamanho))
        {
            return null;
        }

        var partes = Encoding.UTF8.GetString(bytes, 0, tamanho).Split('|');
        return partes.Length == 2
            && long.TryParse(partes[0], NumberStyles.None, CultureInfo.InvariantCulture, out var ms)
            && ms <= DateTimeOffset.MaxValue.ToUnixTimeMilliseconds()
            && Guid.TryParseExact(partes[1], "D", out var id)
            ? new PosicaoDoCursor(DateTimeOffset.FromUnixTimeMilliseconds(ms), id)
            : null;
    }
}

/// <summary>Nenhuma resposta traz o pseudônimo inteiro: só os 8 primeiros caracteres (T-08, ADR-004).</summary>
public static class PrefixoDoHash
{
    public const int Tamanho = 8;

    public static string? De(string? hash) => string.IsNullOrEmpty(hash) ? null : hash[..Math.Min(Tamanho, hash.Length)];
}
