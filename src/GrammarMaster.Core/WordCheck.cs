using System.Text.RegularExpressions;
namespace GrammarMaster.Core;

public enum WordMark { Right, Wrong, Missing, Extra }
public sealed record WordResult(string Text, WordMark Mark, string? Heard = null);

/// <summary>Compares a sentence with what the learner typed or said, word by word. Capitals and punctuation do not count.</summary>
public static partial class WordCheck
{
    [GeneratedRegex(@"[\p{L}\p{N}]+(?:['’\-][\p{L}\p{N}]+)*")] private static partial Regex Word();
    static List<string> Words(string s) => [.. Word().Matches(s).Select(m => m.Value.Replace('’', '\''))];
    public static List<WordResult> Compare(string expected, string actual)
    {
        List<string> a = Words(expected), b = Words(actual); bool Same(int i, int j) => string.Equals(a[i], b[j], StringComparison.OrdinalIgnoreCase);
        var d = new int[a.Count + 1, b.Count + 1]; for (int i = a.Count; i >= 0; i--) for (int j = b.Count; j >= 0; j--) d[i, j] = i == a.Count ? b.Count - j : j == b.Count ? a.Count - i : Math.Min((Same(i, j) ? 0 : 1) + d[i + 1, j + 1], 1 + Math.Min(d[i + 1, j], d[i, j + 1]));
        var r = new List<WordResult>(); int x = 0, y = 0;
        while (x < a.Count || y < b.Count)
        {
            if (x < a.Count && y < b.Count && d[x, y] == (Same(x, y) ? 0 : 1) + d[x + 1, y + 1]) { r.Add(Same(x, y) ? new(a[x], WordMark.Right) : new(a[x], WordMark.Wrong, b[y])); x++; y++; }
            else if (x < a.Count && d[x, y] == 1 + d[x + 1, y]) r.Add(new(a[x++], WordMark.Missing)); else r.Add(new(b[y++], WordMark.Extra));
        }
        return r;
    }
    /// <summary>The share of the expected words that are right, reduced by extra words.</summary>
    public static double Score(IReadOnlyList<WordResult> r) { int want = r.Count(w => w.Mark != WordMark.Extra); return want == 0 ? 0 : Math.Max(0, (r.Count(w => w.Mark == WordMark.Right) - 0.5 * r.Count(w => w.Mark == WordMark.Extra)) / want); }
}
