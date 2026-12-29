using System.Text;
using System.Text.RegularExpressions;
using GrammarMaster.Engine.Nlp;
namespace GrammarMaster.Engine;

/// <summary>Error: breaks a rule of standard English. Possible: often an error, but context decides. Style: a choice, not a mistake.</summary>
public enum IssueKind { Error, Possible, Style }
public sealed record Issue(string Code, IssueKind Kind, int Start, int Length, string? Replacement, string Message, string TopicId);
public sealed record CorrectionResult(string Original, string Corrected, IReadOnlyList<Issue> Issues);

/// <summary>Rule-based checker. It reports only patterns it has a rule for, so an empty result does not prove that a text is correct.</summary>
public sealed partial class Corrector(NlpPipeline nlp)
{
    public const int MaxCharacters = 20000;
    public CorrectionResult Check(string text)
    {
        if (text.Length > MaxCharacters) text = text[..MaxCharacters];
        var issues = new List<Issue>(); Patterns.Run(text, issues);
        foreach (var s in nlp.Analyze(text)) { var c = new Pass(s, text, issues); c.Run(); }
        Spacing(text, issues);
        // Errors win over weaker findings at the same place; the earliest-added rule wins among equals.
        var kept = new List<Issue>();
        foreach (var i in issues.Select((x, n) => (x, n)).OrderBy(x => x.x.Kind).ThenBy(x => x.n).Select(x => x.x))
            if (!kept.Any(k => i.Start < k.Start + Math.Max(1, k.Length) && k.Start < i.Start + Math.Max(1, i.Length))) kept.Add(i);
        kept = [.. kept.OrderBy(i => i.Start)];
        var sb = new StringBuilder(text);
        foreach (var i in kept.Where(i => i.Kind == IssueKind.Error && i.Replacement is not null).Reverse()) { sb.Remove(i.Start, i.Length); sb.Insert(i.Start, i.Replacement); }
        return new(text, Regex.Replace(sb.ToString(), " {2,}", " ").Trim(), kept);
    }
    static void Spacing(string t, List<Issue> o)
    {
        foreach (Match m in Regex.Matches(t, @"(?<=\w) +(?=[,;:?!](\s|$)|\.(\s|$))")) o.Add(new("space-before", IssueKind.Error, m.Index, m.Length, "", "Do not put a space before this punctuation mark.", "punct-end"));
        foreach (Match m in Regex.Matches(t, @"(?<=[A-Za-z]),(?=[A-Za-z])")) o.Add(new("space-after", IssueKind.Error, m.Index, 1, ", ", "Put a space after a comma.", "punct-commas"));
        foreach (Match m in Regex.Matches(t, @"(?<=\S) {2,}(?=\S)")) o.Add(new("double-space", IssueKind.Style, m.Index, m.Length, " ", "One space is enough.", "punct-end"));
    }

    static HashSet<string> Set(string s) => [.. s.Split(' ')];
    static readonly HashSet<string> Uncountable = Set("advice information furniture equipment homework luggage baggage knowledge traffic music news weather bread rice money software hardware machinery jewelry scenery progress mathematics physics economics housework electricity mud garbage research evidence happiness patience violence laughter milk sugar sand butter clothing merchandise gymnastics stuff");
    static readonly Dictionary<string, string> BadPlurals = new() { ["informations"] = "information", ["advices"] = "advice", ["furnitures"] = "furniture", ["equipments"] = "equipment", ["homeworks"] = "homework", ["luggages"] = "luggage", ["baggages"] = "baggage", ["knowledges"] = "knowledge", ["softwares"] = "software", ["sceneries"] = "scenery", ["jewelries"] = "jewelry", ["machineries"] = "machinery", ["houseworks"] = "housework", ["childs"] = "children", ["childrens"] = "children", ["mans"] = "men", ["mens"] = "men", ["womans"] = "women", ["womens"] = "women", ["foots"] = "feet", ["feets"] = "feet", ["tooths"] = "teeth", ["teeths"] = "teeth", ["sheeps"] = "sheep", ["deers"] = "deer", ["aircrafts"] = "aircraft", ["gooses"] = "geese", ["mices"] = "mice", ["knifes"] = "knives", ["wifes"] = "wives", ["leafs"] = "leaves", ["shelfs"] = "shelves", ["wolfs"] = "wolves", ["potatos"] = "potatoes", ["tomatos"] = "tomatoes", ["heros"] = "heroes", ["phenomenons"] = "phenomena", ["criterias"] = "criteria", ["persones"] = "people" };
    static readonly Dictionary<string, string> NoApostrophe = new() { ["dont"] = "don't", ["doesnt"] = "doesn't", ["didnt"] = "didn't", ["cant"] = "can't", ["wont"] = "won't", ["isnt"] = "isn't", ["arent"] = "aren't", ["wasnt"] = "wasn't", ["werent"] = "weren't", ["couldnt"] = "couldn't", ["shouldnt"] = "shouldn't", ["wouldnt"] = "wouldn't", ["havent"] = "haven't", ["hasnt"] = "hasn't", ["hadnt"] = "hadn't", ["im"] = "I'm", ["ive"] = "I've", ["youre"] = "you're", ["theyre"] = "they're", ["thats"] = "that's", ["whats"] = "what's", ["alot"] = "a lot", ["didn"] = "didn't" };
    static readonly Dictionary<string, string> NonForms = new() { ["gooder"] = "better", ["goodest"] = "best", ["bestest"] = "best", ["badder"] = "worse", ["baddest"] = "worst", ["worser"] = "worse", ["worsest"] = "worst", ["beautifuler"] = "more beautiful", ["expensiver"] = "more expensive", ["hisself"] = "himself", ["theirselves"] = "themselves", ["theirself"] = "themselves", ["ourself"] = "ourselves", ["themself"] = "themselves", ["theyself"] = "themselves", ["your's"] = "yours", ["her's"] = "hers", ["their's"] = "theirs", ["our's"] = "ours", ["irregardless"] = "regardless", ["goed"] = "went", ["buyed"] = "bought", ["catched"] = "caught", ["eated"] = "ate", ["runned"] = "ran", ["teached"] = "taught", ["bringed"] = "brought", ["thinked"] = "thought", ["writed"] = "wrote", ["taked"] = "took", ["gived"] = "gave", ["maked"] = "made", ["comed"] = "came", ["costed"] = "cost", ["cutted"] = "cut", ["putted"] = "put", ["hitted"] = "hit", ["knowed"] = "knew", ["seed"] = "seed" };
    static readonly Dictionary<string, string> Proper = "monday tuesday wednesday thursday friday saturday sunday january february april june july august september october november december english american french spanish german chinese italian british japanese russian arabic indian canadian mexican portuguese korean christmas".Split(' ').ToDictionary(x => x, x => char.ToUpper(x[0]) + x[1..]);
    static readonly Dictionary<string, string> British = "colour color|colours colors|favourite favorite|favour favor|centre center|theatre theater|organise organize|organised organized|organising organizing|realise realize|realised realized|recognise recognize|recognised recognized|apologise apologize|apologised apologized|travelled traveled|travelling traveling|traveller traveler|cancelled canceled|licence license|defence defense|grey gray|behaviour behavior|neighbour neighbor|neighbours neighbors|neighbourhood neighborhood|labour labor|honour honor|analyse analyze|programme program|programmes programs|cheque check|tyre tire|tyres tires|metre meter|metres meters|litre liter|kilometre kilometer|kilometres kilometers|catalogue catalog|jewellery jewelry|pyjamas pajamas|ageing aging|whilst while|amongst among|learnt learned|burnt burned|dreamt dreamed|spelt spelled|aeroplane airplane".Split('|').Select(x => x.Split(' ')).ToDictionary(x => x[0], x => x[1]);
    static readonly HashSet<string> Wh = Set("where when why how what who which");
    static readonly HashSet<string> SubjPron = Set("i he she it we they you");
    static readonly HashSet<string> Subordinators = Set("if when whenever because although though as since while whilst after before once unless until whereas wherever whatever whether given provided even just now where how in having with despite by for to so not that");
    static readonly HashSet<string> Mandative = Set("insist suggest demand recommend request propose require ask urge essential vital important necessary crucial imperative advisable suggestion recommendation demand request requirement proposal lest move order advise desirable best");
    static readonly HashSet<string> Stative = Set("know want belong contain own need believe prefer understand agree seem");
    static readonly HashSet<string> TakesIng = Set("enjoy avoid finish mind suggest consider deny practice postpone risk quit admit dislike recommend miss");
    static readonly HashSet<string> TakesTo = Set("want decide hope promise refuse agree afford expect offer manage fail pretend wish");
    static readonly HashSet<string> Linking = Set("be look seem feel stay keep turn get grow go smell taste sound become remain appear prove lie stand come run arrive return die make find consider open leave hold paint cut push pull set shine burn sit ring have say read think break play act live start work buy sell fall travel do");
    static readonly HashSet<string> TimeUnits = Set("second minute hour day week month year decade century seconds minutes hours days weeks months years decades centuries");
    static readonly HashSet<string> People = Set("man woman person boy girl friend teacher doctor student neighbor people men women boys girls friends teachers doctors students neighbors child children lady brother sister");
    static readonly HashSet<string> Collective = Set("team family staff police committee government group class crowd audience company band crew couple public majority minority number lot lots half rest variety range percent percentage plenty pair kind type sort most all some any none each part one series species data media majority dozen total third quarter bunch handful faculty jury council board press management army fish sheep deer people cattle remainder more fewer enough few many several both such same other others");
    static readonly Dictionary<string, (string Wrong, string Right)> Prep = new()
    {
        ["married"] = ("with", "to"), ["depend"] = ("of from in", "on"), ["interested"] = ("on for about at", "in"), ["capable"] = ("to for", "of"), ["afraid"] = ("from about for", "of"), ["responsible"] = ("of", "for"), ["similar"] = ("with as than", "to"), ["consist"] = ("from on", "of"), ["good"] = ("in", "at"), ["bad"] = ("in", "at"), ["proud"] = ("for with from", "of"), ["tired"] = ("with", "of"), ["full"] = ("with", "of"), ["fond"] = ("with for", "of"), ["famous"] = ("of", "for"), ["accuse"] = ("for", "of"), ["congratulate"] = ("for", "on"), ["insist"] = ("in for", "on"), ["typical"] = ("for", "of"), ["aware"] = ("about", "of"), ["guilty"] = ("for", "of"), ["familiar"] = ("to", "with"), ["satisfied"] = ("from of", "with"), ["arrive"] = ("to", "at"), ["suffer"] = ("of", "from"), ["prevent"] = ("of", "from"), ["reason"] = ("of", "for"), ["succeed"] = ("to at", "in"), ["different"] = ("of", "from"), ["concentrate"] = ("in", "on"), ["participate"] = ("on at", "in"), ["belong"] = ("with", "to"), ["remind"] = ("about", "of"), ["listen"] = ("at", "to"), ["rely"] = ("in of", "on"), ["apologize"] = ("about", "for"), ["object"] = ("against", "to"), ["allergic"] = ("with from of", "to"), ["addicted"] = ("with on", "to"), ["composed"] = ("from", "of"), ["wait"] = ("to", "for"), ["search"] = ("after", "for")
    };

    sealed class Pass(Sentence s, string src, List<Issue> outp)
    {
        readonly IReadOnlyList<Word> w = s.Words; int N => w.Count;
        string L(int i) => i >= 0 && i < N ? w[i].Lower.Replace('’', '\'') : ""; string T(int i) => i >= 0 && i < N ? w[i].Tag : "";
        bool V(int i) => T(i).StartsWith("VB") || T(i) == "MD"; bool Fin(int i) => T(i) is "VBZ" or "VBP" or "VBD" or "MD"; bool Noun(int i) => T(i).StartsWith("NN"); bool Punct(int i) => i < 0 || i >= N || !char.IsLetterOrDigit(w[i].Text[0]) && w[i].Text[0] is not ('\'' or '’' or '$');
        bool Sure(int i, float m = 1.5f) => w[i].TagMargin >= m;
        bool Not(int i) => L(i) is "not" or "n't" or "never" or "cannot"; static string Lem(string f) => Morphology.VerbLemma(f);
        void Add(string code, IssueKind k, int from, int to, string? rep, string msg, string topic)
        {
            int a = w[from].Token.Start, b = w[to].Token.End; if (rep is not null && rep.Length > 0) rep = Morphology.MatchCase(w[from].Text, rep) is var r && L(from) == "i" && !rep.StartsWith("I ") && from != 0 ? rep : r;
            if (rep == "") { if (b < src.Length && src[b] == ' ') b++; else if (a > 0 && src[a - 1] == ' ') a--; }
            if (rep is not null && rep == src[a..b]) return; outp.Add(new(code, k, a, b - a, rep, msg, topic));
        }
        void Err(string code, int f, int t, string? rep, string msg, string topic) => Add(code, IssueKind.Error, f, t, rep, msg, topic);
        string Between(int a, int b) => a > b ? "" : src[w[a].Token.Start..w[b].Token.End];

