using System.Text;
using System.Text.RegularExpressions;
using GrammarMaster.Core;
using GrammarMaster.Engine.Nlp;
namespace GrammarMaster.Content;

/// <summary>Compiles the plain-text lesson sources into validated JSON packs. See documentation/CONTENT-FORMAT.md.</summary>
public static partial class Compiler
{
    const string Version = "1.2.0";
    [GeneratedRegex(@"\s/\s|(?<=[.?!])/(?=[A-Z])")] private static partial Regex AltSplit();

    public static ContentPack Compile(string dir, NlpPipeline nlp)
    {
        var domains = new List<DomainInfo>(); var index = new List<IndexEntry>(); var topics = new List<Topic>();
        int part = 0; string partTitle = ""; int sec = 0, n = 0;
        foreach (var l in File.ReadLines(Path.Combine(dir, "master-index.txt")).Concat(File.ReadLines(Path.Combine(dir, "extra-index.txt"))))
        {
            var t = l.Split('|');
            if (t[0] == "P") { part = int.Parse(t[1]); partTitle = t[2]; }
            else if (t[0] == "S") { sec = int.Parse(t[1]); n = 0; domains.Add(new(Sid(sec), sec, t[2], part, partTitle)); }
            else if (t[0] == "I") index.Add(new($"{Sid(sec)}-{++n:00}", Sid(sec), t[1], CoverageStatus.Pending, []));
        }
        foreach (var f in Directory.GetFiles(dir, "s??-??.txt").Order(StringComparer.Ordinal).Append(Path.Combine(dir, "business.txt"))) ParseTopics(f, topics, nlp);
        var terms = File.ReadLines(Path.Combine(dir, "terms.txt")).Where(l => l.Length > 0).Select(l => l.Split('|')).ToList();
        string Slug(string s) => "term-" + Regex.Replace(s.ToLowerInvariant(), "[^a-z0-9]+", "-");
        var termList = terms.Select(t => new Term(Slug(t[0]), t[0], t[1], t[2], [.. t[4].Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)], t[3])).OrderBy(t => t.Name).ToList();
        var names = termList.Select(t => t.Name).ToHashSet();
        foreach (var t in termList) foreach (var s in t.SeeAlso) if (!names.Contains(s)) throw new InvalidDataException($"Term '{t.Name}' refers to unknown term '{s}'");
        MapIndex(Path.Combine(dir, "master-index-map.txt"), index, topics, termList);
        // Related topics: explicit neighbors through the many-to-many index, plus topics that build on this one.
        var bySection = index.SelectMany(e => e.Topics.Select(t => (e.DomainId, t))).Distinct().ToLookup(x => x.DomainId, x => x.t); var sectionsOf = index.SelectMany(e => e.Topics.Select(t => (e.DomainId, t))).Distinct().ToLookup(x => x.t, x => x.DomainId);
        for (int i = 0; i < topics.Count; i++)
        {
            var t = topics[i];
            var score = new Dictionary<string, double>();
            foreach (var s in sectionsOf[t.Id]) foreach (var o in bySection[s]) if (o != t.Id) score[o] = score.GetValueOrDefault(o) + 1.0 / bySection[s].Count();
            foreach (var o in topics.Where(o => o.Prerequisites.Contains(t.Id))) score[o.Id] = score.GetValueOrDefault(o.Id) + 0.5;
            foreach (int near in new[] { i - 1, i + 1, i - 2, i + 2 }) if (score.Keys.Count(k => !t.Prerequisites.Contains(k)) < 2 && near >= 0 && near < topics.Count) score.TryAdd(topics[near].Id, 0.01); // neighbors in the curriculum
            topics[i] = t with { Order = i, Related = [.. score.Where(k => !t.Prerequisites.Contains(k.Key)).OrderByDescending(k => k.Value).ThenBy(k => k.Key, StringComparer.Ordinal).Take(6).Select(k => k.Key)] };
        }
        return new ContentPack
        {
            PackId = "grammarmaster-core", Version = Version, Title = "GrammarMaster Core Content",
            Sources = [.. File.ReadLines(Path.Combine(dir, "sources.txt")).Where(l => l.Length > 0).Select(l => l.Split('|')).Select(s => new SourceInfo(s[0], s[1], s[2], s[3], s[4], s[5]))],
            Domains = domains, Index = index, Topics = topics, Terms = termList, Comparisons = Comparisons(Path.Combine(dir, "comparisons.txt")),
            Passages = Passages(Path.Combine(dir, "passages.txt"), topics), WritingTasks = WritingTasks(Path.Combine(dir, "writing.txt")), Translations = [.. Translations(Path.Combine(dir, "glossary.txt"), termList), .. BanglaTerms(Path.Combine(dir, "bangla", "terms.txt"), termList)], Explanations = Bangla(Path.Combine(dir, "bangla"))
        };
    }
    static string Sid(int n) => $"S{n:00}";

    static void ParseTopics(string file, List<Topic> into, NlpPipeline nlp)
    {
        Topic? cur = null; Rule? rule = null; int line = 0; string where = Path.GetFileName(file);
        Exception Bad(string m) => new InvalidDataException($"{where}:{line}: {m}");
        string[] Cols(string s, int n) { var c = s.Split(" | "); return c.Length == n ? [.. c.Select(x => x.Trim())] : throw Bad($"expected {n} columns, found {c.Length}"); }
        void Finish() { if (cur is not null) { cur.Sources.Sort(string.CompareOrdinal); cur.Prerequisites.Sort(string.CompareOrdinal); into.Add(Derive(cur, nlp)); } }
        foreach (var raw in File.ReadLines(file))
        {
            line++; if (raw.Trim().Length == 0) continue; char k = raw[0]; string v = raw.Length > 2 ? raw[2..].Trim() : throw Bad("empty line body");
            if (k == '#')
            {
                Finish(); rule = null; var c = raw[2..].Split('|').Select(x => x.Trim()).ToArray();
                cur = new Topic { Id = c[0], DomainId = Sid(int.Parse(c[1])), Category = c[2], Title = c[3], Level = c[4], Difficulty = int.Parse(c[5]), Prerequisites = [.. c[6].Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)], Introduction = "", Application = "", Revision = "", Sources = ["gm-original", "descriptive-consensus"] };
                continue;
            }
            if (cur is null) throw Bad("content before the first topic");
            switch (k)
            {
                case 'i': cur = cur with { Introduction = v }; continue;
                case 'o': cur.Objectives.AddRange(v.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Select(Cap)); continue;
                case 'a': cur = cur with { Application = v }; continue;
                case 'r':
                    var r = Cols(v, 3); rule = new Rule { Id = $"{cur.Id}-R{cur.Rules.Count + 1}", Title = r[0], Status = Enum.Parse<RuleStatus>(r[1], true), Statement = r[2] }; cur.Rules.Add(rule); continue;
            }
            if (rule is null) throw Bad("rule content before the first rule");
            if (k == '@') { rule = int.TryParse(v, out int at) && at >= 1 && at <= cur.Rules.Count ? cur.Rules[at - 1] : throw Bad($"this lesson has no rule {v}"); continue; } // later additions to an earlier rule, so that question numbers never change
            switch (k)
            {
                case 'f': case 'g': case 'v':
                    var nr = k == 'f' ? rule with { Pattern = v } : k == 'g' ? rule with { Register = v } : rule with { Variation = v };
                    cur.Rules[cur.Rules.IndexOf(rule)] = nr; rule = nr; break;
                case 'u': rule.SubRules.Add(new($"{rule.Id}-U{rule.SubRules.Count + 1}", v)); break;
                case 'e': rule.Exceptions.Add(new($"{rule.Id}-X{rule.Exceptions.Count + 1}", v)); break;
                case '+': case '-': case '?': case '~':
                    var p = v.Split(" // ", 2); rule.Examples.Add(new($"{rule.Id}-E{rule.Examples.Count + 1}", k == '-' ? ExampleKind.Negative : k == '?' ? ExampleKind.Question : ExampleKind.Positive, p[0].Trim(), p.Length > 1 ? p[1].Trim() : null)); break;
                case 'x': case 's': case 'n':
                    var q = Cols(v, 2); var wr = q[0].Split(" => "); if (wr.Length != 2) throw Bad("a mistake needs 'wrong => right'");
                    rule.Mistakes.Add(new($"{rule.Id}-M{rule.Mistakes.Count + 1}", wr[0].Trim(), wr[1].Trim(), q[1], k switch { 's' => MistakeKind.Style, 'n' => MistakeKind.Misconception, _ => MistakeKind.Error })); break;
                case 'm': case 'c': case 'k': case 'y':
                    var m = v.Split(" | "); if (m.Length < 4) throw Bad("a choice question needs options and an explanation");
                    var opts = m[1..^1].Select(o => o.Trim()).ToList(); var right = opts.SingleOrDefault(o => o.StartsWith('*')) ?? throw Bad("mark exactly one option with *");
                    Add(cur, rule, k switch { 'c' => QuestionFormat.Contextual, 'k' => QuestionFormat.ClauseIdentification, 'y' => QuestionFormat.PartOfSpeech, _ => QuestionFormat.MultipleChoice }, m[0].Trim(), [.. opts.Select(o => o.TrimStart('*'))], [right[1..]], m[^1].Trim(), 1); break;
                case 'b': case 'w': case 't': case 'p': case 'z':
                    var a = Cols(v, 3); var fmt = k switch { 'b' => QuestionFormat.FillBlank, 'w' => QuestionFormat.VerbForm, 't' => QuestionFormat.Transformation, 'p' => QuestionFormat.Punctuation, _ => QuestionFormat.CompleteSentence };
                    Add(cur, rule, fmt, k == 'p' ? "Punctuate and capitalize correctly: " + a[0] : a[0], [], [.. Alts(a[1])], a[2], k is 't' or 'p' ? 2 : 1); break;
                default: throw Bad($"unknown line type '{k}'");
            }
        }
        Finish();
    }
    static string Cap(string s) => char.ToUpperInvariant(s[0]) + s[1..];
    public static IEnumerable<string> Alts(string s) => AltSplit().Split(s).Select(x => x.Trim());

    static void Add(Topic t, Rule? r, QuestionFormat f, string prompt, List<string> options, List<string> answers, string why, int points, string? id = null) =>
        t.Questions.Add(new Question { Id = id ?? $"{t.Id}-Q{t.Questions.Count(q => q.Id.StartsWith(t.Id + "-Q")) + 1}", TopicId = t.Id, RuleId = r?.Id, Format = f, Level = t.Level, Difficulty = t.Difficulty, Prompt = prompt, Options = options, Answers = answers, Explanation = why, Points = points });

    static bool IsPlainSentence(Example e) => Regex.IsMatch(e.Text, @"^[A-Z][^|→\[\]_]*[.!?]$") && Regex.Matches(e.Text, @"[.!?]").Count == 1 && e.Text.Count(c => c == ' ') >= 2;

    /// <summary>Adds correction, true/false, error-spotting, and word-order questions derived from authored, reviewed pairs.</summary>
    static Topic Derive(Topic t, NlpPipeline nlp)
    {
        int spot = 0, k = 0;
        var clean = t.Rules.Where(r => r.Status is RuleStatus.Strict or RuleStatus.Convention).SelectMany(r => r.Examples).Where(IsPlainSentence).Where(e => e.Note is null || !e.Note.Contains("informal")).Select(e => e.Text).Distinct().ToList();
        foreach (var r in t.Rules) foreach (var m in r.Mistakes.Where(m => m.Kind == MistakeKind.Misconception))
                Add(t, r, QuestionFormat.TrueFalse, $"Is this statement accurate?\n“{m.Wrong}”", ["Accurate", "Inaccurate"], ["Inaccurate"], $"{m.Right} {m.Why}", 1, m.Id + "-TF");
        foreach (var r in t.Rules) foreach (var m in r.Mistakes.Where(m => m.Kind == MistakeKind.Error))
            {
                k++; var rights = Alts(m.Right).ToList();
                Add(t, r, QuestionFormat.SentenceCorrection, "Correct this: " + m.Wrong, [], rights, m.Why, 2, m.Id + "-SC");
                bool showWrong = k % 2 == 1; string shown = showWrong ? m.Wrong : rights[0];
                Add(t, r, QuestionFormat.TrueFalse, $"Is this correct in standard written English?\n“{shown}”", ["Correct", "Incorrect"], [showWrong ? "Incorrect" : "Correct"], showWrong ? $"{m.Why} Correct version: {rights[0]}" : $"This is correct. {m.Why}", 1, m.Id + "-TF");
                var others = clean.Where(c => c != m.Wrong).Skip(spot * 3).Take(3).ToList();
                if (others.Count == 3 && spot < 2)
                {
                    var o = others.ToList(); o.Insert(k * 7 % 4, m.Wrong); spot++;
                    Add(t, r, QuestionFormat.ErrorIdentification, "Which sentence contains an error?", o, [m.Wrong], $"{m.Why} Correct version: {rights[0]}", 1, m.Id + "-EI");
                }
            }
        foreach (var r in t.Rules.Where(r => r.Status == RuleStatus.Strict))
        {
            var e = r.Examples.FirstOrDefault(e => e.Kind == ExampleKind.Question && IsPlainSentence(e) && Unambiguous(e.Text, nlp));
            if (e is null) continue;
            var words = e.Text.TrimEnd('?').Split(' ').ToList(); var shuffled = words.Select((w, i) => (w, h: LinearModel.Hash(9, e.Id, w, i.ToString()))).OrderBy(x => x.h).Select(x => x.w).ToList();
            if (shuffled.SequenceEqual(words)) shuffled.Reverse();
            Add(t, r, QuestionFormat.Rearrangement, "Put the words in order to make a question.", shuffled, [e.Text], $"The correct order is: {e.Text} {r.Statement}", 2, e.Id + "-RA"); break;
        }
        return t with { Revision = $"Before you move on, close the lesson and explain in your own words: {string.Join("; ", t.Rules.Select(r => r.Title.ToLowerInvariant()))}. Then take the topic quiz. GrammarMaster will schedule the next review in the Revision Center based on your score, starting with tomorrow." };
    }
    /// <summary>A word-order item is only used when no two content words could trade places.</summary>
    static bool Unambiguous(string s, NlpPipeline nlp)
    {
        var w = nlp.Analyze(s)[0].Words; int count = s.Split(' ').Length;
        return count is >= 4 and <= 8 && !s.Contains(',') && !s.Contains('"') && w.Count(x => x.Tag.StartsWith("NN") || x.Tag == "PRP") <= 2 && w.Count(x => x.Tag.StartsWith("NN")) <= 1 && w.Count(x => x.Tag.StartsWith("RB")) == 0 && w.Count(x => x.Tag.StartsWith("JJ")) <= 1
            && s.TrimEnd('?').Split(' ').Select(x => x.ToLowerInvariant()).Distinct().Count() == count;
    }

    static void MapIndex(string file, List<IndexEntry> index, List<Topic> topics, List<Term> terms)
    {
        var ids = topics.ToDictionary(t => t.Id); var map = index.ToDictionary(e => e.Id);
        foreach (var l in File.ReadLines(file).Where(l => l.Length > 0))
        {
            var (s, rest) = (int.Parse(l[..l.IndexOf(':')]), l[(l.IndexOf(':') + 1)..]);
            foreach (var seg in rest.Split(';'))
            {
                var p = seg.Trim().Split(' ', 2);
                foreach (var r in p[0].Split(','))
                {
                    var ab = r.Split('-').Select(int.Parse).ToArray();
                    for (int i = ab[0]; i <= ab[^1]; i++)
                        foreach (var t in p[1].Split(',')) { if (!ids.ContainsKey(t)) throw new InvalidDataException($"index map: unknown topic {t}"); var e = map[$"{Sid(s)}-{i:00}"]; if (!e.Topics.Contains(t)) e.Topics.Add(t); }
                }
            }
        }
        for (int i = 0; i < index.Count; i++)
        {
            var e = index[i]; if (e.Topics.Count == 0) continue;
            string text = string.Join(' ', e.Topics.Select(t => Text(ids[t]))) + ' ' + string.Join(' ', terms.Where(t => t.TopicId is not null && e.Topics.Contains(t.TopicId)).Select(t => t.Name + ' ' + t.Definition));
            index[i] = e with { Status = Names(e.Title, text) ? CoverageStatus.Covered : CoverageStatus.Partial };
        }
    }
    static string Text(Topic t) => string.Join(' ', new[] { t.Title, t.Introduction, t.Application, t.Category }.Concat(t.Objectives).Concat(t.Rules.SelectMany(r => new[] { r.Title, r.Statement, r.Pattern, r.Register, r.Variation }.Concat(r.SubRules.Select(x => x.Text)).Concat(r.Exceptions.Select(x => x.Text)).Concat(r.Examples.SelectMany(x => new[] { x.Text, x.Note })).Concat(r.Mistakes.SelectMany(m => new[] { m.Right, m.Why })))).OfType<string>());
    static readonly HashSet<string> Weak = ["of", "the", "and", "with", "vs", "in", "as", "to", "a", "an", "for", "after", "before", "or", "forms", "form", "usage", "structures", "structure", "constructions", "construction", "grammar", "sentences", "rules", "english", "verb", "verbs", "nouns", "noun", "historical", "framework", "changes", "expressions", "expression", "by", "not", "be", "types"];
    static string Stem(string w) => Regex.Replace(w.Length > 4 ? Regex.Replace(w, "(ations?|ives?|ional|ing|ies|ed|es|al|s|y|e|ly|ity|ion|ions|ical|ment)$", "") : w, "^$", w);
    /// <summary>True when every distinctive word of the entry title is actually discussed in the linked lessons.</summary>
    static bool Names(string title, string text)
    {
        var have = Regex.Matches(text.ToLowerInvariant(), "[a-z]+").Select(m => Stem(m.Value)).ToHashSet();
        var all = Regex.Matches(title.ToLowerInvariant().Replace("full stop", "period").Replace("exclamation mark", "exclamation point"), "[a-z]+").Select(m => m.Value).ToList();
        var need = all.Where(w => !Weak.Contains(w)).ToList(); if (need.Count == 0) need = all;
        return need.All(w => have.Contains(Stem(w)));
    }

    static List<Comparison> Comparisons(string file)
    {
        var res = new List<Comparison>();
        foreach (var l in File.ReadLines(file).Where(l => l.Length > 0))
        {
            var c = l[2..].Split(" | ").Select(x => x.Trim()).ToArray();
            if (l[0] == '=') res.Add(new("cmp-" + c[0], c[1], c[2], c[3], [], [.. c[4].Split(',')]));
            else res[^1].Sides.Add(new(c[0], c[1], c[2], [.. c[3].Split(" / ").Select(x => x.Trim())]));
        }
        return res;
    }

    static List<Passage> Passages(string file, List<Topic> topics)
    {
        var res = new List<Passage>(); var by = topics.ToDictionary(t => t.Id);
        foreach (var l in File.ReadLines(file).Where(l => l.Length > 0))
        {
            var c = l[2..].Split(" | ").Select(x => x.Trim()).ToArray();
            if (l[0] == '#') { res.Add(new(c[0], c[1], c[3], c[2], "", [])); continue; }
            var p = res[^1]; if (l[0] == '>') { res[^1] = p with { Text = p.Text == "" ? l[2..].Trim() : p.Text + "\n" + l[2..].Trim() }; continue; }
            if (!by.TryGetValue(c[0], out var t)) throw new InvalidDataException($"passage {p.Id}: unknown topic {c[0]}");
            bool choice = l[0] == 'm'; var opts = choice ? c[2..^1] : []; string prompt = p.Kind == "cloze" ? $"Gap ({c[1]})" : c[1];
            var answers = choice ? [opts.Single(o => o.StartsWith('*'))[1..]] : Alts(c[2]).ToList();
            p.Questions.Add(new Question { Id = $"{p.Id}-Q{p.Questions.Count + 1}", TopicId = c[0], Format = choice ? QuestionFormat.Contextual : QuestionFormat.FillBlank, Level = p.Level, Difficulty = Math.Clamp(Cefr.Rank(p.Level), 1, 5), Prompt = prompt, Options = Shuffle(p.Id + c[1], opts.Select(o => o.TrimStart('*'))), Answers = answers, Explanation = c[^1] });
        }
        return res;
    }
    static List<string> Shuffle(string key, IEnumerable<string> o) => [.. o.OrderBy(x => LinearModel.Hash(9, key, x)).ThenBy(x => x, StringComparer.Ordinal)];
    static List<WritingTask> WritingTasks(string file)
    {
        var res = new List<WritingTask>(); List<string> Items(string s) => [.. s.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)];
        foreach (var l in File.ReadLines(file).Where(l => l.Length > 0))
        {
            var v = l[2..].Trim(); var c = v.Split(" | ").Select(x => x.Trim()).ToArray();
            if (l[0] == '#') res.Add(new(c[0], c[3], c[1], c[2], "", int.Parse(c[4]), int.Parse(c[5]), [], [], [.. c[6].Split(',')], ""));
            else res[^1] = l[0] switch { 'p' => res[^1] with { Prompt = v }, 'c' => res[^1] with { Checklist = Items(v) }, 'h' => res[^1] with { Phrases = Items(v) }, 'z' => res[^1] with { Model = v }, _ => throw new InvalidDataException("writing.txt: " + l) };
        }
        return res;
    }
    static List<TermTranslation> Translations(string file, List<Term> terms)
    {
        var by = terms.ToDictionary(t => t.Name, t => t.Id); string[] lang = ["es", "bn", "zh"];
        return [.. File.ReadLines(file).Where(l => l.Length > 0).Select(l => l.Split('|')).SelectMany(c => lang.Select((g, i) => new TermTranslation(by[c[0]], g, c[1 + 2 * i], c[2 + 2 * i])))];
    }

    static IEnumerable<TermTranslation> BanglaTerms(string file, List<Term> terms) { var by = terms.ToDictionary(t => t.Name, t => t.Id); return File.ReadLines(file).Where(l => l.Length > 0).Select(l => l.Split('|')).Select(c => new TermTranslation(by[c[0]], "bn", c[1], c[2])); }
    [GeneratedRegex(@"^(\d+)(?:([uxm])(\d+))?$")] private static partial Regex BanglaKey();
    /// <summary>Reads the Bangla explanations: lessons-*.txt by lesson, questions-*.txt by lesson or passage, and help.txt and issues.txt by full key.</summary>
    static List<Explanation> Bangla(string dir)
    {
        var res = new List<Explanation>();
        foreach (var f in Directory.GetFiles(dir, "lessons-*.txt").Order(StringComparer.Ordinal))
        {
            string topic = "";
            foreach (var l in File.ReadLines(f).Where(l => l.Length > 0))
            {
                var c = l.Split(' ', 2); if (c.Length < 2) throw new InvalidDataException($"{f}: {l}");
                if (c[0][0] == '#') { topic = c[0][1..]; res.Add(new(topic, "bn", c[1].Trim())); continue; }
                string key = c[0] == "i" ? ExplanationKeys.Introduction(topic) : BanglaKey().Match(c[0]) is { Success: true } m ? $"{topic}-R{m.Groups[1]}" + (m.Groups[2].Success ? $"-{m.Groups[2].Value.ToUpperInvariant()}{m.Groups[3]}" : "") : throw new InvalidDataException($"{f}: {l}");
                res.Add(new(key, "bn", c[1].Trim()));
            }
        }
        foreach (var f in Directory.GetFiles(dir, "questions-*.txt").Order(StringComparer.Ordinal)) { string owner = ""; foreach (var l in File.ReadLines(f).Where(l => l.Length > 0)) if (l[0] == '#') owner = l[1..].Trim(); else { var c = l.Split(' ', 2); res.Add(new($"{owner}-Q{c[0]}", "bn", c[1].Trim())); } }
        foreach (var f in new[] { "help.txt", "issues.txt" }) foreach (var l in File.ReadLines(Path.Combine(dir, f)).Where(l => l.Length > 0)) { var c = l.Split(' ', 2); res.Add(new(c[0], "bn", c[1].Trim())); }
        return res;
    }

    public static string CoverageReport(ContentPack p)
    {
        var sb = new StringBuilder(); var q = p.Topics.SelectMany(t => t.Questions).ToList(); var rules = p.Topics.SelectMany(t => t.Rules).ToList();
        int Cov(CoverageStatus s) => p.Index.Count(e => e.Status == s);
        sb.AppendLine("# Content coverage report\n\nGenerated by `gmcontent build`. Do not edit by hand.\n");
        sb.AppendLine("## How coverage is measured\n\nSections 1 to 80 are the owner's master index (1,068 entries). Section 81, Business English, was added in version 1.1. Every entry is linked by hand to the lessons that treat it. The build then checks each link:\n\n- **Covered**: every distinctive word of the entry title is discussed in the linked lessons.\n- **Partial**: a lesson treats the area, but the entry is not discussed by name, so treatment may be brief or indirect.\n- **Pending**: no lesson treats the entry yet.\n\nThis is a text check. It shows that an entry is addressed, not that its treatment is exhaustive, and no independent linguist has reviewed the content.\n");
        sb.AppendLine($"## Totals\n\n| Item | Count |\n|---|---|\n| Master-index sections | {p.Domains.Count} |\n| Index entries | {p.Index.Count} |\n| Covered | {Cov(CoverageStatus.Covered)} ({100.0 * Cov(CoverageStatus.Covered) / p.Index.Count:F1}%) |\n| Partial | {Cov(CoverageStatus.Partial)} ({100.0 * Cov(CoverageStatus.Partial) / p.Index.Count:F1}%) |\n| Pending | {Cov(CoverageStatus.Pending)} ({100.0 * Cov(CoverageStatus.Pending) / p.Index.Count:F1}%) |\n| Lessons (topics) | {p.Topics.Count} |\n| Rules | {rules.Count} |\n| Examples | {rules.Sum(r => r.Examples.Count)} |\n| Mistake/correction pairs | {rules.Sum(r => r.Mistakes.Count)} |\n| Exceptions | {rules.Sum(r => r.Exceptions.Count)} |\n| Stored questions | {q.Count} |\n| Dictionary terms | {p.Terms.Count} |\n| Comparisons | {p.Comparisons.Count} |\n| Reading and text-completion passages | {p.Passages.Count} |\n| Passage questions | {p.Passages.Sum(x => x.Questions.Count)} |\n| Writing tasks | {p.WritingTasks.Count} |\n| Translated terms (not reviewed by fluent speakers) | {p.Translations.Count} |\n| Bangla explanations (not reviewed by a fluent speaker) | {p.Explanations.Count} |\n");
        sb.AppendLine("## By level\n\n| Level | Lessons | Rules | Questions |\n|---|---|---|---|"); foreach (var l in Cefr.All) { var ts = p.Topics.Where(t => t.Level == l).ToList(); sb.AppendLine($"| {Cefr.Label(l)} | {ts.Count} | {ts.Sum(t => t.Rules.Count)} | {ts.Sum(t => t.Questions.Count)} |"); }
        sb.AppendLine("\n## By rule status\n\n| Status | Rules |\n|---|---|"); foreach (var s in Enum.GetValues<RuleStatus>()) sb.AppendLine($"| {s} | {rules.Count(r => r.Status == s)} |");
        sb.AppendLine("\n## By question format\n\n| Format | Stored questions |\n|---|---|"); foreach (var f in Enum.GetValues<QuestionFormat>()) sb.AppendLine($"| {f} | {q.Count(x => x.Format == f)} |");
        sb.AppendLine("\nMatching, sentence-completion, and many more verb-form questions are generated by the template engine at run time.\n");
        sb.AppendLine("## By section\n\n| # | Section | Entries | Covered | Partial | Pending |\n|---|---|---|---|---|---|");
        foreach (var d in p.Domains) { var es = p.Index.Where(e => e.DomainId == d.Id).ToList(); sb.AppendLine($"| {d.Number} | {d.Title} | {es.Count} | {es.Count(e => e.Status == CoverageStatus.Covered)} | {es.Count(e => e.Status == CoverageStatus.Partial)} | {es.Count(e => e.Status == CoverageStatus.Pending)} |"); }
        foreach (var st in new[] { CoverageStatus.Pending, CoverageStatus.Partial }) { sb.AppendLine($"\n## {st} entries\n"); foreach (var g in p.Index.Where(e => e.Status == st).GroupBy(e => e.DomainId)) sb.AppendLine($"- **{p.Domains.First(d => d.Id == g.Key).Title}**: {string.Join(", ", g.Select(e => e.Title))}"); }
        return sb.ToString();
    }
}
