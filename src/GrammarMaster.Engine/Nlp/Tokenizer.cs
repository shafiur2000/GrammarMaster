using System.Text.RegularExpressions;
namespace GrammarMaster.Engine.Nlp;

/// <summary>A token with its character span in the source text.</summary>
public sealed record Token(string Text, int Start, int Length)
{
    public string Lower { get; } = Text.ToLowerInvariant();
    public int End => Start + Length;
}

/// <summary>Splits English text into sentences and tokens, separating contractions the way the UD English treebanks do.</summary>
public static partial class Tokenizer
{
    static readonly HashSet<string> Abbreviations = new(StringComparer.OrdinalIgnoreCase)
    { "mr.", "mrs.", "ms.", "dr.", "prof.", "st.", "jr.", "sr.", "vs.", "etc.", "e.g.", "i.e.", "a.m.", "p.m.", "u.s.", "u.k.", "no.", "inc.", "ltd.", "co.", "jan.", "feb.", "aug.", "sept.", "oct.", "nov.", "dec.", "ph.d.", "b.c.", "a.d.", "approx.", "dept.", "ave." };

    [GeneratedRegex(@"(?:[A-Za-z]\.){2,}|\d+(?:[.,:]\d+)*(?:%|st|nd|rd|th|s|am|pm)?|[A-Za-z]+(?:['’][A-Za-z]+)*(?:-[A-Za-z]+(?:['’][A-Za-z]+)*)*['’]?|\.{3}|…|--|[^\sA-Za-z0-9]|[A-Za-z0-9]+")]
    private static partial Regex Raw();
    [GeneratedRegex(@"^(.+?)(n['’]t|['’](?:s|re|ve|ll|d|m))$", RegexOptions.IgnoreCase)]
    private static partial Regex Contraction();

    public static List<Token> Tokenize(string text)
    {
        var result = new List<Token>();
        foreach (Match m in Raw().Matches(text))
        {
            string t = m.Value; int at = m.Index;
            // A period that belongs to a known abbreviation stays attached to it.
            if (t == "." && result.Count > 0)
            {
                var prev = result[^1];
                if (prev.End == at && Abbreviations.Contains(prev.Text + "."))
                {
                    result[^1] = new Token(prev.Text + ".", prev.Start, prev.Length + 1);
                    continue;
                }
            }
            if (t.Length > 1 && t[^1] is '\'' or '’')
            {
                if (t.Length > 1 && char.IsLetter(t[0]))
                {
                    Split(result, t[..^1], at);
                    result.Add(new Token(t[^1..], at + t.Length - 1, 1));
                    continue;
                }
            }
            Split(result, t, at);
        }
        return result;
    }

    static void Split(List<Token> into, string t, int at)
    {
        var lower = t.ToLowerInvariant();
        if (lower == "cannot") { into.Add(new(t[..3], at, 3)); into.Add(new(t[3..], at + 3, 3)); return; }
        var c = Contraction().Match(t);
        if (c.Success && lower != "o'clock")
        {
            int cut = c.Groups[1].Length;
            Split(into, t[..cut], at);
            into.Add(new Token(t[cut..], at + cut, t.Length - cut));
            return;
        }
        into.Add(new Token(t, at, t.Length));
    }

    /// <summary>Tokenizes text and groups the tokens into sentences.</summary>
    public static List<List<Token>> Sentences(string text)
    {
        var all = Tokenize(text);
        var sentences = new List<List<Token>>(); var cur = new List<Token>();
        for (int i = 0; i < all.Count; i++)
        {
            cur.Add(all[i]);
            bool end = all[i].Text is "." or "!" or "?" or "..." or "…";
            if (!end) { if (i + 1 < all.Count && text.AsSpan(all[i].End, all[i + 1].Start - all[i].End).Count('\n') > 0 && cur.Count > 0) { sentences.Add(cur); cur = []; } continue; }
            while (i + 1 < all.Count && all[i + 1].Text is "\"" or "”" or "’" or "'" or ")" or "!" or "?" && all[i + 1].Start == all[i].End) cur.Add(all[++i]);
            // "Really?" she asked. -> do not split before a lowercase word.
            if (i + 1 < all.Count && char.IsLower(all[i + 1].Text[0]) && cur[^1].Text is "\"" or "”") continue;
            sentences.Add(cur); cur = [];
        }
        if (cur.Count > 0) sentences.Add(cur);
        return sentences;
    }
}
