using System.Text.RegularExpressions;

namespace TicketTriage.Core;

public sealed record RedactionResult(string Text, IReadOnlyList<string> Found);

/// <summary>
/// Removes personal data before any text leaves the service (LGPD/GDPR): CPF, CNPJ, e-mail,
/// Brazilian phone numbers and payment card numbers (validated with Luhn to avoid false positives).
/// </summary>
public static partial class PiiRedactor
{
    public static RedactionResult Redact(string text)
    {
        var found = new List<string>();
        string Replace(string input, Regex regex, string label, Func<string, bool>? validate = null) =>
            regex.Replace(input, m =>
            {
                if (validate is not null && !validate(m.Value)) return m.Value;
                found.Add(label);
                return $"[{label}]";
            });

        var result = Replace(text, EmailRegex(), "EMAIL");
        result = Replace(result, CardRegex(), "CARTAO", v => Luhn(new string(v.Where(char.IsAsciiDigit).ToArray())));
        result = Replace(result, CnpjRegex(), "CNPJ");
        result = Replace(result, CpfRegex(), "CPF");
        result = Replace(result, PhoneRegex(), "TELEFONE");
        return new RedactionResult(result, found.Distinct().ToList());
    }

    public static bool Luhn(string digits)
    {
        if (digits.Length is < 13 or > 19) return false;
        var sum = 0;
        for (var i = 0; i < digits.Length; i++)
        {
            var d = digits[digits.Length - 1 - i] - '0';
            if (i % 2 == 1) { d *= 2; if (d > 9) d -= 9; }
            sum += d;
        }
        return sum % 10 == 0;
    }

    [GeneratedRegex(@"[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}")]
    private static partial Regex EmailRegex();

    [GeneratedRegex(@"\b(?:\d[ -]?){12,18}\d\b")]
    private static partial Regex CardRegex();

    [GeneratedRegex(@"\b\d{2}\.?\d{3}\.?\d{3}/?\d{4}-?\d{2}\b")]
    private static partial Regex CnpjRegex();

    [GeneratedRegex(@"\b\d{3}\.?\d{3}\.?\d{3}-?\d{2}\b")]
    private static partial Regex CpfRegex();

    [GeneratedRegex(@"(?:\+?55\s?)?\(?\b\d{2}\)?\s?9?\d{4}[-\s]?\d{4}\b")]
    private static partial Regex PhoneRegex();
}
