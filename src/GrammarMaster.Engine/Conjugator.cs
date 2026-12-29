using System.Text.RegularExpressions;
namespace GrammarMaster.Engine;

public sealed record PrincipalParts(string Base, string ThirdPerson, string Past, string Participle, string Ing);
/// <param name="Rest">Words after the verb, such as the particle of a phrasal verb: " up" in "give up".</param>
public sealed record VerbEntry(PrincipalParts Parts, string Rest, bool Irregular, bool Known, string[] OtherPast, string[] OtherParticiple, string[] AlsoFormOf);
public sealed record VerbTense(string TopicId, string Name, bool Be, bool Have, string Time);

/// <summary>Builds the forms and tenses of a verb from the inflection rules and the irregular table. Nothing here is guessed by a model.</summary>
public static class Conjugator
{
    public const int MaxLength = 60;
    public static readonly string[] Subjects = ["I", "you", "he", "she", "it", "we", "they"];
    public static readonly IReadOnlyList<VerbTense> Tenses =
    [
        new("tense-present-simple", "Present simple", false, false, "present"), new("tense-present-continuous", "Present continuous", true, false, "present"), new("tense-present-perfect", "Present perfect", false, true, "present"), new("tense-present-perfect-continuous", "Present perfect continuous", true, true, "present"),
        new("tense-past-simple", "Past simple", false, false, "past"), new("tense-past-continuous", "Past continuous", true, false, "past"), new("tense-past-perfect", "Past perfect", false, true, "past"), new("tense-past-perfect-continuous", "Past perfect continuous", true, true, "past"),
        new("future-forms", "Future with will", false, false, "future"), new("future-continuous-perfect", "Future continuous", true, false, "future"), new("future-continuous-perfect", "Future perfect", false, true, "future"), new("future-continuous-perfect", "Future perfect continuous", true, true, "future")
    ];
    static readonly HashSet<string> Modals = ["can", "could", "may", "might", "must", "shall", "should", "will", "would", "ought", "cannot"];
    static readonly Regex Prefix = new("^(re|out|over|un|mis|fore|under|inter)(.{3,})$");
    static readonly HashSet<string> RegularAnyway = ["relay", "outfit", "underlet"];

    public static bool IsModal(string text) => Modals.Contains(Clean(text).Split(' ')[0]);
    static string Clean(string s) { s = Regex.Replace(s.Trim().ToLowerInvariant().Replace('’', '\''), @"\s+", " "); return s.StartsWith("to ") && s.Length > 3 ? s[3..] : s; }

