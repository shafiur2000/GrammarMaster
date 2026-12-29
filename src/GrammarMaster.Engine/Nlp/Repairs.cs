namespace GrammarMaster.Engine.Nlp;

/// <summary>
/// Small, rule-based corrections to typical slips of the statistical models. The training text has few very short sentences, so "Dogs bark."
/// can come out without a verb. A repaired word gets a margin of zero, which the interface shows as low confidence.
/// </summary>
public static class Repairs
{
    static readonly HashSet<string> Marks = ["because", "if", "although", "though", "when", "while", "since", "unless", "after", "before", "once", "until", "whenever", "whereas"];
    static bool Verb(string t) => t.StartsWith("VB") || t == "MD";

    static string? VerbTag(string w, string? before, string beforeTag)
    {
        if (!w.All(char.IsAsciiLetterLower)) return null; string b = Morphology.VerbLemma(w); if (!Morphology.IsVerbBase(b)) return null;
        bool plural = beforeTag is "NNS" or "NNPS" || before is "i" or "you" or "we" or "they";
        if (w == b) return Morphology.Irregular.TryGetValue(b, out var same) && same.Past.Contains(b) && !plural ? "VBD" : plural ? "VBP" : null;
        if (Morphology.Past(b) == w || Morphology.Irregular.TryGetValue(b, out var v) && v.Past.Contains(w)) return "VBD";
        return Morphology.ThirdPerson(b) == w && !plural ? "VBZ" : null;
    }

    public static void Tags(IReadOnlyList<string> words, (string Tag, float Margin)[] t)
    {
        int n = words.Count; if (n < 3) return; string L(int i) => words[i].ToLowerInvariant();
        for (int i = 1; i < n; i++) // "She sings" is never pronoun + noun
            if (t[i].Tag is "NNS" or "NN" && L(i - 1) is "he" or "she" or "they" or "we" or "i" && t[i - 1].Tag == "PRP" && t[i].Margin < 5 && VerbTag(words[i], L(i - 1), "PRP") is { } g) t[i] = (g, 0);
        if (n > 12 || words[^1] is not ("." or "!") || t.Any(x => Verb(x.Tag))) return;
        for (int i = 1; i < n - 1; i++)
        {
            string p = t[i - 1].Tag; if (i == 1 && p is "NNP" or "NNPS" && L(0).EndsWith('s') && Morphology.IsNounBase(Morphology.Singular(L(0))) && Morphology.Singular(L(0)) != L(0)) p = "NNS";
            if (!(p.StartsWith("NN") || p == "PRP") || !(t[i].Tag.StartsWith("NN") || t[i].Tag is "RB" or "JJ" or "IN") || Morphology.Count(words[i], "VB") == 0) continue;
            if (VerbTag(words[i], L(i - 1), p) is not { } tag) continue;
            t[i] = (tag, 0); if (p != t[i - 1].Tag) t[i - 1] = (p, 0); return;
        }
    }

    public static void Arcs(IReadOnlyList<string> words, (string Tag, float Margin)[] t, (int Head, string Label, float Margin)[] a)
    {
        int n = words.Count; int root = Array.FindIndex(a, x => x.Head == 0); if (root < 0) return;
        // "Because it was late, we went home": the clause after the comma is the main one. Heads are 1-based, 0 is the root.
        int mark = Array.FindIndex(a, x => x.Head == root + 1 && x.Label == "mark");
        if (mark >= 0 && mark < root && Marks.Contains(words[mark].ToLowerInvariant()) && (mark == 0 || a[..mark].All(x => x.Head == root + 1)))
        {
            int main = Array.FindIndex(a, root + 1, x => x.Head == root + 1 && x.Label == "parataxis");
            if (main > 0 && a[..main].Any(x => x.Head == main + 1 && x.Label.StartsWith("nsubj")))
            {
                a[main] = (0, "root", 0); a[root] = (main + 1, "advcl", 0);
                for (int i = main + 1; i < n; i++) if (a[i].Head == root + 1) a[i].Head = main + 1;
            }
        }
        // A participle with its own subject and no auxiliary is a past tense form.
        for (int i = 0; i < n; i++)
            if (t[i].Tag == "VBN" && a.Any(x => x.Head == i + 1 && x.Label == "nsubj") && !a.Any(x => x.Head == i + 1 && x.Label.StartsWith("aux")) && Morphology.VerbLemma(words[i].ToLowerInvariant()) is var b && (Morphology.Past(b) == words[i].ToLowerInvariant())) t[i] = ("VBD", 0);
    }
}
