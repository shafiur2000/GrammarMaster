using System.Text.RegularExpressions;
using GrammarMaster.Core;
using GrammarMaster.Data;
using GrammarMaster.Engine;
namespace GrammarMaster.App.ViewModels;

/// <summary>One entry of the Bangla panel. The heading names the English item that the text explains.</summary>
public sealed record BanglaItem(string Heading, string Text);

// What each page shows in the Bangla panel. The shell asks again whenever a property of the page changes, so these members only read the page's state.
public abstract partial class Page
{
    public const string BanglaNote = "এই বাংলা ব্যাখ্যা GrammarMaster-এর জন্য লেখা। কোনো ভাষা-শিক্ষক এখনো যাচাই করেননি। ইংরেজির সঙ্গে না মিললে ইংরেজি ব্যাখ্যাটি মানুন।";
    protected string? Bn(string key) => Content.Explanations("bn").GetValueOrDefault(key);
    protected virtual string BanglaPageKey => GetType().Name.Replace("Page", "");
    protected virtual IEnumerable<BanglaItem> BanglaContent() => [];
    /// <summary>Help for the page itself, then the explanation of what is open on it.</summary>
    public IReadOnlyList<BanglaItem> BanglaHelp() => [.. new[] { new BanglaItem("এই পাতা", Bn("page:" + BanglaPageKey) ?? "") }.Concat(BanglaContent()).Where(i => i.Text.Length > 0)];

    /// <summary>Bangla names for lessons that are listed on the page by their English titles.</summary>
    protected IEnumerable<BanglaItem> BanglaTitles(IEnumerable<string> english, string heading = "পাঠের নাম বাংলায়")
    {
        var by = Content.Topics.DistinctBy(t => t.Title).ToDictionary(t => t.Title, t => t.Id); var lines = english.Distinct().Where(by.ContainsKey).Select(t => (t, n: Bn(by[t]))).Where(x => x.n is not null).Take(60).Select(x => $"{x.t}: {x.n}").ToList();
        return lines.Count == 0 ? [] : [new(heading, string.Join("\n", lines))];
    }
    /// <summary>A question's own explanation; or, for a question made from a rule, that rule and the reason for the mistake; or, for a generated question, what its lesson is about.</summary>
    protected string BanglaRule(Question q)
    {
        if (Bn(q.Id) is { } own) return own; if (!ExplanationKeys.IsFromRule(q)) return Bn(ExplanationKeys.Introduction(q.TopicId)) is { } about ? "এই প্রশ্নের পাঠ: " + about : "এই প্রশ্নের বাংলা ব্যাখ্যা নেই, কারণ পাঠটি মূল কোর্সের অংশ নয়।";
        var why = Regex.Match(q.Id[q.RuleId!.Length..], @"^-M\d+") is { Success: true } m ? Bn(q.RuleId + m.Value) : null; return string.Join("\n", new[] { why is null ? null : "কারণ: " + why, Bn(q.RuleId!) is { } rule ? "নিয়ম: " + rule : null }.OfType<string>().DefaultIfEmpty("এই প্রশ্নের বাংলা ব্যাখ্যা নেই, কারণ পাঠটি মূল কোর্সের অংশ নয়।"));
    }
    protected IEnumerable<BanglaItem> BanglaIssues(IEnumerable<IssueView> issues) => issues.Select(i => new BanglaItem(i.Suggestion == "" ? i.Original : $"{i.Original} → {i.Suggestion}", (i.Kind switch { "Error" => "ভুল: ", "Style" => "রীতির পরামর্শ: ", _ => "সম্ভবত ভুল: " }) + (Bn("issue:" + i.Code) ?? "এই বার্তার বাংলা ব্যাখ্যা নেই।")));
    protected static string BanglaStatus(string text) => "নিয়মের ধরন: " + text;
}