    /// <summary>Finds the verb in any of its forms ("went", "gave up"). Returns null when the text cannot be a verb.</summary>
    public static VerbEntry? Find(string text)
    {
        var s = Clean(text); if (s.Length is 0 or > MaxLength || !Regex.IsMatch(s, "^[a-z]+(-[a-z]+)?( [a-z]+){0,3}$")) return null;
        var first = s.Split(' ')[0]; var rest = s[first.Length..]; var v = first switch { "am" or "is" or "are" or "was" or "were" or "been" or "being" => "be", "has" or "had" or "having" => "have", _ when IngForms.Value.TryGetValue(first, out var b) => b, _ when Regular(first) is { } r => r, _ when Morphology.IsVerbBase(first) || Compound(first) is not null => first, _ => Lemma(first) };
        if (v.Length < 2 || !Regex.IsMatch(v, "[aeiouy]")) return null; var irregular = Morphology.Irregular.GetValueOrDefault(v) ?? Compound(v);
        var parts = new PrincipalParts(v, Morphology.ThirdPerson(v), irregular?.Past[0] ?? Morphology.Past(v), irregular?.Participle[0] ?? Morphology.Participle(v), Morphology.Ing(v));
        var also = Morphology.Irregular.Values.Where(i => i.Base != v && (i.Past.Contains(first) || i.Participle.Contains(first))).Select(i => i.Base).ToArray();
        return new(parts, rest, irregular is not null, irregular is not null || Morphology.IsVerbBase(v), irregular?.Past[1..] ?? [], irregular?.Participle[1..] ?? [], also);
    }
    /// <summary>The -ing forms that cannot be traced back by cutting off the ending, or that look like a verb of their own.</summary>
    static readonly Lazy<Dictionary<string, string>> IngForms = new(() => Morphology.Irregular.Keys.Concat(["die", "tie", "untie", "belie"]).ToDictionary(Morphology.Ing, v => v));
    /// <summary>The known verb that has exactly this regular form: "hoping" belongs to "hope," not to "hop."</summary>
    static string? Regular(string f)
    {
        if (Morphology.Irregular.ContainsKey(f)) return null; var m = Regex.Match(f, "^(.{2,}?)(ing|ied|ies|ed|es|s)$"); if (!m.Success) return null; var s = m.Groups[1].Value;
        string[] bases = m.Groups[2].Value[0] == 'i' && m.Groups[2].Value != "ing" ? [s + "y", s + "ie"] : s.Length > 2 && s[^1] == s[^2] ? [s + "e", s, s[..^1]] : [s + "e", s];
        return bases.FirstOrDefault(b => Morphology.IsVerbBase(b) && (Morphology.ThirdPerson(b) == f || Morphology.Past(b) == f || Morphology.Ing(b) == f));
    }
    static string Lemma(string f)
    {
        if (Regex.Match(f, "^(.+ic)k(ing|ed)$") is { Success: true } k && Morphology.IsVerbBase(k.Groups[1].Value)) return k.Groups[1].Value;
        // Forms of compounds that the table does not list, such as "rewrote" and "misheard".
        if (Prefix.Match(f) is { Success: true } m) foreach (var i in Morphology.Irregular.Values) if (i.Past.Contains(m.Groups[2].Value) || i.Participle.Contains(m.Groups[2].Value)) return m.Groups[1].Value + i.Base;
        return Morphology.VerbLemma(f);
    }
    static IrregularVerb? Compound(string v) => !Morphology.Irregular.ContainsKey(v) && !RegularAnyway.Contains(v) && Prefix.Match(v) is { Success: true } m && Morphology.Irregular.TryGetValue(m.Groups[2].Value, out var i) ? new(v, [.. i.Past.Select(x => m.Groups[1].Value + x)], [.. i.Participle.Select(x => m.Groups[1].Value + x)]) : null;

    /// <summary>"Be" has no usual perfect continuous ("has been being").</summary>
    public static bool IsUsual(VerbEntry v, VerbTense t) => !(v.Parts.Base == "be" && t.Be && (t.Have || t.Time == "future"));

    /// <param name="kind">'+' for a statement, '-' for a negative, '?' for a question.</param>
    public static string Build(VerbEntry v, VerbTense t, string subject, char kind, bool contracted = false)
    {
        var p = v.Parts; bool third = subject is "he" or "she" or "it", plural = subject is "you" or "we" or "they";
        string Am(bool past) => past ? plural ? "were" : "was" : subject == "I" ? "am" : plural ? "are" : "is"; string Has(bool past) => past ? "had" : third ? "has" : "have"; bool pastTime = t.Time == "past";
        // The first auxiliary moves in a question and takes "not"; the words after it stay.
        string aux; string main;
        if (t.Time == "future") { aux = "will"; main = (t.Have ? "have " : "") + (t.Be ? t.Have ? "been " + p.Ing : "be " + p.Ing : t.Have ? p.Participle : p.Base); }
        else if (t.Have) { aux = Has(pastTime); main = t.Be ? "been " + p.Ing : p.Participle; }
        else if (t.Be) { aux = Am(pastTime); main = p.Ing; }
        else if (p.Base == "be") { aux = Am(pastTime); main = ""; }
        else if (kind == '+') { aux = ""; main = pastTime ? p.Past : third ? p.ThirdPerson : p.Base; }
        else { aux = pastTime ? "did" : third ? "does" : "do"; main = p.Base; }
        main = (main + v.Rest).Trim(); string Join(params string[] w) => string.Join(' ', w.Where(x => x.Length > 0)); string S = char.ToUpperInvariant(subject[0]) + subject[1..];
        if (kind == '?') return char.ToUpperInvariant(aux[0]) + Join(aux[1..], subject, main) + "?";
        if (kind == '-') return !contracted ? Join(S, aux, "not", main) : aux == "am" ? Join(S + "'m", "not", main) : Join(S, aux == "will" ? "won't" : aux + "n't", main);
        return !contracted || aux is "" or "was" or "were" ? Join(S, aux, main) : Join(S + aux switch { "am" => "'m", "is" or "has" => "'s", "are" => "'re", "have" => "'ve", "had" => "'d", _ => "'ll" }, main);
    }
}