        public void Run()
        {
            if (N == 0 || !w.Any(x => char.IsLetter(x.Text[0]))) return;
            for (int i = 0; i < N; i++) { Words_(i); Nouns(i); VerbGroups(i); Patterns(i); Prepositions(i); Compare(i); Forms(i); Style_(i); }
            foreach (var x in w) if (x.Label.StartsWith("nsubj") && x.Head >= 0) Agree(x);
            There(); DoubleNegative(); Clauses(); Questions(); Ends();
        }

        void Words_(int i)
        {
            string x = L(i); if (NoApostrophe.TryGetValue(x, out var ap) && w[i].Text != "IM" && !(x is "didn") && Punct(i + 1) | (i + 1 < N && w[i + 1].Token.Start > w[i].Token.End) | i + 1 == N) Err("apostrophe", i, i, ap, x == "alot" ? "“A lot” is two words." : $"The contraction needs an apostrophe: {ap}.", x == "alot" ? "quantifiers" : "punct-apostrophes");
            else if (Morphology.RepairInflection(x) is { } fix) Err("spelling", i, i, fix, $"The correct spelling is “{fix}.”", "spelling-inflection");
            string whole = i + 1 < N && L(i + 1) == "'s" ? x + "'s" : x; if (NonForms.TryGetValue(whole, out var nf) && nf != whole) Err("form", i, whole == x ? i : i + 1, nf, $"“{whole}” is not a standard form. Use “{nf}.”", whole.EndsWith("'s") ? "pron-possessive" : whole.Contains("sel") ? "pron-reflexive" : whole.EndsWith("ed") ? "verbs-irregular" : "comp-basic");
            if (w[i].Text == "i" && (i == 0 || !Punct(i + 1) || L(i + 1).StartsWith('\''))) Err("capital-i", i, i, "I", "Always capitalize the pronoun “I.”", "caps-typography");
            else if (i > 0 && w[i].Text == x && Proper.TryGetValue(x, out var pr) && !(x is "august")) Err("capital", i, i, pr, "Days, months, languages, and nationalities begin with a capital letter.", "caps-typography");
            if (i + 1 < N && x == L(i + 1) && (i == 0 || w[i].Text == w[i + 1].Text) && x is "the" or "a" or "an" or "to" or "of" or "and" or "is" or "are" or "was" or "it" or "with" or "for" or "at" or "we" or "they" or "he" or "she" or "my" or "your" or "in") Err("repeat", i, i + 1, w[i].Text, "This word is repeated.", "errors-common");
            // could of
            if (T(i) == "MD" && L(i + 1) == "of") Err("could-of", i + 1, i + 1, "have", "Write “have,” not “of,” after a modal verb. The contraction ’ve sounds like “of.”", "modal-perfect");
            // its / it's
            if (x == "its" && (L(i + 1) is "a" or "an" or "the" or "not" or "been" or "very" or "too" or "so" or "going" or "raining" or "snowing" or "important" or "my" or "your" or "time" or "getting" or "possible" or "clear" or "hard" or "easy" or "cold" or "hot" or "late")) Err("its", i, i, "it's", "“Its” shows possession. “It’s” means “it is” or “it has.”", "punct-apostrophes");
            if (x == "it" && L(i + 1) == "'s" && i > 0 && (T(i - 1) == "IN" && L(i - 1) is "in" or "on" or "of" or "with" or "from" or "to" or "at" or "by" or "under" or "into" || V(i - 1) && Lem(L(i - 1)) is "wag" or "lose" or "hurt" or "change" or "open" or "close" or "raise" or "eat" or "leave" or "lift" or "shake" or "clean" or "break") && (Noun(i + 2) || T(i + 2) == "JJ" && Noun(i + 3))) Err("its", i, i + 1, "its", "“It’s” means “it is.” Use “its” to show possession.", "punct-apostrophes");
            if (x == "your" && (L(i + 1) is "welcome" or "a" or "an" or "the" or "not" or "going" or "very" or "so" or "late" or "coming" || L(i + 1) is "right" or "wrong" && Punct(i + 2))) Err("your", i, i, "you're", "“Your” shows possession. “You’re” means “you are.”", "punct-apostrophes");
            if (x == "their" && L(i + 1) is "is" or "are" or "was" or "were") Err("their", i, i, "there", "Use “there” to say that something exists. “Their” shows possession.", "conf-pairs-1");
            if (x == "their" && L(i + 1) is "going" or "coming" or "not" or "very") Err("their", i, i, "they're", "“They’re” means “they are.”", "conf-pairs-1");
            if (x == "there" && Noun(i + 1) && i > 0 && (T(i - 1) == "IN" || V(i - 1) && Lem(L(i - 1)) is not ("be" or "go" or "live")) && L(i + 1) != "today") Err("there", i, i, "their", "“There” refers to a place. Use “their” to show possession.", "conf-pairs-1");
            if (x == "to" && L(i + 1) is "much" or "many" && !Noun(i - 1) && L(i - 1) is not ("lead" or "apply" or "due" or "belong" or "matter" or "listen" or "known" or "common")) Err("too", i, i, "too", "“Too” means “more than is good.”", "conf-pairs-2");
            if (x == "too" && T(i + 1) == "VB" && Sure(i + 1, 3)) Err("too", i, i, "to", "Use “to” before a verb.", "conf-pairs-2");
            if (x == "loose" && (T(i - 1) is "MD" or "TO" || Not(i - 1))) Err("lose", i, i, "lose", "“Lose” is the verb. “Loose” means “not tight.”", "conf-pairs-2");
            if (x == "then" && i > 0 && (T(i - 1) is "JJR" or "RBR" || L(i - 2) is "more" or "less" && T(i - 1) is "JJ" or "RB" or "NN" or "NNS" || L(i - 1) == "rather")) Err("than", i, i, "than", "Use “than” in comparisons. “Then” refers to time.", "conf-pairs-1");
            if (x == "effect" && T(i - 1) is "MD" or "TO" && L(i + 1) is "the" or "my" or "your" or "our" or "his" or "her" or "their") Add("affect", IssueKind.Possible, i, i, "affect", "“Affect” is usually the verb. “To effect” means “to bring about.”", "conf-pairs-2");
        }

        bool ZeroNext(int i) => !Noun(i + 1) && T(i + 1) is not ("JJ" or "CD" or "POS" or "HYPH") && L(i + 1) != "-" && (i + 1 >= N || w[i + 1].Token.Start > w[i].Token.End || Punct(i + 1));
        void Nouns(int i)
        {
            string x = L(i), y = L(i + 1);
            if (x is "a" or "an" && T(i) == "DT" && i + 1 < N && !(BadPlurals.TryGetValue(L(i + 1), out var mass) && Uncountable.Contains(mass)) && char.IsLetterOrDigit(w[i + 1].Text[0]) && w[i].Text != "A." )
            {
                bool? v = Morphology.StartsWithVowelSound(w[i + 1].Text);
                if (v == true && x == "a") Err("a-an", i, i, "an", $"Use “an” before a vowel sound, as in “an {w[i + 1].Text}.”", "art-indefinite"); else if (v == false && x == "an") Err("a-an", i, i, "a", $"Use “a” before a consonant sound, as in “a {w[i + 1].Text}.”", "art-indefinite");
            }
            if (BadPlurals.TryGetValue(x, out var bp) && T(i) is "NNS" or "NN" or "VBZ" or "NNP" && bp is not null) { bool art = L(i - 1) is "a" or "an"; if (L(i + 1) == "'" && !Uncountable.Contains(bp)) { Err("bad-plural", i, i + 1, bp + "'s", $"The possessive is “{bp}'s.”", "nouns-possessive"); return; } if (art && Uncountable.Contains(bp) && T(i + 1) == "NN") { Err("bad-plural", i - 1, i, (Morphology.StartsWithVowelSound(bp) == true ? "an " : "a ") + bp, $"“{bp}” is uncountable, so it has no plural.", "nouns-countable"); return; } if (L(i - 1) == "many" && Uncountable.Contains(bp)) { Err("bad-plural", i - 1, i, "much " + bp, $"“{bp}” is uncountable. Use “much” or “a lot of.”", "nouns-countable"); return; } if (!(x == "leafs" && T(i) == "VBZ")) Err("bad-plural", art ? i - 1 : i, i, art && Uncountable.Contains(bp) ? "some " + bp : bp, Uncountable.Contains(bp) ? $"“{bp}” is uncountable, so it has no plural." : $"The standard plural is “{bp}.”", Uncountable.Contains(bp) ? "nouns-countable" : "nouns-plurals"); }
            int h = i + 1; while (T(h) is "JJ" or "RB" && h < N) h++; // head noun after optional adjectives
            if (x is "a" or "an" && T(i) == "DT" && h < N && ZeroNext(h) && h - i <= 3)
            {
                if (w.Skip(i).Take(h - i).Any(q => q.Lower is "few" or "many" or "little")) return; if (Uncountable.Contains(L(h)) && L(h + 1) != "of" && L(h) is not ("weather" or "research" or "music" or "bread" or "rice" or "news")) Err("a-uncountable", i, i, "some", $"“{w[h].Text}” is uncountable, so it cannot follow a or an. Use “some” or “a piece of.”", "nouns-countable");
                else if (T(h) == "NNS" && Sure(h, 3) && L(h - 1) is not ("few" or "little" or "many" or "great" or "good" or "hundred" or "couple") && Morphology.Singular(L(h)) != L(h) && Morphology.Count(L(h), "NN") <= Morphology.Count(L(h), "NNS") * 2) Err("a-plural", h, h, Morphology.Singular(L(h)), "Use a singular noun after a or an.", "art-indefinite");
            }
            if (x == "many" && Uncountable.Contains(y) && ZeroNext(i + 1)) Err("much", i, i, "much", $"“{y}” is uncountable. Use “much.”", "quantifiers");
            if (x == "much" && T(i + 1) == "NNS" && !Uncountable.Contains(y) && Sure(i + 1, 3)) Err("many", i, i, "many", "Use “many” with plural nouns.", "quantifiers");
            if (x == "less" && T(i + 1) == "NNS" && !TimeUnits.Contains(y) && !Uncountable.Contains(y) && y is not ("dollars" or "miles" or "economics")) Add("fewer", IssueKind.Style, i, i, "fewer", "Many style guides prefer “fewer” with plural nouns. “Less” is common in everyday speech.", "quantifiers");
            if (x is "fewer" && Uncountable.Contains(y)) Err("less", i, i, "less", "Use “less” with uncountable nouns.", "quantifiers");
            if (x == "amount" && y == "of" && T(i + 2) == "NNS" && !Uncountable.Contains(L(i + 2))) Add("number-of", IssueKind.Style, i, i, "number", "Careful writers use “number of” with plural nouns.", "quantifiers");
            if (x is "this" or "that" && T(i + 1) == "NNS" && T(i) == "DT" && Sure(i + 1, 4) && !Collective.Contains(y) && !Uncountable.Contains(y) && y != "means" && w[i].Head == i + 1) Err("these", i, i, x == "this" ? "these" : "those", $"Use “{(x == "this" ? "these" : "those")}” before a plural noun.", "pron-demonstrative");
            if (x is "these" or "those" && T(i + 1) == "NN" && ZeroNext(i + 1) && Sure(i + 1, 4) && !Collective.Contains(y) && w[i].Head == i + 1) Err("this", i, i, x == "these" ? "this" : "that", $"Use “{(x == "these" ? "this" : "that")}” before a singular noun.", "pron-demonstrative");
            if (x is "every" or "each" or "another" && T(i + 1) == "NNS" && Sure(i + 1, 3) && Morphology.Singular(y) != y) Err("every", i + 1, i + 1, Morphology.Singular(y), $"Use a singular noun after “{x}.”", "pron-distributive");
            if (x == "one" && y == "of") { int k = i + 2; if (T(k) is "PRP$" or "DT") { k++; while (T(k) is "JJ" or "JJS" or "RBS") k++; if (T(k) == "NN" && ZeroNext(k) && !Collective.Contains(L(k)) && !Uncountable.Contains(L(k)) && L(i + 2) is not ("a" or "an" or "this" or "that" or "each" or "every") && T(k) == "NN" && Sure(k, 2)) Err("one-of", k, k, Morphology.Plural(L(k)), "Use a plural noun after “one of.”", "agree-complex"); } }
            if (T(i) == "CD" && !x.Contains('/') && L(i + 1) != "/" && x is not ("one" or "1") && !x.Contains('.') && !x.Contains(':') && T(i - 1) is not ("CD" or "NNP" or "NN" or "SYM" or "$") && !Punct(i + 1))
            {
                int k = i + 1; while (T(k) == "JJ") k++;
                if (T(k) == "NN" && ZeroNext(k) && L(k + 1) is not ("+" or "/") && !w.Skip(i).Take(k - i).Any(q => q.Lower is "%" or "last" or "next" or "per" || q.Lower.EndsWith('%')) && w[k].Text == L(k) && Sure(k, 3) && Morphology.IsNounBase(L(k)) && !Collective.Contains(L(k)) && !Uncountable.Contains(L(k)) && L(k) is not ("million" or "billion" or "hundred" or "thousand" or "am" or "pm" or "a.m." or "p.m." or "year-old" or "tomorrow" or "today" or "tonight" or "yesterday" or "percent" or "sharp") && !(x.Length == 4 && char.IsDigit(x[0]))) Err("number-plural", k, k, Morphology.Plural(L(k)), "Use a plural noun after a number greater than one.", "nouns-plurals");
            }
            if (x is "several" or "many" or "both" && T(i + 1) == "NN" && !Punct(i + 2) | x != "both" && Morphology.Count(y, "NN") > 0 && L(i + 2) is not ("and" or "&") && ZeroNext(i + 1) && Sure(i + 1, 4) && !Uncountable.Contains(y) && !Collective.Contains(y) && y is not ("a" or "way")) Err("many-plural", i + 1, i + 1, Morphology.Plural(y), $"Use a plural noun after “{x}.”", "quantifiers");
            if (People.Contains(x) && y == "which" && T(i + 2) is "VBZ" or "VBP" or "VBD" or "MD" or "PRP") Err("who", i + 1, i + 1, "who", "Use “who” for people.", "pron-relative");
            // pronoun case
            if (i == 0 && w[0].Text != "US" && x is "him" or "them" or "us" or "me" && Fin(1)) Err("case", 0, 0, x switch { "him" => "he", "them" => "they", "us" => "we", _ => "I" }, "Use a subject pronoun before the verb.", "pron-case");
            if (i == 0 && x is "me" or "him" or "her" or "them" && y == "and" && w.FirstOrDefault(z => z.Index > 1 && Fin(z.Index)) is { } fv && fv.Index <= 5 && !w.Skip(2).Take(fv.Index - 2).Any(z => Punct(z.Index)))
            {
                string other = Between(2, fv.Index - 1); string me = x switch { "me" => "I", "him" => "he", "her" => "she", _ => "they" }; if (L(2) is "me" or "him" or "her") other = L(2) == "me" ? "I" : L(2) == "him" ? "he" : "she";
                Err("case", 0, fv.Index - 1, x == "me" ? $"{char.ToUpper(other[0])}{other[1..]} and I" : $"{me} and {other}", "Use subject pronouns for the subject of a sentence.", "pron-case");
            }
            if (x == "and" && y == "i" && T(i - 1) is "PRP" or "NNP" or "NN" && i >= 2 && !Fin(i + 2) && T(i + 2) != "RB")
            {
                int k = i - 1; while (k > 0 && T(k) is "NN" or "NNP" or "PRP$" or "DT" or "JJ" or "PRP") k--;
                if (T(k) == "IN" && L(k) is "between" or "for" or "with" or "to" or "from" or "at" or "about" || T(k) == "TO") Err("case", i + 1, i + 1, "me", "Use an object pronoun after a preposition: “between you and me.”", "pron-case");
            }
        }

