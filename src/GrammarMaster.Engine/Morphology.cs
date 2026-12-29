using System.Reflection;
using System.Text.RegularExpressions;
namespace GrammarMaster.Engine;

public sealed record IrregularVerb(string Base, string[] Past, string[] Participle);

/// <summary>Inflection rules plus hand-written irregular tables. Lemma look-up uses a word list derived from UD English EWT.</summary>
public static class Morphology
{
    // base past participle; alternatives separated by "/". American forms come first.
    const string Verbs = """
        arise arose arisen|awake awoke awoken|be was/were been|bear bore borne/born|beat beat beaten|become became become|begin began begun|bend bent bent|bet bet bet|bind bound bound|bite bit bitten|bleed bled bled|blow blew blown|break broke broken|breed bred bred|bring brought brought|broadcast broadcast broadcast|build built built|burn burned/burnt burned/burnt|burst burst burst|buy bought bought|catch caught caught|choose chose chosen|cling clung clung|come came come|cost cost cost|creep crept crept|cut cut cut|deal dealt dealt|dig dug dug|do did done|draw drew drawn|dream dreamed/dreamt dreamed/dreamt|drink drank drunk|drive drove driven|eat ate eaten|fall fell fallen|feed fed fed|feel felt felt|fight fought fought|find found found|flee fled fled|fling flung flung|fly flew flown|forbid forbade forbidden|forecast forecast forecast|foresee foresaw foreseen|forget forgot forgotten/forgot|forgive forgave forgiven|freeze froze frozen|get got gotten/got|give gave given|go went gone|grind ground ground|grow grew grown|hang hung/hanged hung/hanged|have had had|hear heard heard|hide hid hidden|hit hit hit|hold held held|hurt hurt hurt|keep kept kept|kneel knelt/kneeled knelt/kneeled|know knew known|lay laid laid|lead led led|lean leaned/leant leaned/leant|leap leaped/leapt leaped/leapt|learn learned/learnt learned/learnt|leave left left|lend lent lent|let let let|lie lay/lied lain/lied|light lit/lighted lit/lighted|lose lost lost|make made made|mean meant meant|meet met met|mislead misled misled|mistake mistook mistaken|misunderstand misunderstood misunderstood|mow mowed mown/mowed|overcome overcame overcome|overtake overtook overtaken|pay paid paid|prove proved proven/proved|put put put|quit quit quit|read read read|rebuild rebuilt rebuilt|rid rid rid|ride rode ridden|ring rang rung|rise rose risen|run ran run|saw sawed sawn/sawed|say said said|see saw seen|seek sought sought|sell sold sold|send sent sent|set set set|sew sewed sewn/sewed|shake shook shaken|shed shed shed|shine shone/shined shone/shined|shoot shot shot|show showed shown/showed|shrink shrank/shrunk shrunk|shut shut shut|sing sang sung|sink sank/sunk sunk|sit sat sat|sleep slept slept|slide slid slid|sling slung slung|slit slit slit|smell smelled/smelt smelled/smelt|sow sowed sown/sowed|speak spoke spoken|speed sped/speeded sped/speeded|spell spelled/spelt spelled/spelt|spend spent spent|spill spilled/spilt spilled/spilt|spin spun spun|spit spit/spat spit/spat|split split split|spoil spoiled/spoilt spoiled/spoilt|spread spread spread|spring sprang/sprung sprung|stand stood stood|steal stole stolen|stick stuck stuck|sting stung stung|stink stank/stunk stunk|stride strode stridden|strike struck struck/stricken|strive strove/strived striven/strived|swear swore sworn|sweep swept swept|swell swelled swollen/swelled|swim swam swum|swing swung swung|take took taken|teach taught taught|tear tore torn|tell told told|think thought thought|throw threw thrown|thrust thrust thrust|tread trod trodden/trod|undergo underwent undergone|understand understood understood|undertake undertook undertaken|undo undid undone|upset upset upset|wake woke woken|wear wore worn|weave wove woven|weep wept wept|win won won|wind wound wound|withdraw withdrew withdrawn|withhold withheld withheld|withstand withstood withstood|wring wrung wrung|write wrote written
        """;
    public static readonly IReadOnlyDictionary<string, IrregularVerb> Irregular = Verbs.Trim().Split('|').Select(v => v.Trim().Split(' ')).ToDictionary(p => p[0], p => new IrregularVerb(p[0], p[1].Split('/'), p[2].Split('/')));
    public static readonly IReadOnlyDictionary<string, string> IrregularPlurals = """
        man men|woman women|child children|foot feet|tooth teeth|goose geese|mouse mice|ox oxen|person people|knife knives|wife wives|life lives|leaf leaves|loaf loaves|half halves|shelf shelves|wolf wolves|thief thieves|calf calves|scarf scarves|elf elves|self selves|potato potatoes|tomato tomatoes|hero heroes|echo echoes|veto vetoes|sheep sheep|deer deer|fish fish|aircraft aircraft|species species|series series|salmon salmon|criterion criteria|phenomenon phenomena|analysis analyses|crisis crises|thesis theses|hypothesis hypotheses|basis bases|oasis oases|diagnosis diagnoses|parenthesis parentheses|cactus cacti|fungus fungi|nucleus nuclei|stimulus stimuli|alumnus alumni|bacterium bacteria|appendix appendices|index indexes|matrix matrices|vertex vertices|datum data|medium media|quiz quizzes
        """.Trim().Split('|').Select(x => x.Trim().Split(' ')).ToDictionary(x => x[0], x => x[1]);
    static readonly Dictionary<string, string> Singulars = IrregularPlurals.GroupBy(k => k.Value).ToDictionary(g => g.Key, g => g.First().Key);
    static readonly HashSet<string> Doubling = ["admit", "commit", "compel", "control", "equip", "occur", "omit", "patrol", "permit", "prefer", "propel", "rebel", "refer", "regret", "submit", "transfer", "forget", "begin", "forbid", "upset", "quit", "equip", "quiz", "defer", "expel", "excel", "deter", "infer", "emit"];
    static bool Doubles(string v) => Doubling.Contains(v) || (Regex.IsMatch(v, "^[^aeiou]*[aeiou][^aeiouwxy]$") && v.Length > 1);