public sealed partial class HomePage { protected override IEnumerable<BanglaItem> BanglaContent() => BanglaTitles([.. Continue is null ? [] : new[] { Continue.Title }, .. Next.Select(r => r.Title)]); }
public sealed partial class LibraryPage { protected override IEnumerable<BanglaItem> BanglaContent() => BanglaTitles(Rows.Select(r => r.Title)); }
public sealed partial class ExplorerPage
{
    protected override IEnumerable<BanglaItem> BanglaContent() => Selected is not { } s ? [] : [new(s.Label, Bn("section:" + s.Domain.Id) ?? ""), .. BanglaTitles(Content.TopicsInSection(s.Domain.Id).Select(t => t.Title))];
}
public sealed partial class LessonPage
{
    protected override IEnumerable<BanglaItem> BanglaContent()
    {
        if (Topic is not { } t) yield break;
        if (Bn(t.Id) is not { } title) { yield return new(t.Title, "এই পাঠের বাংলা ব্যাখ্যা নেই, কারণ এটি মূল কোর্সের অংশ নয়।"); yield break; }
        yield return new(t.Title, title + "\n" + Bn(ExplanationKeys.Introduction(t.Id))); int n = 0;
        foreach (var r in t.Rules)
        {
            yield return new($"{++n}. {r.Title}", string.Join("\n", new[] { Bn(r.Id) }.Concat(r.SubRules.Select(x => Bn(x.Id) is { } b ? "• " + b : null)).Concat(r.Exceptions.Select(x => Bn(x.Id) is { } b ? "ব্যতিক্রম: " + b : null)).Append(Bn("status:" + r.Status) is { } st ? BanglaStatus(st) : null).OfType<string>()));
            foreach (var m in r.Mistakes) if (Bn(m.Id) is { } why) { var (bad, good) = m.Kind switch { MistakeKind.Style => ("অনেকে এড়ান", "ভালো"), MistakeKind.Misconception => ("প্রচলিত ধারণা", "আসলে"), _ => ("ভুল", "ঠিক") }; yield return new("", $"{bad}: {m.Wrong}\n{good}: {m.Right.Replace(" / ", "  বা  ")}\nকারণ: {why}"); }
        }
    }
}
public sealed partial class DictionaryPage
{
    Dictionary<string, TermTranslation>? _bangla;
    protected override IEnumerable<BanglaItem> BanglaContent() { if (Selected is not { } t) return []; _bangla ??= Content.Translations("bn").ToDictionary(x => x.TermId); return _bangla.TryGetValue(t.Id, out var b) ? [new(t.Name, b.Name + "\n" + b.Note)] : []; }
}
public sealed partial class ComparePage
{
    protected override IEnumerable<BanglaItem> BanglaContent() => Selected is not { } c ? [] : [new(c.Title, Bn("compare:" + c.Id) ?? ""), .. c.Sides.Select((s, i) => new BanglaItem(s.Name, Bn($"compare:{c.Id}/{i + 1}") ?? ""))];
}
public sealed partial class SearchPage
{
    IReadOnlyList<SearchHit> _hits = []; Dictionary<string, TermTranslation>? _bangla;
    protected override IEnumerable<BanglaItem> BanglaContent()
    {
        _bangla ??= Content.Translations("bn").ToDictionary(x => x.TermId);
        return _hits.Where(h => h.Kind != "example").DistinctBy(h => h.RefId).Take(12).Select(h => new BanglaItem(h.Title, h.Kind == "term" ? _bangla.TryGetValue(h.RefId, out var t) ? t.Name + "\n" + t.Note : "" : Bn(h.RefId) ?? ""));
    }
}
public sealed partial class TestPage
{
    /// <summary>In an exam nothing is explained before the end. In practice the rule appears after the answer has been checked.</summary>
    protected override string BanglaPageKey => IsExam ? "TestExam" : "Test";
    protected override IEnumerable<BanglaItem> BanglaContent()
    {
        if (IsExam) yield break; if (Passage is { } p && Bn("passage:" + p.Id) is { } gist) yield return new(p.Title, gist);
        if (HasFeedback && Current?.Question is { } q) yield return new((Bn(q.TopicId) ?? "নিয়ম") + $"  ·  {Current.Number}", (q.Format == QuestionFormat.Matching ? "" : $"সঠিক উত্তর: {string.Join("  বা  ", q.Answers)}\n") + BanglaRule(q));
    }
}
public sealed partial class ResultsPage
{
    protected override IEnumerable<BanglaItem> BanglaContent() => _all.Where(i => !i.Correct).Select(i => new BanglaItem($"{i.Number}. {i.Prompt.Replace('\n', ' ')}", $"সঠিক উত্তর: {i.Answer}\n{BanglaRule(i.Attempt.Question)}"));
}
public sealed partial class RevisionPage { protected override IEnumerable<BanglaItem> BanglaContent() => BanglaTitles([.. Due.Select(r => r.Title), .. Weak.Select(r => r.Title), .. Coming.Select(r => r.Title)]); }
public sealed partial class ReadingPage
{
    protected override IEnumerable<BanglaItem> BanglaContent() { var by = Texts.Concat(Gaps).Select(r => r.Title).ToHashSet(); return by.Count == 0 ? [] : Content.Passages().Where(p => by.Contains(p.Title)).Select(p => new BanglaItem(p.Title, Bn("passage:" + p.Id) ?? "")); }
}
public sealed partial class WritingPage
{
    protected override IEnumerable<BanglaItem> BanglaContent()
    {
        if (Task is { } t) return [new(t.Title, Bn("writing:" + t.Id) ?? ""), new("Checklist", string.Join("\n", t.Checklist.Select((_, i) => Bn($"writing:{t.Id}/{i + 1}")).OfType<string>().Select(x => "• " + x))), .. BanglaIssues(Issues)];
        return Tasks.Count == 0 ? [] : Content.WritingTasks().Select(w => new BanglaItem(w.Title, Bn("writing:" + w.Id) ?? ""));
    }
}
public sealed partial class CorrectionPage { protected override IEnumerable<BanglaItem> BanglaContent() => HasResult ? BanglaIssues(Issues) : []; }
public sealed partial class AnalyzerPage
{
    Dictionary<string, TermTranslation>? _bangla;
    /// <summary>Explains the grammar words that the analysis uses.</summary>
    protected override IEnumerable<BanglaItem> BanglaContent()
    {
        if (Results.Count == 0) return []; _bangla ??= Content.Translations("bn").ToDictionary(x => x.TermId);
        var text = string.Join(" | ", Results.SelectMany(r => (IEnumerable<string?>)[r.Purpose, r.Structure, .. r.Clauses.SelectMany(c => new[] { c.Kind, c.Tense, c.Voice }), .. r.Phrases.Select(p => p.Kind), .. r.Words.SelectMany(w => new[] { w.PartOfSpeech, w.Role })]).OfType<string>().Distinct());
        return Content.Terms().Where(t => _bangla.ContainsKey(t.Id) && Regex.IsMatch(text, $@"\b{Regex.Escape(t.Name)}s?\b", RegexOptions.IgnoreCase)).Select(t => new BanglaItem(t.Name, _bangla[t.Id].Name + "\n" + _bangla[t.Id].Note));
    }
}
public sealed partial class BookmarksPage { protected override IEnumerable<BanglaItem> BanglaContent() => BanglaTitles(Items.Select(r => r.Title)); }
public sealed partial class VerbFormsPage { protected override IEnumerable<BanglaItem> BanglaContent() => !HasResult ? [] : Conjugator.Tenses.DistinctBy(t => t.TopicId).Select(t => new BanglaItem(t.TopicId == "future-continuous-perfect" ? "Future continuous, future perfect" : t.Name, $"{Bn(t.TopicId)}\n{Bn(ExplanationKeys.Introduction(t.TopicId))}")); }
public sealed partial class FlashcardsPage
{
    /// <summary>The Bangla meaning would give the answer away, so it appears when the card has been turned over.</summary>
    protected override IEnumerable<BanglaItem> BanglaContent() => !IsShown || Current is not { } c ? [] : _bangla.TryGetValue(c.Id, out var b) ? [new(c.Front, b.Name + "\n" + b.Note)] : c.TopicId is { } t ? [new(Bn(t) ?? "", Bn(ExplanationKeys.Introduction(t)) ?? "")] : [];
}
