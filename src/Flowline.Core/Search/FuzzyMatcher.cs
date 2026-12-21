namespace Flowline.Core.Search;

/// <summary>Typo-tolerant app matching: prefix > word-start > initials > substring > subsequence > edit distance.</summary>
public static class FuzzyMatcher
{
    public static int Score(string label, string query)
    {
        if (string.IsNullOrWhiteSpace(query)) return 0;
        var l = label.ToLowerInvariant();
        var q = query.Trim().ToLowerInvariant();
        if (l == q) return 1000;
        if (l.StartsWith(q, StringComparison.Ordinal)) return 900 - Math.Min(l.Length - q.Length, 50);
        var words = l.Split(' ', '-', '_', '.');
        if (words.Any(w => w.StartsWith(q, StringComparison.Ordinal))) return 800;
        var initials = new string(words.Where(w => w.Length > 0).Select(w => w[0]).ToArray());
        if (q.Length > 1 && initials.StartsWith(q, StringComparison.Ordinal)) return 750;
        if (l.Contains(q, StringComparison.Ordinal)) return 600;
        if (IsSubsequence(q, l)) return 400 - Math.Min(l.Length, 100);
        if (q.Length >= 3)
        {
            var prefix = l.Length > q.Length ? l[..q.Length] : l;
            var d = Levenshtein(prefix, q);
            if (d <= (q.Length >= 6 ? 2 : 1)) return 300 - d * 50;
        }
        return 0;
    }

    public static IEnumerable<T> Rank<T>(IEnumerable<T> items, Func<T, string> label, string query, int max = 12) =>
        items.Select(i => (i, s: Score(label(i), query))).Where(x => x.s > 0)
             .OrderByDescending(x => x.s).ThenBy(x => label(x.i), StringComparer.OrdinalIgnoreCase)
             .Take(max).Select(x => x.i);

    private static bool IsSubsequence(string q, string l)
    {
        int i = 0;
        foreach (var c in l) if (i < q.Length && c == q[i]) i++;
        return i == q.Length;
    }

    public static int Levenshtein(string a, string b)
    {
        var prev = new int[b.Length + 1];
        var cur = new int[b.Length + 1];
        for (int j = 0; j <= b.Length; j++) prev[j] = j;
        for (int i = 1; i <= a.Length; i++)
        {
            cur[0] = i;
            for (int j = 1; j <= b.Length; j++)
                cur[j] = Math.Min(Math.Min(cur[j - 1] + 1, prev[j] + 1), prev[j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
            (prev, cur) = (cur, prev);
        }
        return prev[b.Length];
    }
}