        static bool Third(string t) => t is "VBZ";
        void Agree(Word subj)
        {
            int p = subj.Head; if (subj.ArcMargin < 2) return;
            var kids = s.Children(p).Where(c => c.Label is "aux" or "aux:pass" or "cop").OrderBy(c => c.Index).ToList();
            var v = kids.FirstOrDefault() ?? w[p]; if (v.Label.StartsWith("aux") == false && v.Label != "cop" && v.Index != p) return;
            bool bare = v.Tag == "VB" && v.Index == p && kids.Count == 0; if (!(v.Tag is "VBZ" or "VBP" || L(v.Index) is "was" or "were" || bare)) return;
            if (Math.Abs(v.Index - subj.Index) > 14 || v.Text.Length > 1 && v.Text.All(char.IsUpper)) return; for (int q = Math.Min(v.Index, subj.Index); q < Math.Max(v.Index, subj.Index); q++) if (w[q].Text is ";" or ":" || w[q].Text == "," && subj.Index > v.Index) return; string f = L(v.Index), lem = Lem(f); if (v.Tag == "MD" || L(v.Index) == "'d" || f == "'s" && lem != "be") return;
            if (subj.Index > v.Index && (!(v.Label.StartsWith("aux") || v.Label == "cop") || v.Index > 2 && w[^1].Text != "?")) return; if (subj.Tag == "PRP" && Math.Abs(v.Index - subj.Index) > 4) return;
            int? num = Number(subj); if (num is null) return; // 1 = third singular, 2 = plural/you, 0 = I
            // subjunctive and irrealis contexts
            var top = w[p]; if (top.Head >= 0) { var g = w[top.Head]; if (Mandative.Contains(Lem(g.Lower)) || Mandative.Contains(g.Lower)) return; }
            bool irrealis = w.Take(v.Index).Any(z => z.Lower is "if" or "though" or "wish" or "lest" or "whether" or "wishes" or "wished" or "suppose" or "imagine"); if (f == "were" && irrealis) return; if (lem == "be" && f == "be") return;
            if (bare && (num != 1 || w.Take(v.Index).Any(z => z.Tag is "MD" || z.Lower is "did" or "does" or "do" or "let" or "lest" or "to" or "make" or "makes" or "made" or "help" or "see" or "saw" or "hear" or "heard" or "watch" or "watched" or "have" or "had" or "long" or "god"))) return;
            string want = lem switch
            {
                "be" when f is "was" or "were" => num == 2 ? "were" : "was", "be" => num == 1 ? "is" : num == 0 ? "am" : "are",
                _ => num == 1 ? Morphology.ThirdPerson(lem) : lem
            };
            string cur = f switch { "'s" => "is", "'re" => "are", "'m" => "am", "'ve" => "have", _ => f }; if (cur == want || cur == "ai") return; if (num == 1 && lem != "be" && Morphology.Past(lem) == cur) return; if (w[^1].Text == "?" && kids.Count == 0 && subj.Lower.StartsWith("any")) return; if (bare && cur != lem) return;
            if (!bare && v.Tag is "VBZ" or "VBP" && lem is not ("be" or "have" or "do") && Morphology.ThirdPerson(lem) != cur && cur != lem) return;
            if (num == 1 && v.Index == p && v.Tag == "VBP" && !Sure(v.Index, 0.5f) && Noun(subj.Index) && !Sure(subj.Index)) return;
            string rep = f.StartsWith('\'') ? " " + want : want; if (L(v.Index + 1) == "n't" && v.Token.End == w[v.Index + 1].Token.Start && want == "am") rep = "am not"; 
            string who = num == 1 ? "a third-person singular subject" : num == 0 ? "“I”" : "a plural subject";
            int end = rep == "am not" ? v.Index + 1 : v.Index; if (f == "ca" || f == "wo") return;
            Err("agreement", v.Index, end, rep.TrimStart(), $"The verb must agree with its subject, “{w[subj.Index].Text}.” Use “{want}” with {who}.", "agree-basic");
            if (rep.StartsWith(' ')) outp[^1] = outp[^1] with { Replacement = rep };
        }
        int? Number(Word x)
        {
            string l = x.Lower; if (l == "i") return s.Children(x.Index).Any(c => c.Label == "conj") ? 2 : 0;
            bool conj = s.Children(x.Index).Any(c => c.Label == "conj"); string cc = s.Children(x.Index).SelectMany(c => s.Children(c.Index)).Concat(s.Children(x.Index)).FirstOrDefault(c => c.Label == "cc")?.Lower ?? "";
            if (l is "who" or "which" or "that" or "what" or "whose" or "whoever" or "whatever") return null;
            if (conj) { if (cc is "or" or "nor") { var last = s.Children(x.Index).Last(c => c.Label == "conj"); return s.Children(last.Index).Any(c => c.Label is "conj") ? null : last.Tag is "NNS" ? 2 : last.Tag is "NN" ? 1 : null; } return cc == "and" && (x.Index > 0 || x.Tag is "PRP" or "NNS") && x.Tag is "NN" or "NNP" or "PRP" or "NNS" && !s.Children(x.Index).Any(c => c.Lower is "every" or "each" or "no") && x.Tag != "NN" ? 2 : cc == "and" && x.Tag == "NN" && s.Children(x.Index).First(c => c.Label == "conj") is { } o && (s.Children(o.Index).Any(c => c.Label is "det" or "nmod:poss") || o.Tag == "PRP") && !s.Children(x.Index).Any(c => c.Lower is "every" or "each") ? 2 : null; }
            if (BadPlurals.TryGetValue(l, out var fixedForm) && Uncountable.Contains(fixedForm)) return 1; // "informations is": the noun is corrected, so the verb already agrees
            if (l is "he" or "she" or "it" || l == "this" && x.Tag == "DT" || l is "everyone" or "everybody" or "someone" or "somebody" or "anyone" or "anybody" or "nobody" or "everything" or "something" or "nothing" or "anything" or "each" or "either" or "neither") return 1;
            if (l is "we" or "they" or "you" or "these" or "those") return 2; if (l == "people" || l == "police") return 2;
            if (Collective.Contains(l) || !Regex.IsMatch(l, "^[a-z-]+$")) return null; if (l is "news" or "mathematics" or "physics" or "economics" or "gymnastics" or "politics" or "statistics" or "athletics" or "mumps" or "measles") return l is "politics" or "statistics" ? null : 1;
            if (x.Tag == "NNS") return s.Children(x.Index).Any(c => c.Tag == "CD") || !Sure(x.Index, 2) || l is "means" or "headquarters" || w.Take(x.Index).Any(z => char.IsUpper(z.Text[0]) && z.Index > 0 && z.Head == x.Index) || x.Text != l && x.Index > 0 ? null : 2;
            if (x.Tag == "NN") return !Sure(x.Index, 2) || s.Children(x.Index).Any(c => c.Tag == "CD" || c.Lower is "many" or "these" or "those" or "few" or "several" or "both") || s.Children(x.Index).Any(c => c.Label == "det") == false && !Uncountable.Contains(l) && !s.Children(x.Index).Any(c => c.Label == "nmod:poss") ? null : 1;
            if (x.Tag == "NNP") return l.EndsWith('s') || !Sure(x.Index, 4) ? null : 1; return null;
        }
        void There()
        {
            for (int i = 0; i + 2 < N; i++)
            {
                if (L(i) != "there" || T(i) != "EX") continue; int v = i + 1; string f = L(v);
                if (f is "have" or "has" && T(v + 1) != "VBN" && !(L(v + 1) is "been" or "never" or "not" or "always" or "to") && f != "had") { Err("there-be", v, v, f == "has" ? "is" : "are", "English uses “there is” or “there are” to say that something exists.", "sent-patterns"); continue; }
                if (f is not ("is" or "are" or "was" or "were" or "'s")) continue; int k = v + 1; while (L(k) is "not" or "n't" or "only" or "also" or "always" or "still" or "just" or "now" or "never") k++;
                int st = k; while (T(k) is "DT" or "JJ" or "CD" or "PRP$" or "JJR" or "JJS" || L(k) is "very" or "so" or "too") k++; if (k >= N || T(k) is not ("NN" or "NNS") || !ZeroNext(k)) continue;
                bool plural = T(k) == "NNS" && Sure(k, 3) && !Uncountable.Contains(L(k)); bool single = T(k) == "NN" && L(st) is "a" or "an" or "one"; if (Collective.Contains(L(k)) || L(k + 1) is "and" or ",") continue; if (L(st) is "a" or "an" && plural) continue;
                if (plural && f is "is" or "was") Err("there-agreement", v, v, f == "is" ? "are" : "were", $"The verb agrees with the noun that follows, “{w[k].Text}.”", "agree-basic");
                else if (plural && f == "'s") Add("theres", IssueKind.Style, i, v, "there are", "“There’s” before a plural noun is common in conversation. Use “there are” in writing.", "agree-special");
                else if (single && f is "are" or "were") Err("there-agreement", v, v, f == "are" ? "is" : "was", $"The verb agrees with the noun that follows, “{w[k].Text}.”", "agree-basic");
            }
        }

