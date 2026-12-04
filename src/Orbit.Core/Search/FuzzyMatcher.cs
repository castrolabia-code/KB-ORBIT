using System.Globalization;
using System.Text;

namespace Orbit.Core.Search;

/// <summary>
/// Scores how well a query matches a candidate. Accent- and case-insensitive.
/// Order of preference: exact &gt; prefix &gt; word-start &gt; substring &gt; acronym/subsequence &gt; one-typo.
/// Returns 0 when there is no reasonable match.
/// </summary>
public static class FuzzyMatcher
{
    public static double Score(string query, string candidate)
    {
        var q = Normalize(query);
        var c = Normalize(candidate);
        if (q.Length == 0 || c.Length == 0)
        {
            return 0;
        }
        if (c == q) return 1000;
        if (c.StartsWith(q, StringComparison.Ordinal)) return 900 - Math.Min(100, c.Length - q.Length);

        var words = c.Split([' ', '-', '_', '.', '(', ')'], StringSplitOptions.RemoveEmptyEntries);
        if (words.Any(w => w.StartsWith(q, StringComparison.Ordinal))) return 800 - Math.Min(100, c.Length - q.Length);

        var idx = c.IndexOf(q, StringComparison.Ordinal);
        if (idx >= 0) return 650 - Math.Min(150, idx * 5);

        var acronym = new string(words.Select(w => w[0]).ToArray());
        if (acronym.StartsWith(q, StringComparison.Ordinal)) return 600;

        if (q.Length >= 2 && IsSubsequence(q, c)) return 400 - Math.Min(200, c.Length - q.Length);

        if (q.Length >= 4)
        {
            // Tolerate a single typo against any word prefix of similar length.
            foreach (var w in words)
            {
                var prefix = w.Length > q.Length ? w[..q.Length] : w;
                if (Math.Abs(prefix.Length - q.Length) <= 1 && OsaDistance(q, prefix) <= 1)
                {
                    return 300;
                }
            }
        }
        return 0;
    }

    public static string Normalize(string s)
    {
        var d = s.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(d.Length);
        foreach (var ch in d)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
            {
                sb.Append(ch);
            }
        }
        return sb.ToString().Normalize(NormalizationForm.FormC);
    }

    private static bool IsSubsequence(string q, string c)
    {
        var i = 0;
        foreach (var ch in c)
        {
            if (i < q.Length && q[i] == ch) i++;
        }
        return i == q.Length;
    }

    /// <summary>Optimal string alignment distance (Damerau-Levenshtein with adjacent transpositions).</summary>
    public static int OsaDistance(string a, string b)
    {
        var d = new int[a.Length + 1, b.Length + 1];
        for (var i = 0; i <= a.Length; i++) d[i, 0] = i;
        for (var j = 0; j <= b.Length; j++) d[0, j] = j;
        for (var i = 1; i <= a.Length; i++)
        {
            for (var j = 1; j <= b.Length; j++)
            {
                var cost = a[i - 1] == b[j - 1] ? 0 : 1;
                d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + cost);
                if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1])
                {
                    d[i, j] = Math.Min(d[i, j], d[i - 2, j - 2] + 1);
                }
            }
        }
        return d[a.Length, b.Length];
    }
}
