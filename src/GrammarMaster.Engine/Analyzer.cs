using GrammarMaster.Engine.Nlp;
namespace GrammarMaster.Engine;

public enum Confidence { High, Medium, Low }
public sealed record WordInfo(string Text, string PartOfSpeech, string Role, Confidence Confidence);
public sealed record ClauseInfo(string Kind, string Text, string? Subject, string? VerbGroup, string? Tense, string? Voice, Confidence Confidence);
public sealed record PhraseInfo(string Kind, string Text, string Head);
public sealed record SentenceAnalysis(string Text, string Purpose, string Structure, IReadOnlyList<ClauseInfo> Clauses, IReadOnlyList<PhraseInfo> Phrases, IReadOnlyList<WordInfo> Words, Confidence Overall, IReadOnlyList<string> Cautions);

/// <summary>Turns parser output into terms a learner knows, together with an honest confidence level.</summary>
public sealed class SentenceAnalyzer(NlpPipeline nlp)
{
    public const int MaxCharacters = 5000;
    public List<SentenceAnalysis> Analyze(string text) => [.. nlp.Analyze(text.Length > MaxCharacters ? text[..MaxCharacters] : text).Where(s => s.Words.Any(w => char.IsLetter(w.Text[0]))).Select(One)];

    // Thresholds follow the measured accuracy bands in documentation/NLP.md.
    static Confidence Band(Word w) => w.ArcMargin >= 40 && w.TagMargin >= 12 ? Confidence.High : w.ArcMargin >= 8 && w.TagMargin >= 4 ? Confidence.Medium : Confidence.Low;
    static bool Finite(Word w) => w.Tag is "VBZ" or "VBP" or "VBD" or "MD";
    static bool Is(Word w, string l) => w.Label == l || w.Label.StartsWith(l + ":");
    static readonly string[] ClauseLabels = ["root", "advcl", "acl", "acl:relcl", "ccomp", "csubj", "parataxis", "conj", "xcomp"];

    static SentenceAnalysis One(Sentence s)
    {
        var heads = s.Words.Where(w => IsClauseHead(s, w)).ToList(); var clauses = heads.Select(h => Clause(s, h, heads)).ToList();
        int main = clauses.Count(c => c.Kind is "Independent clause"); bool sub = clauses.Any(c => c.Kind.StartsWith("Dependent"));
        string structure = main == 0 ? "Fragment or minor sentence (no complete independent clause was found)" : (main > 1, sub) switch { (true, true) => "Compound-complex", (true, false) => "Compound", (false, true) => "Complex", _ => "Simple" };
        var words = s.Words.Where(w => w.Tag.Length > 0 && char.IsLetterOrDigit(w.Tag[0]) || w.Tag is "PRP$" or "WP$").Select(w => new WordInfo(w.Text, Pos(s, w), Role(s, w), Band(w))).ToList();
        var bands = s.Words.Where(w => !Is(w, "punct")).Select(Band).ToList(); double low = bands.Count == 0 ? 1 : bands.Count(b => b == Confidence.Low) / (double)bands.Count;
        var overall = low == 0 && bands.Count(b => b == Confidence.High) * 10 >= bands.Count * 7 ? Confidence.High : low <= 0.2 ? Confidence.Medium : Confidence.Low;
        var notes = new List<string>();
        if (s.Words.Count > 40) notes.Add("Long sentences are harder to analyze. Try checking one part at a time.");
        if (s.Words.Any(w => w.Tag == "VBG" && Is(w, "amod")) || s.Words.Any(w => w.Label is "nmod" && w.TagMargin < 3)) notes.Add("Some words here can be read in more than one way. The analysis shows only the most likely reading.");
        if (low > 0) notes.Add("Words marked “Low” are guesses. Compare them with the lessons before you rely on them.");
        return new(s.Text, Purpose(s), structure, clauses, Phrases(s), words, overall, notes);
    }

