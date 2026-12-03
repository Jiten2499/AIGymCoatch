using System.Globalization;
using System.Text;

namespace LifeFitAI.Application.Fitness.ExerciseLibrary;

/// <summary>
/// Normalization used by the exercise library importer. <see cref="Normalize"/> is the stored form.
/// <see cref="MatchKey"/> and <see cref="TokenSetKey"/> are computed at match time only and are never persisted.
/// </summary>
public static class ExerciseNameNormalizer
{
    /// <summary>Lower-case, remove diacritics and apostrophes, turn other punctuation into spaces, and collapse whitespace.</summary>
    public static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var decomposed = value.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var character in decomposed)
        {
            var category = CharUnicodeInfo.GetUnicodeCategory(character);
            if (category == UnicodeCategory.NonSpacingMark || character is '\'' or '\u2019' or '\u2018' or '`')
            {
                continue;
            }

            builder.Append(char.IsLetterOrDigit(character) ? char.ToLowerInvariant(character) : ' ');
        }

        return string.Join(' ', builder.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    /// <summary>Normalized text with simple plural and possessive endings removed, so "Triceps" equals "Tricep" and "Child's" equals "Child".</summary>
    public static string MatchKey(string? value) => string.Join(' ', Tokens(value));

    /// <summary>Order-independent form of <see cref="MatchKey"/>.</summary>
    public static string TokenSetKey(string? value) =>
        string.Join(' ', Tokens(value).Distinct(StringComparer.Ordinal).OrderBy(token => token, StringComparer.Ordinal));

    public static IReadOnlyList<string> Tokens(string? value) =>
        Normalize(value).Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(Singular).ToArray();

    /// <summary>
    /// Returns the full name plus the text outside and inside a trailing parenthetical, for example
    /// "Pec Fly (Machine Chest Fly)" yields the full name, "Pec Fly" and "Machine Chest Fly".
    /// </summary>
    public static IReadOnlyList<string> Variants(string? value)
    {
        var results = new List<string>();
        Add(results, value);
        if (string.IsNullOrWhiteSpace(value))
        {
            return results;
        }

        var open = value.IndexOf('(', StringComparison.Ordinal);
        var close = value.LastIndexOf(')');
        if (open >= 0 && close > open)
        {
            Add(results, value[..open] + " " + value[(close + 1)..]);
            Add(results, value[(open + 1)..close]);
        }

        return results;
    }

    public static string Slugify(string? value) => Normalize(value).Replace(' ', '-');

    private static void Add(List<string> results, string? candidate)
    {
        var key = MatchKey(candidate);
        if (key.Length > 0 && !results.Contains(key, StringComparer.Ordinal))
        {
            results.Add(key);
        }
    }

    private static string Singular(string token)
    {
        if (token.Length > 3 && token.EndsWith('s') && !token.EndsWith("ss", StringComparison.Ordinal))
        {
            return token[..^1];
        }

        return token;
    }
}
