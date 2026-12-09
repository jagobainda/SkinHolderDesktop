using System.Globalization;
using System.Text;

namespace SkinHolderDesktop.Utils;

public static class ItemSearch
{
    public static string[] Terms(string? query) => [.. Fold(query, ' ').Split(' ', StringSplitOptions.RemoveEmptyEntries).Distinct()];

    public static bool Matches(string? name, string[] terms)
    {
        if (terms.Length == 0) return true;

        var compactName = Fold(name, null);
        return terms.All(term => compactName.Contains(term, StringComparison.Ordinal));
    }

    private static string Fold(string? text, char? separator)
    {
        var builder = new StringBuilder();

        foreach (var rune in WellFormed(text).Normalize(NormalizationForm.FormKD).EnumerateRunes())
        {
            if (Rune.GetUnicodeCategory(rune) is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.EnclosingMark) continue;

            if (Rune.IsLetterOrDigit(rune)) Append(builder, Rune.ToLowerInvariant(rune));
            else if (separator is { } value) builder.Append(value);
        }

        return builder.ToString();
    }

    private static string WellFormed(string? text)
    {
        var builder = new StringBuilder(text?.Length ?? 0);
        foreach (var rune in (text ?? string.Empty).EnumerateRunes()) Append(builder, rune);
        return builder.ToString();
    }

    private static void Append(StringBuilder builder, Rune rune)
    {
        Span<char> buffer = stackalloc char[2];
        builder.Append(buffer[..rune.EncodeToUtf16(buffer)]);
    }
}