        /// <summary>True for irregular past or participle forms that cannot also be a base form.</summary>
        static bool PastOnly(string f) => f is not ("lay" or "saw" or "found" or "felt" or "left" or "fell" or "wound" or "ground" or "bore" or "bound" or "lit" or "rose" or "lent" or "born" or "drunk" or "spoke" or "shot" or "thought") && Morphology.VerbLemma(f) is var b && b != f && Morphology.Irregular.TryGetValue(b, out var v) && (v.Past.Contains(f) || v.Participle.Contains(f));
        static bool CanBeVerb(string f) => !(f.EndsWith('s') && Morphology.VerbLemma(f[..^1]) == f[..^1] && Morphology.IsVerbBase(f[..^1])) && !(f.EndsWith("ies") && Morphology.IsVerbBase(f[..^3] + "y")) && Morphology.IsVerbBase(f) && Morphology.Count(f, "VB") > 0;
        bool ClauseStart(int i) => i == 0 || L(i - 1) is "and" or "but" or "because" or "so" or "when" or "if" or "or" or "that" or "," or "\"" or "“";

        /// <summary>Checks that rely on word forms, because a tagger trained on correct English misreads ungrammatical input.</summary>
        void Forms(int i)
        {
            string x = L(i), y = L(i + 1), z = L(i + 2);
            bool blocked = w.Take(i).Any(q => q.Tag is "MD" || q.Lower is "did" or "do" or "does" or "let" or "make" or "makes" or "made" or "help" or "helped" or "have" or "had" or "saw" or "see" or "watched" or "heard" or "lest" || Mandative.Contains(Lem(q.Lower)));
            if (x is "he" or "she" or "it" && ClauseStart(i) && !blocked && i + 2 < N)
            {
                if (y == "have" && T(i + 2) is not "TO") Err("agreement", i + 1, i + 1, "has", $"Use “has” with “{x}.”", "agree-basic");
                else if (CanBeVerb(y) && T(i + 1) is not ("VBD" or "VBZ" or "MD" or "RB") && y is not ("be" or "do" or "have" or "not") && Morphology.Past(y) != y && Lem(y) == y) Err("agreement", i + 1, i + 1, Morphology.ThirdPerson(y), $"In the present simple, a verb takes -s after “{x}.”", "tense-present-simple");
            }
            if (i == 0 && T(0) == "PRP$" && T(1) == "NN" && CanBeVerb(z) && T(2) is "NN" or "VBP" or "VB" && !w.Skip(3).Any(q => Fin(q.Index)) && L(3) is "in" or "at" or "for" or "on" or "to" or "with" or "every" && Morphology.Past(z) != z) Err("agreement", 2, 2, Morphology.ThirdPerson(z), "In the present simple, a verb takes -s after a singular subject.", "agree-basic");
            if (x is "this" or "that" && Morphology.Singular(y) != y && z is "are" or "were" && T(i) == "DT" && T(i + 1) is "NNS" or "VBZ" && Morphology.Count(y, "NNS") > 0) Err("these", i, i, x == "this" ? "these" : "those", "Use “these” or “those” before a plural noun.", "pron-demonstrative");
            if (x is "have" or "has" or "'ve" or "having") { int k = i + 1; while (Not(k) || L(k) is "already" or "just" or "never" or "ever") k++; string f = L(k), b = Lem(f); if (PastOnly(f) && Morphology.Irregular.TryGetValue(b, out var v) && !v.Participle.Contains(f)) Err("participle", k, k, v.Participle[0], $"Use the past participle “{v.Participle[0]}” after “{x}.”", "tense-present-perfect"); }
            if (T(i) == "PRP" && SubjPron.Contains(x) && ClauseStart(i) && y is "seen" or "done" or "gone" or "been" or "taken" or "written" or "eaten" or "drunk") Err("bare-participle", i + 1, i + 1, x is "he" or "she" or "it" ? "has " + y : "have " + y, "A past participle cannot be the only verb. Add “have” or “has,” or use the past simple.", "tense-present-perfect");
            if (x is "do" && ClauseStart(i) && y is "he" or "she" or "it" && i == 0) Err("agreement", i, i, "does", $"Use “does” with “{y}.”", "agree-basic");
            if (x == "did" && i > 0 && T(i - 1) == "PRP" && Lem(y) is var d && d != y && d != "be" && CanBeVerb(d) && T(i + 1) is "VBD" or "VBN") Err("do-base", i + 1, i + 1, d, "After emphatic “did,” use the base form.", "emphasis");
            if (x is "doesn't" or "does" or "did" or "do" && Not(i + 1) && z is "can" or "must" or "should") Err("double-modal", i, i + 2, z == "can" ? "cannot" : z + " not", "A modal verb makes its own negative. Do not add “do.”", "neg-basics");
            if (T(i) == "MD" && y is "can" or "must" or "should" or "may" && x is "will" or "would" or "may" or "might" or "should" or "'ll") { if (y == "can") Err("double-modal", i + 1, i + 1, "be able to", "Two modal verbs cannot be used together.", "modal-ability-permission"); }
            if (x == "to" && y == "can" && T(i) != "IN") Err("to-can", i + 1, i + 1, "be able to", "“Can” has no infinitive. Use “be able to.”", "modal-ability-permission");
            if (x == "ought" && CanBeVerb(y) && T(i + 1) is "VB" or "VBP" or "NN") Err("ought", i, i, "ought to", "“Ought” is followed by “to.”", "modal-obligation");
            if (x == "had" && y == "better" && z == "to") Err("had-better", i + 2, i + 2, "", "Use the base form without “to” after “had better.”", "modal-obligation");
            if (x is "rather" && y == "to" && i > 0 && L(i - 1) is "'d" or "would" && T(i + 2) == "VB") Err("rather", i + 1, i + 1, "", "Use the base form without “to” after “would rather.”", "modal-will-would-shall");
            if (x is "want" or "wants" or "wanted" or "need" or "needs" or "needed" && V(i) && CanBeVerb(y) && T(i + 1) is "VB" or "VBP" && Sure(i + 1, 1)) Err("want-to", i, i, x + " to", $"“{Lem(x)}” needs “to” before another verb.", "inf-basics");
            if (Lem(x) == "want" && y == "that" && T(i + 2) == "PRP" && SubjPron.Contains(z) && CanBeVerb(L(i + 3))) Err("want-that", i + 1, i + 3, (z switch { "i" => "me", "he" => "him", "she" => "her", "we" => "us", "they" => "them", _ => z }) + " to " + L(i + 3), "Use “want” + person + “to” + verb.", "verb-patterns");
            if (Lem(x) == "be" && y == "used" && z == "to" && CanBeVerb(L(i + 3)) && T(i + 3) == "VB" && T(i - 1) == "PRP" && L(i - 1) != "it") Err("used-to", i + 3, i + 3, Morphology.Ing(L(i + 3)), "“Be used to” means “be accustomed to” and takes an -ing form.", "aspect-lexical");
            if (Lem(x) == "be" && y == "work" && T(i - 1) == "PRP" && z is "now" or "today" or "here") Err("be-base", i + 1, i + 1, "working", "After “be,” use the -ing form for an action in progress.", "tense-present-continuous");
            if (x is "told" or "asked" && T(i + 1) == "PRP" && z == "to" && L(i + 3) == "do" && Not(i + 4)) Err("not-to", i + 2, i + 4, "not to", "The negative infinitive is “not to” + verb.", "inf-advanced");
            if (x == "for" && y == "to" && T(i + 2) == "VB" && L(i - 1) is "you" or "thanks") Err("for-to", i + 1, i + 2, Morphology.Ing(z), "Use the -ing form of a verb after a preposition.", "gerund-basics");
            else if (x == "for" && y == "to" && T(i + 2) == "VB") Err("for-to", i, i, "", "Show purpose with “to” alone.", "inf-advanced");
            if (x == "without" && y == "to") Err("prep-ing", i + 1, i + 2, Morphology.Ing(z), "Use the -ing form of a verb after a preposition.", "gerund-basics");
            if (x == "trouble" && y == "to" && Lem(L(i - 1)) == "have") Err("trouble-ing", i + 1, i + 2, Morphology.Ing(z), "Use the -ing form after “have trouble.”", "gerund-advanced");
            if (Lem(x) == "tell" && y == "to" && T(i + 2) == "PRP") Err("no-prep", i + 1, i + 1, "", "“Tell” takes a person as a direct object.", "reporting-verbs");
            if (x == "according" && y != "to") Err("according", i, i, x + " to", "The expression is “according to.”", "prep-relations");
            if (x == "fond" && T(i + 1).StartsWith("NN")) Err("fond", i, i, "fond of", "“Fond” is followed by “of.”", "adj-complements");
            if (x == "on" && Regex.IsMatch(y, @"^\d{1,2}:\d\d$")) Err("at-time", i, i, "at", "Use “at” with clock times.", "prep-time");
            if (x is "in" or "on" or "at" && y is "last" or "next" && TimeUnits.Contains(z) && T(i - 1) is not "RP" && Punct(i + 3)) Err("no-prep-time", i, i, "", "Do not use a preposition before “last” or “next” + time.", "prep-time");
            if (x == "because" && y == "of" && T(i + 2) == "PRP" && SubjPron.Contains(z) && z is not ("it" or "you") && Fin(i + 3)) Err("because-of", i + 1, i + 1, "", "Use “because” before a clause and “because of” before a noun phrase.", "conj-subordinating");
            if (x == "because" && !w.Skip(i + 1).Any(q => V(q.Index)) && T(i + 1) is "DT" or "PRP$" && N - i <= 6) Err("because-of", i, i, "because of", "Use “because of” before a noun phrase.", "conj-subordinating");
            if (x == "neither" && w.Skip(i + 1).Take(4).FirstOrDefault(q => q.Lower == "or") is { } or) Err("neither-nor", or.Index, or.Index, "nor", "“Neither” is paired with “nor.”", "conj-correlative");
            if (x is "all" && T(i + 1) == "NN" && !Uncountable.Contains(y) && Morphology.Count(y, "NN") > 0 && Morphology.IsNounBase(y) && Fin(i + 2) && y is "student" or "teacher" or "child" or "person" or "country" or "book" or "car" or "worker" or "employee" or "house" or "city") Err("all-plural", i + 1, i + 1, Morphology.Plural(y), "Use a plural noun after “all.”", "quantifiers-advanced");
            if (x is "most" && y == "of" && T(i + 2) is "NNS" || x is "most" && y == "of" && z == "people") Err("most-of", i + 1, i + 1, "", "Use “most” directly before a noun, or “most of the.”", "quantifiers-advanced");
            if (x == "a" && y == "little" && T(i + 2) == "NNS" && i + 3 >= N - 1) Err("a-few", i + 1, i + 1, "few", "Use “a few” with plural nouns.", "quantifiers");
            if (x == "a" && y == "such") Err("such-a", i, i + 1, "such a", "The article follows “such.”", "det-order");
            if (x == "a" && y == "so" && T(i + 2) == "JJ") Err("such-a", i, i + 1, "such a", "Use “such a” + adjective + noun.", "det-order");
            if (x is "the" or "a" && T(i + 1) == "PRP$" && y != "her") Err("det-double", i, i, x == "the" ? "" : null, "Use only one central determiner before a noun.", "det-order");
            if (x == "too" && y == "much" && T(i + 2) == "JJ" && Punct(i + 3)) Err("too-much", i + 1, i + 1, "", "Use “too,” not “too much,” before an adjective.", "adv-degree-focus");
            if (x == "very" && T(i + 1) is "JJR" or "RBR") Err("very-er", i, i, "much", "Use “much” or “far” to strengthen a comparative.", "comp-advanced");
            if (x == "as" && T(i + 1) == "JJR" && z == "as") { string b = y.EndsWith("er") ? y[..^2] : y; if (Morphology.Count(b, "JJ") == 0 && y.EndsWith("ier")) b = y[..^3] + "y"; if (Morphology.Count(b, "JJ") > 0) Err("as-as", i + 1, i + 1, b, "Use the base form of the adjective between “as” and “as.”", "comp-equality"); }
            if (T(i) == "NN" && y == "what" && z is "i" or "you" or "he" or "she" or "we" or "they" && i > 0 && L(i - 1) is "the" or "a") Err("what-that", i + 1, i + 1, "that", "“What” cannot follow a noun as a relative pronoun. Use “that.”", "pron-relative");
            if (x == "who" && y == "'s" && T(i + 2) == "NN" && L(i + 3) is "is" or "are" && i == 0) Err("whose", i, i + 1, "whose", "“Whose” shows possession. “Who’s” means “who is.”", "conf-pairs-1");
            if (x == "friend" && y == "of" && z is "me" or "him" or "us" or "them" && Punct(i + 3)) Err("of-mine", i + 2, i + 2, z switch { "me" => "mine", "him" => "his", "us" => "ours", _ => "theirs" }, "Use a possessive pronoun after “a friend of.”", "nouns-genitive");
            if (T(i).StartsWith("VB") && Lem(x) is "see" or "meet" or "know" or "invite" or "call" or "help" or "tell" or "like" or "love" && y is "he" or "they" or "we" && !V(i + 2) && Punct(i + 2) | T(i + 2) is "IN" or "RB") Err("case", i + 1, i + 1, y switch { "he" => "him", "they" => "them", _ => "us" }, "Use an object pronoun after the verb.", "pron-case");
            if (T(i).StartsWith("VB") && Lem(x) is "invite" or "see" or "help" or "meet" or "tell" or "ask" && w.Skip(i + 1).Take(4).FirstOrDefault(q => q.Lower == "i" && L(q.Index - 1) == "and" && Punct(q.Index + 1)) is { } obj) Err("case", obj.Index, obj.Index, "me", "Use an object pronoun after the verb.", "pron-case");
            if (i == 0 && x == "me" && CanBeVerb(y)) Err("case", 0, 0, "I", "Use a subject pronoun before the verb.", "pron-case");
            if (T(i) == "PRP" && SubjPron.Contains(x) && y == "not" && Lem(z) is var nb && CanBeVerb(nb) && T(i + 2) is "VBZ" or "VBP" && !blocked && nb != "be") Err("do-support", i + 1, i + 2, (T(i + 2) == "VBZ" ? "does not " : "do not ") + nb, "Make a verb negative with “do not,” “does not,” or “did not.”", "neg-basics");
            if (i == 0 && x is "is" or "was" && i == 0 && (y is "very" or "clear" or "important" or "necessary" or "raining" or "cold" or "hot" || T(1) == "JJ") && w[^1].Text == ".") Err("dummy-it", 0, 0, "it " + x, "An English sentence needs a subject. Use “it.”", "pron-personal");
            if (i == 0 && x is "who" or "what" && y is "did" && T(2) == "VB" && i == 0 && z is "call" or "happen" or "come" or "win" or "break" or "say") Err("subject-question", 1, 2, Morphology.Past(z), "When the question word is the subject, do not use “did.”", "q-subject-object");
            if (x is "asked" && y is "me" or "him" or "her" or "us" or "them" && z == "that" && T(i + 3) == "PRP") Err("ask-if", i + 2, i + 2, "if", "Report a yes/no question with “if” or “whether.”", "reported-questions");
            if (Wh.Contains(x) && i > 0 && L(i - 1) is "know" or "asked" or "ask" or "wonder" or "me" or "knows" or "remember" && y is "do" or "does" or "did" && T(i + 2) == "PRP" && CanBeVerb(L(i + 3)) && !(L(i - 1) == "me" && Lem(L(i - 2)) is not ("tell" or "ask")))
                { string v = L(i + 3); Err("embedded-order", i + 1, i + 3, z + " " + (y == "did" ? Morphology.Past(v) : y == "does" ? Morphology.ThirdPerson(v) : v), "Inside another sentence, a question keeps statement order, without “do.”", "q-indirect"); }
            if (x is "wish" or "wishes" && T(i + 1) == "PRP" && L(i + 2) is "have" or "am" or "can" or "know" or "is" or "are") Err("wish-past", i + 2, i + 2, L(i + 2) switch { "have" => "had", "can" => "could", "know" => "knew", _ => "were" }, "Use a past form after “wish” for a present situation.", "cond-wish");
            if (x is "wish" or "wishes" && T(i + 1) == "PRP" && L(i + 2) == "would" && L(i + 3) == "be") Err("wish-past", i + 2, i + 3, "were", "Use “were” after “wish” for an unreal present state.", "cond-wish");
            if (i == 0 && x == "if" && T(1) == "PRP" && z == "would" && L(3) == "have" && T(4) is "JJR" or "JJ" or "DT" or "NN" or "NNS" or "CD") Err("if-would", 2, 3, "had", "Use the past simple, not “would,” after “if” in an unreal condition.", "cond-unreal");
            if (x == "unless" && T(i + 1) == "PRP" && L(i + 2) is "do" or "does" && Not(i + 3) && T(i + 4) == "VB") Err("unless", i + 2, i + 4, L(i + 2) == "does" ? Morphology.ThirdPerson(L(i + 4)) : L(i + 4), "“Unless” already means “if not.”", "cond-alternatives");
            if (x is "never" && i == 0 && T(1) == "PRP" && z is "have" or "has" or "did" or "had") Err("inversion", 1, 2, z + " " + w[1].Text, "After a negative word at the start of a sentence, put the auxiliary before the subject.", "inversion-negative");
            if (T(i).StartsWith("VB") && Lem(x) is "turn" or "pick" or "put" or "take" or "give" or "throw" or "call" && y is "off" or "on" or "up" or "away" or "out" or "down" && z is "it" or "them" or "him" or "me" && Punct(i + 3)) Err("particle", i + 1, i + 2, z + " " + y, "A pronoun object goes between the verb and the particle.", "verbs-phrasal");
            if (Lem(x) == "be" && y is "happened" or "occurred" or "died" && T(i + 1) is "VBN" or "VBD") Err("no-passive", i, i, "", $"“{Lem(y)}” has no object, so it has no passive.", "verbs-transitivity");
            if (T(i) == "MD" && y is "signed" or "finished" or "completed" or "done" or "paid" or "made" or "sent" && T(i + 1) == "VBN" && i > 0 && Noun(i - 1)) Err("modal-passive", i, i, x + " be", "A passive after a modal verb needs “be.”", "passive-tenses");
            if (Lem(x) == "be" && y is "build" or "send" or "spend" or "lend" && z is "in" or "by" or "to" or "on") Err("passive-participle", i + 1, i + 1, Morphology.Participle(y), "The passive needs a past participle.", "passive-basic");
            if (T(i) == "PRP" && y == "am" | y == "'m" && L(i + 2) == "boring" && L(i + 3) == "in") Err("ed-ing", i + 2, i + 2, "bored", "The -ed form describes how a person feels.", "part-basics");
            if (x is "good" or "useful" or "helpful" or "much" or "some" or "any" or "my" or "your" or "his" or "her" or "their" && y == "advise") Err("advice", i + 1, i + 1, "advice", "“Advice” is the noun; “advise” is the verb.", "conf-pairs-2");
            if (x is "no" or "an" or "any" or "the" or "big" or "bad" or "good" && y == "affect") Err("effect", i + 1, i + 1, "effect", "“Effect” is usually the noun.", "conf-pairs-2");
            if (Lem(x) == "borrow" && z is "your" or "a" or "the" or "some" && y is "me" or "him" or "us") Err("lend", i, i, x == "borrowed" ? "lent" : "lend", "You lend something to someone; you borrow it from someone.", "conf-pairs-2");
            if (Lem(x) == "go" && y == "to" && L(i + 2) == "the" && L(i + 3) == "bed") Err("go-to-bed", i + 2, i + 2, "", "Use no article in “go to bed.”", "art-special");
            if (x is "in" or "to" or "from" && y is "united" or "netherlands" or "philippines" && T(i) is "IN" or "TO" && (y != "united" || z is "states" or "kingdom" or "nations")) Err("the-name", i, i, x + " the", "This name takes “the.”", "art-names");
            if (x == "their" && T(i + 1) is "JJ" or "RB" && z is "again" or "." && y == "late") Err("their", i, i, "they're", "“They’re” means “they are.”", "conf-pairs-1");
            if (T(i) == "PRP" && x is "i" or "she" or "he" or "we" or "they" && y is "yesterday" && T(i + 2) == "VBD") Err("time-order", i + 1, i + 1, null, "Put a time expression at the beginning or the end of the clause.", "adv-placement");
            if (x is "feel" or "feels" or "felt" or "seem" or "seems" or "tastes" or "smells" or "looks" && y is "happily" or "sadly" or "deliciously" or "badly" or "angrily" or "beautifully" or "nervously" && Punct(i + 2)) Err("linking-adj", i + 1, i + 1, y switch { "happily" => "happy", "angrily" => "angry", "deliciously" => "delicious", _ => y[..^2] }, "Use an adjective, not an adverb, after a linking verb.", "verbs-linking");
        }