    static bool IsClauseHead(Sentence s, Word w)
    {
        if (w.Label == "xcomp") return w.Tag.StartsWith("VB");
        if (!ClauseLabels.Contains(w.Label)) return false; if (w.Label == "root") return HasVerb(s, w);
        bool subj = s.Children(w.Index).Any(c => Is(c, "nsubj") || c.Label == "expl" || Is(c, "csubj"));
        return w.Label is "conj" or "parataxis" ? HasVerb(s, w) && subj : HasVerb(s, w);
    }
    static bool HasVerb(Sentence s, Word w) => w.Tag.StartsWith("VB") || w.Tag == "MD" || s.Children(w.Index).Any(c => c.Label == "cop" || Is(c, "aux"));
    static List<Word> Group(Sentence s, Word h) => [.. s.Children(h.Index).Where(c => Is(c, "aux") || c.Label == "cop" || (c.Lower is "not" or "n't" or "n’t") && Is(c, "advmod")).Concat(h.Tag.StartsWith("VB") || h.Tag == "MD" ? [h] : []).OrderBy(w => w.Index)];

    static ClauseInfo Clause(Sentence s, Word h, List<Word> heads)
    {
        var group = Group(s, h); bool finite = group.Any(Finite) || (h.Label == "root" && h.Tag == "VB");
        var subj = s.Children(h.Index).FirstOrDefault(c => Is(c, "nsubj") || Is(c, "csubj")); var expl = s.Children(h.Index).FirstOrDefault(c => c.Label == "expl");
        var mark = s.Children(h.Index).FirstOrDefault(c => c.Label == "mark"); var top = h; while (top.Label == "conj" && top.Head >= 0) top = s.Words[top.Head];
        string kind = top.Label switch
        {
            "root" or "parataxis" when finite => "Independent clause",
            "root" or "parataxis" => "Verb phrase without a finite verb",
            "acl:relcl" => "Dependent clause (relative)",
            "advcl" or "advcl:relcl" => finite ? "Dependent clause (adverbial)" : "Non-finite clause (adverbial)",
            "ccomp" or "csubj" => finite ? "Dependent clause (noun clause)" : "Non-finite clause (used as a noun)",
            "acl" => finite ? "Dependent clause (noun complement)" : "Non-finite clause (modifies a noun)",
            _ => "Non-finite clause (complement)"
        };
        var inner = heads.Where(o => o != h && Below(s, o, h)).SelectMany(o => s.Subtree(o.Index)).ToHashSet();
        var span = s.Subtree(h.Index).Where(i => !inner.Contains(i)).ToList(); while (span.Count > 0 && s.Words[span[0]].Tag is "," or ":" or "CC" or "``") span.RemoveAt(0); while (span.Count > 0 && Is(s.Words[span[^1]], "punct")) span.RemoveAt(span.Count - 1);
        var parts = group.Append(h); var conf = (Confidence)parts.Append(subj ?? h).Max(w => (int)Band(w));
        string? subject = subj is not null ? s.Span(s.Subtree(subj.Index).Where(i => !inner.Contains(i))) : expl?.Text ?? (h.Label == "root" && h.Tag == "VB" ? "(you, understood)" : null);
        if (mark is not null) kind += $", introduced by “{mark.Lower}”";
        return new(kind, s.Span(span), subject, group.Count == 0 ? null : s.Span(group.Select(g => g.Index)), group.Count == 0 ? null : Tense(group, h), Voice(s, h), conf);
    }
    static bool Below(Sentence s, Word a, Word b) { for (int i = a.Head, n = 0; i >= 0 && n++ < s.Words.Count; i = s.Words[i].Head) if (i == b.Index) return true; return false; }