    public static string ThirdPerson(string v) => v switch { "be" => "is", "have" => "has", "do" => "does", "go" => "goes", "quiz" => "quizzes", _ => AddS(v) };
    static string AddS(string v) => Regex.IsMatch(v, "(s|x|z|ch|sh)$") ? v + "es" : Regex.IsMatch(v, "[^aeiou]y$") ? v[..^1] + "ies" : Regex.IsMatch(v, "[^aeiou]o$") && v is "echo" or "veto" or "undergo" or "undo" or "forego" ? v + "es" : v + "s";
    static string AddEd(string v) => v.EndsWith('e') ? v + "d" : Regex.IsMatch(v, "[^aeiou]y$") ? v[..^1] + "ied" : Regex.IsMatch(v, "ic$") ? v + "ked" : Doubles(v) ? v + v[^1] + "ed" : v + "ed";
    public static string Past(string v) => Irregular.TryGetValue(v, out var i) ? i.Past[0] : AddEd(v);
    public static string Participle(string v) => Irregular.TryGetValue(v, out var i) ? i.Participle[0] : AddEd(v);
    public static string Ing(string v) => v switch { "be" => "being", "lie" => "lying", "die" => "dying", "tie" => "tying", "see" => "seeing", "singe" => "singeing", "dye" => "dyeing", _ => IngRule(v) };
    static string IngRule(string v) => Regex.IsMatch(v, "(ee|ye|oe)$") ? v + "ing" : Regex.IsMatch(v, "[^aeiou]?e$") && v.Length > 2 ? v[..^1] + "ing" : Regex.IsMatch(v, "ic$") ? v + "king" : Doubles(v) ? v + v[^1] + "ing" : v + "ing";
    public static string Plural(string n) => IrregularPlurals.TryGetValue(n, out var p) ? p : Regex.Match(n, "^(.*)(man|woman|child|foot|tooth|knife|wife|shelf)$") is { Success: true } m && n is not ("human" or "german" or "roman") ? m.Groups[1].Value + IrregularPlurals[m.Groups[2].Value] : AddS(n);