        void VerbGroups(int i)
        {
            string x = L(i); int k = i + 1; if (T(i) == "MD" && x is not ("ought" or "used") && !(x == "will" && T(i - 1) is "JJ" or "DT" or "PRP$"))
            {
                while (Not(k) || T(k) == "RB" || L(k) is "also") k++; bool inv = false; if (k == i + 1 && T(k) == "PRP" && SubjPron.Contains(L(k)) && i < 3) { k++; inv = true; while (Not(k)) k++; }
                if (L(i - 2) is not ("all" or "everything" or "anything" or "whatever" or "what" or "that" or "best") && L(k) == "to" && T(k) == "TO" && k == i + 1 + (k - i - 1) && T(k + 1) == "VB" && x is "can" or "could" or "must" or "should" or "may" or "might" or "will" or "would" && L(k) == "to" && T(k + 1) == "VB") Err("modal-to", k, k, "", $"Do not use “to” after the modal verb “{x}.”", "modal-basics");
                else if (T(k) is "VBZ" or "VBD" or "VBN" or "VBG" or "VBP" && k < N && (k - i <= 3))
                    if (!(L(k) is "have" or "be" or "do") && Morphology.VerbLemma(L(k)) is var b && b != L(k) && !(T(k) == "VBN" && (x == "'d" || Noun(i - 1) && L(k) is "signed" or "finished" or "completed" or "done" or "paid" or "made" or "sent")) && !(T(k) == "VBG" && (inv || !Sure(k, 3))) && Sure(k, 1)) Err("modal-base", k, k, b, $"Use the base form after the modal verb “{(x == "ca" ? "can" : x == "wo" ? "will" : x)}”: “{b}.”", "modal-basics");
            }
            if (x is "do" or "does" or "did" && V(i))
            {
                k = i + 1; bool neg = false; while (Not(k)) { neg = true; k++; } bool subjSeen = false;
                if (!neg || k < N && T(k) == "PRP" && i < 3) { int q = k; if (SubjPron.Contains(L(q))) { q++; subjSeen = true; } else if (T(q) is "DT" or "PRP$" && Noun(q + 1)) { q += 2; subjSeen = true; } else if (T(q) is "NNP") { q++; subjSeen = true; } if (subjSeen) { k = q; while (Not(k) || L(k) is "ever" or "really" or "usually" or "always" or "often" or "still") k++; } }
                else while (L(k) is "really" or "ever" or "even" or "always" or "usually" or "often") k++;
                if ((neg || subjSeen) && k < N && (T(k) is "VBZ" or "VBD" or "VBN" || PastOnly(L(k))) && Morphology.VerbLemma(L(k)) is var b && b != L(k)) Err("do-base", k, k, b, $"After “{x}{(neg ? " not" : "")},” use the base form “{b}.” “{x}” already shows the tense.", x == "did" ? "tense-past-simple" : "tense-present-simple");
            }
            if (x is "have" or "has" or "had" or "'ve" && V(i))
            {
                k = i + 1; while (Not(k) || L(k) is "already" or "just" or "ever" or "recently" or "always" or "also" or "finally" or "yet") k++; if (k == i + 1 && SubjPron.Contains(L(k)) && i < 3) { k++; while (Not(k) || L(k) is "already" or "ever") k++; }
                string f = L(k); if (k < N && T(k).StartsWith("VB") && Morphology.VerbLemma(f) is var b && Morphology.Irregular.TryGetValue(b, out var iv) && !iv.Participle.Contains(f) && b != "be" && b != "have" && (iv.Past.Contains(f) && T(k) is "VBD" or "VBN" || f == b && T(k) is "VB" or "VBP" && k > i + 1 && x != "had"))
                    Err("participle", k, k, iv.Participle[0], $"Use the past participle “{iv.Participle[0]}” after “{x}.”", "tense-present-perfect");
            }
            if (Lem(x) == "be" && T(i).StartsWith("VB"))
            {
                k = i + 1; while (Not(k) || T(k) == "RB") k++; string f = L(k), b = Morphology.VerbLemma(f);
                if (k < N && T(k) is "VBD" or "VBN" && Morphology.Irregular.TryGetValue(b, out var iv) && iv.Past.Contains(f) && !iv.Participle.Contains(f) && b != "be" && f is not ("broke" or "lay" or "saw" or "found")) Err("passive-participle", k, k, iv.Participle[0], $"Use the past participle “{iv.Participle[0]}” after a form of “be.”", "passive-basic");
                if (k < N && f is "agree" or "disagree" or "depend" or "believe" or "think" && x is "am" or "is" or "are" or "'m" or "'re" && k < N) { bool sg = x is "is"; Err("am-agree", i, k, (Not(i + 1) ? sg ? "does not " : "do not " : "") + (sg && !Not(i + 1) ? Morphology.ThirdPerson(f) : f), $"“{f}” is a verb, so it does not need “be.”", "verbs-stative"); if (x.StartsWith('\'')) outp[^1] = outp[^1] with { Replacement = " " + outp[^1].Replacement }; }
                else if (k < N && T(k) is "VB" or "VBP" && k == i + 1 && x is "am" or "is" or "are" or "'m" or "'re" && Sure(k, 1) && Morphology.Count(f, "NN") + Morphology.Count(f, "JJ") == 0 && Morphology.IsVerbBase(f) && T(i - 1) is "PRP" or "NN" or "NNP" or "NNS") Err("be-base", k, k, Morphology.Ing(f), $"After “be,” use the -ing form for an action in progress: “{Morphology.Ing(f)}.” For a habit, drop “be” instead.", "tense-present-continuous");
                if (k < N && T(k) == "VBG" && Stative.Contains(b) && x is "am" or "is" or "are" or "'m" or "'re" or "'s" or "was" or "were" && Stative.Contains(b)) { bool past = x is "was" or "were"; bool sg = x is "is" or "'s"; bool neg = Not(i + 1); { string r = neg ? (past ? "did not " : sg ? "does not " : "do not ") + b : past ? Morphology.Past(b) : sg ? Morphology.ThirdPerson(b) : b; Err("stative", i, k, r, $"“{b}” describes a state, so it is normally not used in the progressive.", "verbs-stative"); if (x.StartsWith('\'')) outp[^1] = outp[^1] with { Replacement = " " + r }; } }
                if (f == "interesting" && L(k + 1) == "in") Err("ed-ing", k, k, "interested", "The -ed form describes how a person feels.", "part-basics");
            }
            if (T(i) == "TO" && T(i + 1) is "VBZ" or "VBD" && T(i) == "TO" && Sure(i + 1, 2) && Lem(L(i + 1)) is var tb && tb != L(i + 1)) Err("to-base", i + 1, i + 1, tb, "Use the base form after “to.”", "inf-basics");
            if (i == 0 && T(0) == "PRP" && SubjPron.Contains(x) && T(1) == "VBG" && L(1) != "being" && Sure(1, 3)) { string be = x == "i" ? "am" : x is "he" or "she" or "it" ? "is" : "are"; Err("missing-be", 1, 1, be + " " + L(1), "The progressive needs a form of “be” before the -ing verb.", "tense-present-continuous"); }
            if (i == 0 && x is "he" or "she" or "they" or "we" && T(1) == "JJ" && (Punct(2) || T(2) is "IN" or "RB") && Sure(1, 3)) Err("missing-be", 1, 1, (x is "he" or "she" ? "is " : "are ") + L(1), "An English sentence needs a verb. Use “be” before an adjective.", "sent-elements");
        }

