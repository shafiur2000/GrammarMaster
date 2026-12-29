using System.Reflection;
namespace GrammarMaster.Engine.Nlp;

/// <summary>One analyzed word. Head is a 0-based index, or -1 for the root of the sentence.</summary>
public sealed record Word(int Index, Token Token, string Tag, float TagMargin, int Head, string Label, float ArcMargin)
{
    public string Lower => Token.Lower;
    public string Text => Token.Text;
}

public sealed record Sentence(string Source, IReadOnlyList<Word> Words)
{
    public string Text => Words.Count == 0 ? "" : Source[Words[0].Token.Start..Words[^1].Token.End];
    public IEnumerable<Word> Children(int i) => Words.Where(w => w.Head == i);
    /// <summary>All word indexes governed by <paramref name="i"/>, itself included, in order.</summary>
    public List<int> Subtree(int i)
    {
        var r = new List<int>(); var q = new Stack<int>(); q.Push(i);
        while (q.Count > 0) { int x = q.Pop(); r.Add(x); foreach (var c in Children(x)) q.Push(c.Index); }
        r.Sort(); return r;
    }
    public string Span(IEnumerable<int> idx)
    {
        var l = idx.ToList(); if (l.Count == 0) return "";
        var parts = new System.Text.StringBuilder();
        for (int k = 0; k < l.Count; k++)
        {
            if (k > 0) { if (l[k] != l[k - 1] + 1) parts.Append(" … "); else if (Words[l[k]].Token.Start > Words[l[k - 1]].Token.End) parts.Append(' '); }
            parts.Append(Words[l[k]].Text);
        }
        return parts.ToString();
    }
}

/// <summary>Tokenizer, tagger and parser. Models are embedded; loading is lazy and thread-safe.</summary>
public sealed class NlpPipeline
{
    readonly Lazy<Tagger> _tagger = new(() => new Tagger(LoadModel("tagger.bin")));
    readonly Lazy<DependencyParser> _parser = new(() => new DependencyParser(LoadModel("parser.bin")));

    static LinearModel LoadModel(string name)
    {
        using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name) ?? throw new InvalidOperationException($"Language model '{name}' is missing from this build.");
        return LinearModel.Load(s);
    }

    public void Warm() { _ = _tagger.Value; _ = _parser.Value; }

    public static ((string Tag, float Margin)[] Tags, (int Head, string Label, float Margin)[] Arcs) Parse(Tagger tagger, DependencyParser parser, IReadOnlyList<Token> toks)
    {
        string[] words = [.. toks.Select(t => t.Text)]; var tags = tagger.Tag(toks); Repairs.Tags(words, tags);
        (int Head, string Label, float Margin)[] arcs = [.. parser.Parse(words, [.. tags.Select(t => t.Tag)]).Select(x => (x.Head, x.Label, x.Margin))]; Repairs.Arcs(words, tags, arcs);
        return (tags, arcs);
    }

    public List<Sentence> Analyze(string text)
    {
        var result = new List<Sentence>();
        foreach (var toks in Tokenizer.Sentences(text))
        {
            var (tags, arcs) = Parse(_tagger.Value, _parser.Value, toks);
            result.Add(new Sentence(text, [.. toks.Select((t, i) => new Word(i, t, tags[i].Tag, tags[i].Margin, arcs[i].Head - 1, arcs[i].Label, arcs[i].Margin))]));
        }
        return result;
    }
}
