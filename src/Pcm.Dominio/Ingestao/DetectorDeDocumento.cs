using System.Text.RegularExpressions;

namespace Pcm.Dominio.Ingestao;

/// <summary>
/// Procura CPF ou CNPJ em claro num texto (RN33, research R3 da spec 001): com máscara, ou com 11 ou 14 dígitos
/// seguidos que passam no dígito verificador. Os campos de UUID e de hash não passam por aqui.
/// </summary>
public static partial class DetectorDeDocumento
{
    public static bool TemDocumento(string texto)
    {
        ArgumentNullException.ThrowIfNull(texto);
        if (Mascarado().IsMatch(texto))
        {
            return true;
        }

        foreach (Match numero in Digitos().Matches(texto))
        {
            var valor = numero.Value;
            if ((valor.Length == 11 && CpfValido(valor)) || (valor.Length == 14 && CnpjValido(valor)))
            {
                return true;
            }
        }

        return false;
    }

    internal static bool CpfValido(string cpf) =>
        cpf.Distinct().Count() > 1
        && Digito(cpf, 9, 10) == cpf[9] - '0'
        && Digito(cpf, 10, 11) == cpf[10] - '0';

    internal static bool CnpjValido(string cnpj) =>
        cnpj.Distinct().Count() > 1
        && DigitoCnpj(cnpj, 12) == cnpj[12] - '0'
        && DigitoCnpj(cnpj, 13) == cnpj[13] - '0';

    private static int Digito(string numero, int quantidade, int pesoInicial)
    {
        var acumulado = 0;
        for (var i = 0; i < quantidade; i++)
        {
            acumulado += (numero[i] - '0') * (pesoInicial - i);
        }

        var resto = acumulado * 10 % 11;
        return resto == 10 ? 0 : resto;
    }

    private static int DigitoCnpj(string numero, int quantidade)
    {
        var acumulado = 0;
        var peso = quantidade - 7;
        for (var i = 0; i < quantidade; i++)
        {
            acumulado += (numero[i] - '0') * peso;
            peso = peso == 2 ? 9 : peso - 1;
        }

        var resto = acumulado % 11;
        return resto < 2 ? 0 : 11 - resto;
    }

    [GeneratedRegex(@"(?<!\d)(\d{3}\.\d{3}\.\d{3}-\d{2}|\d{2}\.\d{3}\.\d{3}/\d{4}-\d{2})(?!\d)", RegexOptions.None, 1000)]
    private static partial Regex Mascarado();

    [GeneratedRegex(@"(?<![\dA-Fa-f])\d{11}(?:\d{3})?(?![\dA-Fa-f])", RegexOptions.None, 1000)]
    private static partial Regex Digitos();
}