        void Patterns(int i)
        {
            string x = L(i), b = V(i) ? Lem(x) : x; int k = i + 1;
            if (V(i) && TakesIng.Contains(b) && L(k) == "to" && T(k + 1) == "VB") Err("verb-ing", k, k + 1, Morphology.Ing(L(k + 1)), $"“{b}” is followed by the -ing form, not an infinitive.", "verb-catenative");
            if (V(i) && TakesTo.Contains(b) && b is not ("fail" or "offer" or "expect") && T(k) == "VBG" && Sure(k, 2)) Err("verb-to", k, k, "to " + Lem(L(k)), $"“{b}” is followed by an infinitive with “to.”", "verb-catenative");
            if (b == "look" && L(k) == "forward" && L(k + 1) == "to" && T(k + 2) == "VB" && Lem(L(k + 2)) == L(k + 2) && Morphology.Count(L(k + 2), "NN") <= Morphology.Count(L(k + 2), "VB")) Err("forward-ing", k + 2, k + 2, Morphology.Ing(L(k + 2)), "In “look forward to,” “to” is a preposition, so an -ing form follows.", "gerund-advanced");
            if (V(i) && b is "make" or "let" && (T(k) == "PRP" || T(k) is "NNP") && L(k + 1) == "to" && T(k + 2) == "VB" && !(b == "let" && L(i - 1) == "be")) Err("bare-inf", k + 1, k + 1, "", $"After “{b}” + object, use the base form without “to.”", "verbs-causative");
            if (V(i) && b == "suggest" && L(k) is "me" or "him" or "her" or "us" or "them" && b == "suggest" && L(k + 1) == "to" && T(k + 2) == "VB") Err("suggest", k, k + 1, "that " + (L(k) switch { "me" => "I", "him" => "he", "her" => "she", "us" => "we", _ => "they" }), "“Suggest” is not followed by an object and an infinitive.", "reporting-verbs");
            if (V(i) && b == "explain" && L(k) is "me" or "him" or "us" or "them") Err("explain", k, k, "to " + L(k), "Say “explain something to someone.”", "verb-patterns");
            if (V(i) && b == "say" && Lem(L(i - 1)) != "be" && L(k) is "me" or "him" or "us" or "them") Err("say-tell", i, i, x switch { "said" => "told", "says" => "tells", "saying" => "telling", _ => "tell" }, "“Tell” takes a person as its object; “say” does not.", "reporting-verbs");
            if (x == "used" && L(k) == "to" && T(k + 1) == "VBG" && T(i - 1) == "PRP") Err("used-to", k + 1, k + 1, Lem(L(k + 1)), "For a past habit, use “used to” + base verb. “Be used to” + -ing means “be accustomed to.”", "aspect-lexical");
            if (x is "without" or "before" or "after" or "by" or "of" or "about" or "in" or "for" or "at" or "from" && T(i) == "IN" && T(k) == "VB" && Sure(k, 1) && Morphology.Count(x == "" ? "" : L(k), "NN") <= Morphology.Count(L(k), "VB") && Morphology.IsVerbBase(L(k))) Err("prep-ing", k, k, Morphology.Ing(L(k)), "Use the -ing form of a verb after a preposition.", "gerund-basics");
            if (V(i) && b == "do" && !(w[i].Label.StartsWith("aux")) && (L(k) is "a" or "the" or "many" or "some") && L(k + 1) is "mistake" or "mistakes" or "decision" or "effort") Err("make-do", i, i, Same(x, "make"), "Say “make a mistake,” “make a decision,” and “make an effort.”", "conf-pairs-2");
            if (V(i) && b == "make" && (L(k) is "homework" or "housework" || T(k) == "PRP$" && L(k + 1) is "homework" or "housework" && T(k) == "PRP$")) Err("make-do", i, i, Same(x, "do"), "Say “do homework” and “do housework.”", "conf-pairs-2");
            if (V(i) && b == "have" && T(k) == "CD" && L(k + 1) is "years" or "year" && L(k + 2) == "old") Err("age", i, i, L(i - 1) == "i" ? "am" : x == "has" ? "is" : x == "had" ? "was" : "are", "English uses “be” for age.", "sent-patterns");
            if (V(i) && b == "go" && L(k) == "to" && L(k + 1) is "home" or "shopping" or "abroad" or "downtown" or "swimming" && b == "go" && (Punct(k + 2) || T(k + 2) is "IN" or "RB" or "NN")) Err("go-home", k, k, "", $"Say “go {L(k + 1)}” without “to.”", "prep-movement");
            if (T(i) == "PRP" && L(k) == "very" && T(k + 1) is "VBP" or "VBZ" or "VBD" && L(k) == "very" && Lem(L(k + 1)) != "be") Err("very-verb", k, k, "really", "“Very” does not modify a verb. Use “really,” or put “very much” after the object.", "adv-degree-focus");
            if (x == "enough" && T(k) == "JJ" && (Punct(k + 1) || L(k + 1) is "to" or "for") && Morphology.Count(L(k), "JJ") > 0) Err("enough", i, k, L(k) + " enough", "“Enough” follows an adjective.", "adv-degree-focus");
            if (x == "so" && T(k) == "JJ" && T(k + 1) == "NN" && L(k) is not ("much" or "little" or "many" or "few") && Sure(k + 1, 4) && ZeroNext(k + 1) && !Uncountable.Contains(L(k + 1)) && w[k].Head == k + 1) Err("such", i, i, "such " + (Morphology.StartsWithVowelSound(L(k)) == true ? "an" : "a"), "Use “such a” before an adjective and a singular noun.", "adv-degree-focus");
            // for / since / ago
            if (x == "since" && T(k) == "CD" && TimeUnits.Contains(L(k + 1)) && L(k + 2) != "ago") Err("for", i, i, "for", "Use “for” with a length of time.", "prep-time-duration");
            if (x == "since" && L(k) is "a" or "many" or "several" && TimeUnits.Contains(L(k + 1)) && L(k + 2) != "ago") Err("for", i, i, "for", "Use “for” with a length of time.", "prep-time-duration");
            if (x == "for" && T(k) == "CD" && Regex.IsMatch(L(k), "^(19|20)\\d\\d$") && w.Take(i).Any(z => z.Lower is "have" or "has" or "'ve" or "been") && !Noun(k + 1)) Err("since", i, i, "since", "Use “since” with the point when something began.", "prep-time-duration");
            if (x == "during" && T(k) == "CD" && TimeUnits.Contains(L(k + 1))) Err("for", i, i, "for", "Use “for” with a length of time. “During” answers the question “when?”", "prep-time-duration");
            // finished time with the wrong tense
            if (x is "yesterday" or "ago" || x is "night" or "week" or "month" or "year" && L(i - 1) == "last")
            {
                int from = x is "yesterday" ? i : x == "ago" ? -1 : i - 1; int stop = 0; for (int z = i; z >= 0; z--) if (w[z].Tag is "," or "." or ":" || L(z) is "that" or "because" or "but" or "since" or "who" or "which" or "than") { stop = z + 1; break; }
                var vb = w.Skip(stop).Take(i - stop).Where(z => V(z.Index)).ToList(); if (from == stop && vb.Count == 0) vb = [.. w.Skip(i + 1).Where(z => V(z.Index)).Take(2)];
                if (!w.Skip(stop).Take(i - stop).Any(z => z.Lower is "since" or "the" && L(z.Index + 1) == "last") && L(i - 2) != "the" && L(i - 2) != "since")
                {
                    if (vb.Count == 1 && vb[0].Tag is "VBP" or "VBZ" or "VB" && vb.Count == 1 && vb[0].Label is not ("xcomp" or "acl" or "ccomp") && T(vb[0].Index - 1) is "PRP" or "NN" or "NNP" or "NNS" or "RB" && Lem(vb[0].Lower) is var l0 && l0 is not ("be" or "say" or "think" or "remember" or "know") && Morphology.Past(l0) != vb[0].Lower && vb[0].Lower != "lay") Err("past-time", vb[0].Index, vb[0].Index, Morphology.Past(l0), "Use the past simple with a finished time.", "tense-past-simple");
                    else if (vb.Count == 2 && vb[0].Lower is "have" or "has" or "'ve" && vb.Count == 2 && vb[1].Tag is "VBN" or "VBD" && !Not(vb[0].Index + 1) && vb[1].Index - vb[0].Index <= 2 && vb[1].Index < i) { string pst = Lem(vb[1].Lower) == "be" ? L(vb[0].Index - 1) is "we" or "you" or "they" ? "were" : "was" : Morphology.Past(Lem(vb[1].Lower)); Err("perfect-past", vb[0].Index, vb[1].Index, (vb[0].Lower.StartsWith('\'') ? " " : "") + pst, "Do not use the present perfect with a finished time such as “yesterday.” Use the past simple.", "tense-present-perfect"); }
                }
            }
            if (i == 0 && x == "if" && T(1) is "PRP" && L(2) is "will" or "'ll" && i == 0 && T(3) == "VB") { bool sg = L(1) is "he" or "she" or "it"; Err("if-will", 2, 3, (L(2) == "'ll" ? " " : "") + (L(3) == "be" ? L(1) == "i" ? "am" : sg ? "is" : "are" : sg ? Morphology.ThirdPerson(L(3)) : L(3)), "In a condition about the future, use the present tense after “if.”", "cond-real"); }
            if (x == "if" && T(i + 1) == "PRP" && L(i + 2) is "would" && L(i + 3) == "have" && T(i + 4) is "VBN" or "VBD" && L(i - 1) is not ("know" or "wonder" or "wondered" or "asked" or "ask")) Err("if-would-have", i + 2, i + 3, "had", "For an unreal past condition, use “had” + past participle after “if.”", "cond-unreal");
            else if (i == 0 && x == "if" && T(1) == "PRP" && L(2) == "would" && T(3) == "VB" && L(3) is not ("like" or "have" or "be")) Err("if-would", 2, 3, Morphology.Past(L(3)), "Use the past simple, not “would,” after “if” in an unreal condition.", "cond-unreal"); else if (i == 0 && T(1) == "PRP" && L(2) == "would" && L(3) == "be" && L(4) != "so") Err("if-would", 2, 3, "were", "Use “were,” not “would be,” after “if” in an unreal condition.", "cond-unreal");
            if ((x is "until" or "when" && i == 0 || x == "soon" && L(k) == "as" || x is "until" or "after" or "before") && i + 3 < N) { int p = x == "soon" ? k + 1 : k; if (T(p) == "PRP" && L(p + 1) is "will" or "'ll" && T(p) == "PRP" && T(p + 2) == "VB" && !w.Any(z => z.Text == "?")) { bool sg = L(p) is "he" or "she" or "it"; Err("time-will", p + 1, p + 2, (L(p + 1) == "'ll" ? " " : "") + (L(p + 2) == "be" ? L(p) == "i" ? "am" : sg ? "is" : "are" : sg ? Morphology.ThirdPerson(L(p + 2)) : L(p + 2)), "Use the present tense, not “will,” in a time clause about the future.", "clauses-adverbial"); } }
            if (V(i) && !Linking.Contains(b) && T(k) == "JJ" && (Punct(k + 1) || L(k + 1) is "and" or "in" or "on" or "at" or "with") && Sure(k, 2) && Adverb(L(k)) is { } adv && !w[i].Label.StartsWith("aux")) Err("adverb", k, k, adv, $"Use the adverb “{adv}” to describe an action.", "adv-basics");
            if (V(i) && b is "do" or "play" or "work" or "sing" or "speak" or "drive" or "dance" or "write" or "swim" or "cook" && L(k) is "good" && (Punct(k + 1) || L(k + 1) is "in" or "on" or "at" or "today" or "yesterday")) Err("well", k, k, "well", "“Good” is an adjective. Use “well” to describe an action.", "adv-basics");
        }
        static string Same(string form, string to) => form.EndsWith("ing") ? Morphology.Ing(to) : form is "did" or "made" ? Morphology.Past(to) : form is "done" ? Morphology.Participle(to) : form is "does" or "makes" ? Morphology.ThirdPerson(to) : to;
        static string? Adverb(string a) => a switch { "careful" or "beautiful" or "perfect" or "serious" or "correct" or "bad" or "careless" or "polite" or "rude" or "fluent" or "successful" or "skillful" or "nervous" or "patient" or "immediate" or "sudden" or "complete" => a + "ly", "happy" => "happily", "angry" => "angrily", "quiet" => "quietly", "slow" => "slowly", _ => null };