    static string? Voice(Sentence s, Word h) => !h.Tag.StartsWith("VB") ? null : s.Children(h.Index).Any(c => c.Label == "aux:pass") ? "Passive" : h.Tag == "VBN" && !s.Children(h.Index).Any(c => c.Label == "aux") ? "Past participle, usually passive in meaning" : "Active";
    static string Tense(List<Word> g, Word h)
    {
        var v = g.Where(w => w.Lower is not ("not" or "n't" or "n’t")).ToList(); var first = v[0];
        bool passive = v.Any(w => w.Label == "aux:pass"); var body = passive ? v.Where(w => w.Label != "aux:pass").ToList() : v;
        bool perfect = v.Any(w => w.Label == "aux" && Morphology.VerbLemma(w.Lower) == "have" || w.Label == "aux" && w.Lower is "'d" && h.Tag == "VBN" && !passive); bool prog = v.Any(w => w.Label == "aux" && Morphology.VerbLemma(w.Lower) == "be") || passive && v.Any(w => w.Lower == "being");
        string aspect = (perfect, prog) switch { (true, true) => " perfect progressive", (true, false) => " perfect", (false, true) => " progressive (continuous)", _ => "" };
        if (first.Tag == "MD") return (first.Lower is "will" or "'ll" or "’ll" or "shall" ? "Future with “will/shall”" : $"Modal ({first.Lower})") + aspect;
        if (first.Tag == "VBD") return aspect == "" ? "Past simple" : "Past" + aspect; if (first.Tag is "VBZ" or "VBP") return aspect == "" ? "Present simple" : "Present" + aspect;
        return first.Tag switch { "VB" => h.Label == "root" ? "Imperative or base form" : "Infinitive or base form", "VBG" => "-ing form", "VBN" => "Past participle", _ => "Not determined" };
    }
    static string Purpose(Sentence s)
    {
        var w = s.Words; string end = w.LastOrDefault(x => x.Text is "." or "?" or "!")?.Text ?? ""; var root = w.FirstOrDefault(x => x.Label == "root");
        if (end == "?") return w[0].Tag.StartsWith('W') ? "Interrogative (wh-question)" : w[0].Tag is "MD" or "VBZ" or "VBP" or "VBD" ? "Interrogative (yes/no question)" : "Interrogative";
        if (w[0].Lower is "what" or "how" && end == "!") return "Exclamatory";
        if (root is { Tag: "VB" } && !s.Children(root.Index).Any(c => Is(c, "nsubj"))) return "Imperative"; return "Declarative";
    }
    static List<PhraseInfo> Phrases(Sentence s)
    {
        var res = new List<(int, PhraseInfo)>();
        foreach (var w in s.Words)
        {
            if (w.Tag.StartsWith("NN") && !Is(w, "compound") && !Is(w, "flat"))
            {
                var sub = s.Subtree(w.Index); var case_ = s.Children(w.Index).Where(c => c.Label == "case" && c.Index < w.Index && c.Tag != "POS").ToList();
                var np = sub.Where(i => { var x = s.Words[i]; if (Is(x, "punct") && (i == sub[0] || i == sub[^1])) return false; for (var y = x; y.Index != w.Index; y = s.Words[y.Head]) if (y.Head == w.Index && (y.Label is "case" && y.Index < w.Index || y.Label is "cop" or "mark" or "cc" or "conj" || Is(y, "nsubj") || Is(y, "aux") || Is(y, "advcl") || Is(y, "obl") || Is(y, "punct") || Is(y, "advmod") || Is(y, "parataxis"))) return false; return true; }).ToList();
                if (np.Count > 1) res.Add((np[0], new("Noun phrase", s.Span(np), w.Text)));
                if (case_.Count > 0) res.Add((case_[0].Index, new("Prepositional phrase", s.Span(case_.Select(c => c.Index).Concat(np).Order()), case_[0].Text)));
            }
            if (w.Tag.StartsWith("VB") && !Is(w, "aux") && w.Label != "cop" && Group(s, w) is { Count: > 1 } g) res.Add((g[0].Index, new("Verb phrase (verb and auxiliaries)", s.Span(g.Select(x => x.Index)), w.Text)));
        }
        return [.. res.OrderBy(r => r.Item1).Select(r => r.Item2).DistinctBy(p => (p.Kind, p.Text))];
    }