    // ---- word list ----
    sealed record Lex(Dictionary<string, List<(string Tag, string Lemma, int N)>> Forms);
    static readonly Lazy<Lex> Words = new(() =>
    {
        using var r = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("lexicon.tsv")!); var d = new Dictionary<string, List<(string, string, int)>>();
        while (r.ReadLine() is { } l) { var p = l.Split('\t'); if (!d.TryGetValue(p[0], out var x)) d[p[0]] = x = []; x.Add((p[1], p[2], int.Parse(p[3]))); }
        return new Lex(d);
    });
    static readonly Lazy<HashSet<string>> VerbBases = new(() => [.. Words.Value.Forms.Values.SelectMany(x => x).Where(x => x.Tag.StartsWith("VB")).Select(x => x.Lemma).Where(v => !SuspectBase(v)), .. Irregular.Keys]);
    // The corpus contains a few slips in which an inflected form is recorded as its own lemma.
    static bool SuspectBase(string v) => v.Length > 3 && v.EndsWith('s') && !v.EndsWith("ss") && (Words.Value.Forms.ContainsKey(v[..^1]) || v.EndsWith("ies"));
    static readonly Lazy<HashSet<string>> NounBases = new(() => [.. Words.Value.Forms.Values.SelectMany(x => x).Where(x => x.Tag.StartsWith("NN")).Select(x => x.Lemma), .. IrregularPlurals.Keys]);
    static readonly Lazy<Dictionary<string, string>> IrrForms = new(() => { var d = new Dictionary<string, string>(); foreach (var v in Irregular.Values) foreach (var f in v.Past.Concat(v.Participle)) if (f != v.Base) d.TryAdd(f, v.Base); foreach (var (f, b) in new[] { ("is", "be"), ("are", "be"), ("am", "be"), ("'s", "be"), ("'re", "be"), ("'m", "be"), ("has", "have"), ("'ve", "have"), ("does", "do"), ("found", "find"), ("lay", "lay"), ("saw", "see"), ("wound", "wind"), ("ground", "grind") }) d[f] = b; return d; });
    public static bool IsVerbBase(string w) => VerbBases.Value.Contains(w);
    public static bool IsNounBase(string w) => NounBases.Value.Contains(w);
    /// <summary>Number of times the word list records this form with a tag that starts with the prefix.</summary>
    public static int Count(string form, string tagPrefix) => Words.Value.Forms.TryGetValue(form, out var l) ? l.Where(x => x.Tag.StartsWith(tagPrefix)).Sum(x => x.N) : 0;

    /// <summary>Base form of a verb, whatever inflected form is given.</summary>
    public static string VerbLemma(string f)
    {
        if (IrrForms.Value.TryGetValue(f, out var b)) return b; if (Irregular.ContainsKey(f)) return f;
        if (Regex.Match(f, "^(.{2,})(ies|ied)$") is { Success: true } y && IsVerbBase(y.Groups[1].Value + "y")) return y.Groups[1].Value + "y";
        foreach (var (suffix, adds) in new (string, string[])[] { ("ing", ["", "e"]), ("ed", ["", "e"]), ("es", ["", "e"]), ("s", [""]) })
        {
            if (!f.EndsWith(suffix) || f.Length - suffix.Length < 2 || f.EndsWith("ss")) continue; var stem = f[..^suffix.Length];
            var cands = adds.Select(a => stem + a).ToList(); if (stem.Length > 2 && stem[^1] == stem[^2]) cands.Insert(stem[^1] is 'l' or 's' or 'z' or 'f' ? 1 : 0, stem[..^1]);
            var hit = cands.FirstOrDefault(c => IsVerbBase(c) && Inflects(c, f, suffix)); if (hit is not null) return hit;
        }
        if (IsVerbBase(f)) return f;
        if (f.EndsWith("ing") && f.Length > 5) { var s = f[..^3]; return s[^1] == s[^2] && s[^1] is not ('l' or 's') ? s[..^1] : s; }
        if (f.EndsWith("ed") && f.Length > 4) { var s = f[..^2]; return s[^1] == s[^2] && s[^1] is not ('l' or 's') ? s[..^1] : s; }
        return f.Length > 3 && f.EndsWith('s') && !f.EndsWith("ss") ? f[..^1] : f;
    }
    static bool Inflects(string b, string f, string s) => s switch { "ing" => Ing(b) == f || b + "ing" == f || b.EndsWith('l') || b.EndsWith('p'), "ed" => AddEd(b) == f || b.EndsWith('l') || b.EndsWith('p'), _ => ThirdPerson(b) == f };
    public static string Singular(string n)
    {
        if (Singulars.TryGetValue(n, out var s)) return s;
        if (Words.Value.Forms.TryGetValue(n, out var l) && l.FirstOrDefault(x => x.Tag == "NNS") is { Lemma: not null } h && h.Lemma != n) return h.Lemma;
        if (Regex.IsMatch(n, "[^aeiou]ies$")) return n[..^3] + "y"; if (Regex.IsMatch(n, "(s|x|z|ch|sh)es$")) return n[..^2];
        return n.EndsWith('s') && !n.EndsWith("ss") ? n[..^1] : n;
    }

    /// <summary>Repairs an inflected form that breaks a spelling rule ("writting," "studyed," "familys"); null if the word is fine or unknown.</summary>
    public static string? RepairInflection(string f)
    {
        if (f.Length < 4 || Words.Value.Forms.ContainsKey(f) || IrrForms.Value.ContainsKey(f) || !f.All(char.IsAsciiLetterLower)) return null;
        if (f is "fastly") return "fast"; if (f == "differents") return "different";
        foreach (var (suffix, make) in new (string, Func<string, string>)[] { ("ing", Ing), ("ed", Past), ("s", ThirdPerson) })
        {
            if (!f.EndsWith(suffix)) continue; var stem = f[..^suffix.Length]; if (stem.Length < 3) continue; var tries = new List<string> { stem, stem + "e" }; if (stem.EndsWith("rr")) return null; if (stem[^1] == stem[^2]) { tries.Add(stem[..^1]); tries.Add(stem[..^1] + "e"); }
            if (suffix == "s" && !Regex.IsMatch(stem, "([^aeiou]y|s|x|z|ch|sh)$")) continue;
            if (suffix == "s" && NounBases.Value.Contains(stem) && Count(stem, "NN") > 0) return Plural(stem);
            foreach (var b in tries) if (Count(b, "VB") > 1 && VerbBases.Value.Contains(b) && make(b) is var g && g != f) { if (b.EndsWith('l') || b.EndsWith('p') && b.Length > 4 || make == Past && Irregular.TryGetValue(b, out var v) && v.Past.Contains(f)) return null; return g; }
        }
        return null;
    }
    static readonly HashSet<string> VowelSound = ["hour", "hours", "hourly", "honest", "honestly", "honor", "honorable", "honorary", "heir", "heirloom", "x-ray", "xray", "mba", "fbi", "mri", "sos", "lcd", "led", "mp", "ngo", "nba", "nfl", "atm"];
    /// <summary>True if the word starts with a vowel sound, false for a consonant sound, null when pronunciation varies.</summary>
    public static bool? StartsWithVowelSound(string word)
    {
        var w = word.ToLowerInvariant(); if (w.Length == 0) return null;
        if (w is "historic" or "historical" or "herb" or "herbal" or "homage" or "sat" or "faq" or "sql" or "url") return null;
        if (VowelSound.Contains(w)) return true;
        if (char.IsDigit(w[0])) return w[0] == '8' || Regex.IsMatch(w, "^(11|18)(\\D|$)");
        if (word.Length == 1) return "aefhilmnorsx".Contains(w[0]);
        if (word.Length <= 4 && word.All(char.IsUpper)) return word.Any(c => "AEIOU".Contains(c)) && word.Length > 3 ? "aeio".Contains(w[0]) ? true : null : "aefhilmnorsx".Contains(w[0]);
        if (Regex.IsMatch(w, "^(uni([^nm]|m[^p])|unanim|us[aeiu]|usu|uten|util|uran|eu|ew|one($|-|s|\\b)|once|ubiq|u-|ura|uke|utop)") && !Regex.IsMatch(w, "^(unin|unim[ap]|unide|unil?luminated|unissued)")) return false;
        return "aeiou".Contains(w[0]);
    }
    static readonly string[] ShortComparison = ["big", "small", "tall", "old", "young", "fast", "cheap", "long", "short", "hot", "cold", "strong", "weak", "high", "low", "nice", "easy", "happy", "heavy", "busy", "early", "dirty", "pretty", "large", "dark", "light", "hard", "loud", "slow", "warm", "wide", "rich", "poor", "smart", "thin", "thick", "safe", "clean", "deep", "funny", "ugly", "tiny", "lucky", "angry", "noisy", "healthy", "good", "bad", "far"];
    public static bool TakesEr(string adj) => ShortComparison.Contains(adj);
    public static string Comparative(string a) => a switch { "good" => "better", "bad" => "worse", "far" => "farther", _ when !TakesEr(a) => "more " + a, _ => Er(a) + "er" };
    public static string Superlative(string a) => a switch { "good" => "best", "bad" => "worst", "far" => "farthest", _ when !TakesEr(a) => "most " + a, _ => Er(a) + "est" };
    static string Er(string a) => a.EndsWith('e') ? a[..^1] : a.EndsWith('y') ? a[..^1] + "i" : Regex.IsMatch(a, "^[^aeiou]*[aeiou][^aeiouwxy]$") ? a + a[^1] : a;
    public static string MatchCase(string pattern, string w) => pattern.Length > 0 && char.IsUpper(pattern[0]) && w.Length > 0 ? char.ToUpperInvariant(w[0]) + w[1..] : w;
}