        void Prepositions(int i)
        {
            string x = L(i), b = V(i) ? Lem(x) : x; int k = i + 1; string y = L(k);
            string key = Prep.ContainsKey(x) ? x : b; if (key == "married" && !(Lem(L(i - 1)) is "be" or "get" || T(i - 1) == "RB")) key = "";
            if (Prep.TryGetValue(key, out var p) && k < N && p.Wrong.Split(' ').Contains(y) && T(k) is "IN" or "TO" && Prep.ContainsKey(key) && Check(key, i, k)) Err("preposition", k, k, key == "arrive" && T(k + 1) == "NNP" ? "in" : p.Right, $"“{x}” is normally followed by “{(key == "arrive" ? "at” or “in" : p.Right)}.”", "prep-dependent");
            if (V(i) && b == "listen" && (T(k) is "NN" or "NNS" or "PRP" or "DT" or "PRP$") && L(k) is not ("carefully" or "all" or "this" or "that") && k < N && !Punct(k)) Err("listen-to", i, i, x + " to", "“Listen” needs “to” before its object.", "prep-dependent");
            if (V(i) && b is "discuss" or "mention" or "emphasize" && y == "about") Err("no-prep", k, k, "", $"“{b}” takes a direct object, without “about.”", "prep-dependent");
            if (V(i) && (b is "marry" && y == "with" && Lem(L(i - 1)) != "be" || b is "contact" or "resemble" && y is "with" or "to") && T(k + 1) is "PRP" or "NNP" or "DT" or "PRP$" && b is not "") Err("no-prep", k, k, "", $"“{b}” takes a direct object, without a preposition.", "prep-dependent");
            if (x == "despite" && y == "of") Err("despite-of", k, k, "", "Use “despite” or “in spite of,” not “despite of.”", "conj-meaning");
            if (x is "in" or "at" && y is "monday" or "tuesday" or "wednesday" or "thursday" or "friday" or "saturday" or "sunday" && x is "in" or "at" && !Noun(k + 1)) Err("on-day", i, i, "on", "Use “on” with days.", "prep-time");
            if (x is "in" or "on" && (T(k) == "CD" && L(k + 1) == "o'clock" || y is "midnight" or "noon")) Err("at-time", i, i, "at", "Use “at” with clock times.", "prep-time");
            if (x is "on" or "at" && (y is "january" or "february" or "april" or "june" or "july" or "august" or "september" or "october" or "november" or "december" && T(k + 1) != "CD" || T(k) == "CD" && Regex.IsMatch(y, "^(19|20)\\d\\d$") && Punct(k + 1))) Err("in-month", i, i, "in", "Use “in” with months and years.", "prep-time");
            if (x is "on" or "at" && y == "the" && L(k + 1) is "morning" or "afternoon" or "evening" && y == "the" && x is "on" or "at" && L(k + 2) is not ("of" or "before" or "after" or "that")) Err("in-morning", i, i, "in", "Say “in the morning,” “in the afternoon,” and “in the evening.”", "prep-time");
            if (x == "same" && y is "like" or "than") Err("same-as", k, k, "as", "Use “the same as.”", "comp-equality");
            if (x == "as" && T(k) is "JJ" or "RB" && L(k + 1) == "than" && L(i - 1) is not ("same" or "such")) Err("as-as", k + 1, k + 1, "as", "Comparisons of equality use “as...as.”", "comp-equality");
            if (V(i) && b == "prefer" && w.Skip(k).Take(5).FirstOrDefault(z => z.Lower == "than") is { } th && !w.Skip(k).Take(th.Index - k).Any(z => z.Lower is "to" or "rather" || z.Tag is "JJR" or "RBR")) Err("prefer-to", th.Index, th.Index, "to", "Use “prefer A to B.”", "prep-dependent");
        }
        bool Check(string key, int i, int k) => key switch
        {
            "good" or "bad" => T(k + 1) == "VBG" || L(k + 1) is "math" or "mathematics" or "english" or "tennis" or "soccer" or "chess" or "music" or "science" or "sports" or "drawing",
            "capable" => T(k + 1) is "VB", "wait" => T(k + 1) == "PRP" && L(k + 1) is not "you", "arrive" => T(k + 1) is "DT" or "NNP" or "PRP$", "succeed" => T(k + 1) is "VB" or "VBG", "afraid" => T(k + 1) is not "PRP" || L(k) == "from", "interested" => true, "full" => T(k + 1) is not ("DT" or "PRP$"),
            "tired" => T(i - 1) is "VBZ" or "VBP" or "VBD" or "RB" && T(k + 1) == "VBG", "similar" => true, "different" => true, "reason" => T(i) == "NN" && T(k + 1) is "DT" or "PRP$", "familiar" => false, "famous" => T(k + 1) is not "DT" || L(i - 1) is "is" or "was", "responsible" => true, "remind" => false, "object" => V(i), "search" => V(i), "aware" => true, "typical" => false, "congratulate" => true,
            "accuse" => true, "prevent" => false, "suffer" => true, "proud" => true, "belong" => false, "concentrate" => T(k + 1) is "DT" or "PRP$" or "VBG" && V(i), "rely" => true, "participate" => T(k + 1) is not "NNP", "composed" => true, "married" => T(k + 1) is not "CD", "apologize" => false, "satisfied" => true, "listen" => false, _ => true
        };

        void Compare(int i)
        {
            string x = L(i), y = L(i + 1);
            if (x is "more" or "most" && T(i + 1) is "JJR" or "JJS" or "RBR" && x is "more" or "most" && y is not ("more" or "less" or "most" or "least" or "fewer") && y is not ("inner" or "upper" or "lower")) Err("double-comparative", i, i, "", $"“{w[i + 1].Text}” is already {(y.EndsWith("st") ? "superlative" : "comparative")}. Do not add “{x}.”", "comp-basic");
            if (x == "more" && T(i + 1) is "JJ" or "RB" && Morphology.TakesEr(y) && L(i + 2) == "than" && T(i + 3) != "JJ") Err("er", i, i + 1, Morphology.Comparative(y), $"Short adjectives take -er: “{Morphology.Comparative(y)}.”", "comp-basic");
            if (x == "most" && T(i + 1) == "JJ" && Morphology.TakesEr(y) && L(i - 1) == "the") Err("est", i, i + 1, Morphology.Superlative(y), $"Short adjectives take -est: “{Morphology.Superlative(y)}.”", "comp-basic");
            if (T(i) == "JJR" && y is "that" or "as" && T(i) == "JJR" && T(i + 2) is "PRP" or "DT" or "NNP" && y == "as" && L(i - 1) is not ("as" or "much") && Punct(i + 3)) Err("than-as", i + 1, i + 1, "than", "Use “than” after a comparative.", "comp-basic");
        }

        void DoubleNegative()
        {
            for (int i = 0; i < N; i++)
            {
                if (L(i) is not ("n't" or "not" or "never" or "hardly" or "nobody" or "cannot") || L(i + 1) is "only" or "just" or "because" or "to" || i == 0) continue;
                for (int k = i + 1; k < N && k <= i + 7; k++)
                {
                    if (Punct(k) || L(k) is "and" or "but" or "or" or "because" or "that" or "if" or "when" or "who" or "than" or "so" or "nor" or "about" or "while" or "what") break; if (Fin(k)) break;
                    string? r = L(k) switch { "nothing" => "anything", "nobody" => "anybody", "none" => "any", "nowhere" => "anywhere", "no" when T(k) == "DT" && L(k + 1) is not ("one" or "longer" or "more" or "doubt" or "matter") => "any", "no" when L(k + 1) == "one" => "any", "never" when L(i) != "never" => "ever", "hardly" => "", _ => null };
                    if (r is null) continue; if (r == "" && k == i + 1 && L(i) == "n't") { bool can = L(i - 1) == "ca"; Err("double-negative", can ? i - 1 : i, i, can ? "can" : "", "“Hardly” is already negative.", "neg-words"); break; } bool noone = r == "any" && L(k + 1) == "one" && L(k) == "no"; Err("double-negative", k, noone ? k + 1 : k, noone ? "anyone" : r, "Standard English uses one negative word in a clause. Two negatives are common in some dialects.", "neg-words"); break;
                }
            }
        }