    static string Pos(Sentence s, Word w) => w.Tag switch
    {
        "NN" => "Noun (singular or uncountable)", "NNS" => "Noun (plural)", "NNP" or "NNPS" => "Proper noun",
        "PRP" => w.Lower.EndsWith("self") || w.Lower.EndsWith("selves") ? "Pronoun (reflexive)" : "Pronoun (personal)", "PRP$" => "Determiner (possessive)", "WP" => "Pronoun (question or relative)", "WP$" => "Determiner (whose)", "WDT" => "Relative or question word", "WRB" => "Adverb (question or relative)",
        "DT" => w.Lower is "a" or "an" or "the" ? "Article" : Is(w, "det") ? "Determiner" : "Pronoun", "PDT" => "Predeterminer", "CD" => "Numeral", "EX" => "Existential there", "POS" => "Possessive ending",
        "JJ" => "Adjective", "JJR" => "Adjective (comparative)", "JJS" => "Adjective (superlative)", "RB" => "Adverb", "RBR" => "Adverb (comparative)", "RBS" => "Adverb (superlative)", "RP" => "Particle",
        "IN" => w.Label == "mark" ? "Subordinating conjunction" : "Preposition", "TO" => w.Label == "case" ? "Preposition" : "Infinitive marker", "CC" => "Coordinating conjunction", "UH" => "Interjection", "MD" => "Modal verb",
        "VB" => Aux(w) + " (base form)", "VBZ" => Aux(w) + " (present, third-person singular)", "VBP" => Aux(w) + " (present)", "VBD" => Aux(w) + " (past)", "VBG" => Aux(w) + " (-ing form)", "VBN" => Aux(w) + " (past participle)", _ => "Other"
    };
    static string Aux(Word w) => Is(w, "aux") ? "Auxiliary verb" : w.Label == "cop" ? "Linking verb" : "Verb";
    static string Role(Sentence s, Word w)
    {
        string head = w.Head >= 0 ? $" “{s.Words[w.Head].Text}”" : ""; string l = w.Label;
        if (l == "advmod" && w.Lower is "not" or "n't" or "n’t") return "Makes the verb negative";
        return l switch
        {
            "root" => w.Tag.StartsWith("VB") ? "Main verb of the sentence" : "Center of the predicate (complement)", "nsubj" => "Subject of" + head, "nsubj:pass" => "Subject of the passive verb" + head, "obj" => "Direct object of" + head, "iobj" => "Indirect object of" + head,
            "obl" or "obl:unmarked" => "Part of an adverbial of" + head, "obl:agent" => "Agent (the doer) of" + head, "nmod" => "Part of a phrase that modifies" + head, "nmod:poss" => "Possessor of" + head, "amod" => "Modifies" + head, "det" or "det:predet" => "Determines" + head, "nummod" => "Gives the number of" + head,
            "advmod" => "Adverb modifying" + head, "aux" => "Helps the verb" + head, "aux:pass" => "Forms the passive of" + head, "cop" => "Links the subject to" + head, "case" => w.Tag == "POS" ? "Marks possession" : "Introduces the phrase with" + head, "mark" => "Introduces the clause with" + head, "cc" or "cc:preconj" => "Joins elements", "conj" => "Coordinated with" + head,
            "advcl" or "advcl:relcl" => "Head of an adverbial clause", "acl" => "Head of a clause that modifies" + head, "acl:relcl" => "Head of a relative clause about" + head, "ccomp" => "Head of a noun clause, complement of" + head, "xcomp" => "Complement of" + head, "csubj" => "Head of a clause used as the subject", "compound" => "First part of a compound with" + head, "compound:prt" => "Particle of the phrasal verb" + head,
            "flat" => "Part of a name or fixed expression", "fixed" => "Part of a fixed expression", "expl" => "Fills the subject position (dummy subject)", "appos" => "Renames" + head, "discourse" => "Discourse marker", "vocative" => "Addresses someone", "parataxis" => "Loosely attached clause or comment", _ => "Relation not determined"
        };
    }
}