        void Clauses()
        {
            // although ... but / because ... so
            int comma = w.FirstOrDefault(z => z.Text == ",")?.Index ?? -1;
            if (comma > 2 && L(0) is "although" or "though" && comma > 2 && L(comma + 1) is "but") Err("although-but", comma + 1, comma + 1, "", "Use either “although” or “but,” not both.", "conj-meaning");
            if (comma > 2 && L(0) is "because" or "since" && comma > 2 && L(comma + 1) == "so" && T(comma + 2) is "PRP" or "DT" or "NN" or "NNP") Err("because-so", comma + 1, comma + 1, "", "Use either “because” or “so,” not both.", "conj-meaning");
            // comma splice
            for (int c = 2; c < N - 2; c++)
            {
                if (w[c].Text != ",") continue; int st = 0; for (int z = c - 1; z >= 0; z--) if (w[z].Text is "," or ";" or ":" or "—" or "(" or "\"" or "“") { st = z + 1; break; }
                bool adv = L(c + 1) is "however" or "therefore" or "moreover" or "consequently" or "nevertheless" or "furthermore" or "otherwise" or "then"; int p = adv ? c + 2 : c + 1; if (adv && w.ElementAtOrDefault(p)?.Text == ",") p++;
                bool subj2 = SubjPron.Contains(L(p)) && T(p) == "PRP" || adv && (T(p) is "DT" or "PRP$" or "NNP" or "NNS"); if (!subj2) continue; int v2 = p + 1; while (v2 < N && T(v2) is "RB" or "NN" or "JJ" or "NNS" && v2 < N && v2 < p + 4) v2++; if (!Fin(v2) && !(L(v2) is "n't")) continue;
                if (Lem(L(v2)) is "think" or "believe" or "guess" or "suppose" or "say" or "know" or "hope" or "mean" or "ask" or "see" or "seem" or "reply" or "add" or "explain" or "feel" or "tell" or "fear" or "admit" or "bet" or "imagine" or "swear" or "wonder" or "assume" or "understand" && (v2 + 1 >= N || Punct(v2 + 1))) continue;
                var first = w.Skip(st).Take(c - st).ToList(); int fs = st; bool opens = L(st) is "and" or "but" or "so" or "or" or "yet"; if (opens) fs++; if (L(fs) == "however" || L(fs + 1) is "as" or "though" || Subordinators.Contains(L(fs)) || Wh.Contains(L(fs)) || L(fs) == "the" && T(fs + 1) is "JJR" or "RBR" || L(fs) is "had" or "were" or "should" or "no" or "neither" or "not" or "every") continue; if (st > 0 && Subordinators.Contains(L(0))) continue;
                if (first.Take(3).Any(z => z.Lower is "if" or "unless" or "when" or "because")) continue;
                int s1 = first.FindIndex(z => z.Tag is "PRP" or "NN" or "NNS" or "NNP" or "DT" or "EX"); int f1 = first.FindIndex(z => Fin(z.Index)); if (s1 < 0 || f1 <= s1 || s1 > 3) continue; if (T(st) == "VBG" || T(st) == "VBN" || T(st) == "IN" && !first.Any(z => z.Index > st + 1 && T(z.Index) == "PRP" && Fin(z.Index + 1)) || T(st) == "TO") continue;
                if (first.Take(f1).Any(z => z.Lower is "who" or "which" or "that" or "when" or "whether" or "where") && !first.Skip(f1 + 1).Any(z => Fin(z.Index))) continue; if (src[..w[c].Token.Start].Count(ch => ch is '"' or '“') % 2 == 1) continue;
                bool series = w.Skip(c + 1).Any(z => z.Text == "," && SubjPron.Contains(L(z.Index + 1))) || w.Skip(c + 1).Any(z => z.Text == ",") && w.Skip(c + 1).Any(z => z.Lower == "and"); if (L(st) is "whatever") continue;
                if (adv && L(c + 1) == "then") { if (first.Any(z => z.Lower == "if")) continue; }
                Add("comma-splice", series ? IssueKind.Possible : IssueKind.Error, c, c, ";", "A comma alone cannot join two complete sentences. Use a semicolon, a period, or a comma with a conjunction such as “and.”", "errors-boundaries"); break;
            }
            // fragment: a lone dependent clause
            if (N > 3 && w[^1].Text is "." or "!" && L(0) is "because" or "although" or "unless" or "whereas" or "if" && comma < 0 && w.FirstOrDefault(z => z.Label == "root") is { } root && s.Children(root.Index).Any(z => z.Index == 0 && z.Label == "mark") && w.Count(z => Fin(z.Index)) == 1) Add("fragment", IssueKind.Possible, 0, N - 2, null, "This looks like a dependent clause standing alone. Connect it to a main clause.", "errors-boundaries");
            // embedded question order
            for (int i = 1; i + 2 < N; i++)
            {
                if (L(i) is not ("where" or "what" or "when" or "why" or "how" or "who") || L(i + 1) is not ("is" or "are" or "was" or "were") || !(L(i - 1) is "know" or "wonder" or "me" or "understand" or "remember" or "asked" or "ask" or "see" or "forgot" or "knows" or "him" or "her")) continue; if (L(i - 1) is "me" or "him" or "her" && !(Lem(L(i - 2)) is "tell" or "ask" or "show")) continue;
                int e = i + 2; if (!(T(e) is "DT" or "PRP$" or "PRP" or "NNP")) continue; if (T(e) != "PRP") { while (T(e) is "DT" or "PRP$" or "JJ" or "NN" or "NNP" or "NNS" && e < N) e++; e--; } if (!Punct(e + 1)) continue; if (L(i) is "who" or "what" && T(e) != "PRP") { Add("embedded-order", IssueKind.Possible, i + 1, e, Between(i + 2, e) + " " + L(i + 1), "Inside another sentence, a question normally keeps statement order.", "q-indirect"); continue; }
                Err("embedded-order", i + 1, e, Between(i + 2, e) + " " + L(i + 1), "Inside another sentence, a question keeps statement order: subject, then verb.", "q-indirect");
            }
        }

        void Questions()
        {
            if (N < 4 || w[^1].Text != "?") return; int i = Array.FindIndex([.. w], z => z.Lower is "where" or "when" or "why" or "how" or "what"); if (i != 0) return; int p = 1; if (L(0) == "how" && L(1) is "often" or "long" or "much" or "far" && L(0) == "how") p = 2; if (L(p) is not ("i" or "you" or "he" or "she" or "it" or "we" or "they")) return;
            int v = p + 1; bool sg = L(p) is "he" or "she" or "it"; string x = L(v);
            if (x is "is" or "are" or "was" or "were" or "am" || T(v) == "MD" || x is "do" or "does" or "did" && Not(v + 1) || x is "have" or "has" && T(v + 1) == "VBN") { bool neg = L(v + 1) == "n't"; Err("question-order", p, neg ? v + 1 : v, (neg ? Between(v, v + 1) : w[v].Text) + " " + w[p].Text, "In a direct question, put the auxiliary before the subject.", "q-wh"); }
            else if (T(v) is "VBP" or "VB" or "VBZ") Err("question-do", p, v, (sg ? "does " : "do ") + w[p].Text + " " + Lem(x), "A question with a main verb needs “do,” “does,” or “did.”", "q-wh");
            else if (T(v) == "VBD") Err("question-do", p, v, "did " + w[p].Text + " " + Lem(x), "A question with a main verb needs “do,” “does,” or “did.”", "q-wh");
        }

        void Ends()
        {
            var f = w[0]; if (char.IsLower(f.Text[0]) && f.Text != "i" && !NoApostrophe.ContainsKey(f.Lower) && (f.Token.Start == 0 || Regex.IsMatch(src[..f.Token.Start], @"([.?!]|^)[\s""“(]*$"))) { if (outp.FindIndex(o => o.Start == f.Token.Start && o.Replacement is { Length: > 0 }) is var j && j >= 0) outp[j] = outp[j] with { Replacement = char.ToUpper(outp[j].Replacement![0]) + outp[j].Replacement![1..] }; else outp.Add(new("capital-start", IssueKind.Error, f.Token.Start, 1, f.Text[..1].ToUpperInvariant(), "Begin a sentence with a capital letter.", "caps-typography")); }
            var last = w[^1]; bool hasVerb = w.Any(z => Fin(z.Index) || z.Tag == "VB"); bool q = N > 2 && (L(0) is "where" or "why" or "how" or "what" or "who" or "when" && (T(1) is "MD" || L(1) is "is" or "are" or "do" or "does" or "did" or "was" or "were" or "has" or "have") && T(2) is "PRP" or "DT" or "PRP$" or "NNP" || L(0) is "do" or "does" or "did" or "is" or "are" or "can" or "could" or "will" or "would" or "was" or "were" or "have" or "has" && T(1) == "PRP");
            if (last.Text is "." && q) Err("question-mark", N - 1, N - 1, "?", "End a direct question with a question mark.", "punct-end");
            else if (hasVerb && N > 3 && !Punct(N - 1) && !last.Text.EndsWith('.') && Regex.IsMatch(src[last.Token.End..], @"^\s*(\n|$)")) outp.Add(new("end-mark", IssueKind.Error, last.Token.End, 0, q ? "?" : ".", q ? "End a direct question with a question mark." : "End a sentence with a period, a question mark, or an exclamation point.", "punct-end"));
        }

        void Style_(int i)
        {
            string x = L(i), y = L(i + 1); void St(int t, string? r, string m, string topic) => Add("style", IssueKind.Style, i, t, r, m, topic);
            if (British.TryGetValue(x, out var am) && T(i) != "NNP") St(i, am, $"“{w[i].Text}” is a British or older form. American English uses “{am}.”", "var-american-british");
            if (x is "gon" && y == "na" || x is "wan" && y == "na" || x is "got" && y == "ta") St(i + 1, x switch { "gon" => "going to", "wan" => "want to", _ => "have to" }, "This spelling imitates speech. Use the full form in writing.", "var-american-informal"); if (x is "gonna" or "wanna" or "gotta") St(i, x switch { "gonna" => "going to", "wanna" => "want to", _ => "have to" }, "This spelling imitates speech. Use the full form in writing.", "var-american-informal");
            if (x == "ai" && y == "n't") St(i + 1, null, "“Ain’t” is common in many dialects but is not used in formal standard English.", "var-nonstandard");
            if (x == "due" && y == "to" && L(i + 2) == "the" && L(i + 3) == "fact" && L(i + 4) == "that") St(i + 4, "because", "“Because” says the same thing in one word.", "errors-style");
            if (x == "in" && y == "order" && L(i + 2) == "to") St(i + 2, "to", "“To” is usually enough.", "errors-style");
            if (x is "very" or "most" or "more" && y == "unique") St(i + 1, "unique", "Some readers hold that “unique” has no degrees.", "adj-gradable");
            if (x == "reason" && w.Skip(i + 1).Take(9).FirstOrDefault(z => z.Lower == "because" && L(z.Index - 1) is "is" or "was" && z.Lower == "because") is { } bc) Add("style", IssueKind.Style, bc.Index, bc.Index, "that", "Careful writers prefer “the reason is that.”", "errors-style");
            if (x is "try" or "sure" && y == "and" && T(i + 2) == "VB" && T(i - 1) is "TO" or "MD" or "VB" && x is "try" or "sure") Add("style", IssueKind.Style, i + 1, i + 1, "to", "“Try and” is informal. Use “try to” in formal writing.", "register");
            if (x is "return" or "returned" or "repeat" or "repeated" && y is "back" or "again" && x is "return" or "returned" or "repeat" or "repeated") Add("style", IssueKind.Style, i + 1, i + 1, "", $"“{w[i].Text}” already includes this meaning.", "errors-style");
            if (x == "different" && y == "than" && T(i + 2) is "PRP" or "DT" or "NNP" && Punct(i + 3)) Add("style", IssueKind.Style, i + 1, i + 1, "from", "“Different from” is the safest choice in edited American English.", "prep-dependent");
        }
    }
}
