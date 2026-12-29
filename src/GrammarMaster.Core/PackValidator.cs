using System.Text.RegularExpressions;
namespace GrammarMaster.Core;

public sealed record ValidationIssue(bool IsError, string Where, string Message)
{
    public override string ToString() => $"{(IsError ? "ERROR" : "warning")} [{Where}] {Message}";
}

/// <summary>Structural validation applied both when content is built and before any user-supplied JSON pack is accepted.</summary>
public static partial class PackValidator
{
    [GeneratedRegex("^[A-Za-z0-9][A-Za-z0-9-]{1,95}$")] private static partial Regex IdPattern();
    const int MaxText = 6000;

    /// <param name="known">IDs of topics that already exist in the database and may be referenced.</param>
    public static List<ValidationIssue> Validate(ContentPack p, IReadOnlySet<string>? knownTopics = null, IReadOnlySet<string>? knownDomains = null, IReadOnlySet<string>? knownSources = null)
    {
        var issues = new List<ValidationIssue>(); var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void Err(string w, string m) => issues.Add(new(true, w, m));
        void Warn(string w, string m) => issues.Add(new(false, w, m));
        void Id(string? id, string kind)
        {
            if (id is null || !IdPattern().IsMatch(id)) Err(id ?? "?", $"Invalid {kind} ID");
            else if (!ids.Add(kind == "source" ? "src:" + id : id)) Err(id, $"Duplicate ID ({kind})");
        }
        void Text(string? s, string w, string field, bool required = true)
        {
            if (string.IsNullOrWhiteSpace(s)) { if (required) Err(w, $"{field} is empty"); }
            else if (s.Length > MaxText) Err(w, $"{field} is longer than {MaxText} characters");
            else if (s.Any(c => char.IsControl(c) && c is not '\n' and not '\t')) Err(w, $"{field} contains control characters");
        }

        if (p.FormatVersion != ContentPack.CurrentFormat) Err("pack", $"Unsupported format version {p.FormatVersion}; expected {ContentPack.CurrentFormat}");
        Id(p.PackId, "pack"); Text(p.Title, "pack", "Title");
        if (!System.Version.TryParse(p.Version, out _)) Err("pack", "Version must look like 1.0.0");
        foreach (var s in p.Sources) { Id(s.Id, "source"); Text(s.Title, s.Id, "Title"); Text(s.License, s.Id, "License"); }
        foreach (var d in p.Domains) { Id(d.Id, "domain"); Text(d.Title, d.Id, "Title"); }
        var domains = p.Domains.Select(d => d.Id).Concat(knownDomains ?? new HashSet<string>()).ToHashSet();
        var sources = p.Sources.Select(d => d.Id).Concat(knownSources ?? new HashSet<string>()).ToHashSet();
        var topics = p.Topics.Select(t => t.Id).Concat(knownTopics ?? new HashSet<string>()).ToHashSet();

        foreach (var t in p.Topics)
        {
            Id(t.Id, "topic"); Text(t.Title, t.Id, "Title"); Text(t.Category, t.Id, "Category"); Text(t.Introduction, t.Id, "Introduction"); Text(t.Application, t.Id, "Application"); Text(t.Revision, t.Id, "Revision");
            if (!domains.Contains(t.DomainId)) Err(t.Id, $"Unknown domain '{t.DomainId}'");
            if (Cefr.Rank(t.Level) < 0) Err(t.Id, $"Unknown CEFR level '{t.Level}'");
            if (t.Difficulty is < 1 or > 5) Err(t.Id, "Difficulty must be 1 to 5");
            if (t.Objectives.Count == 0) Err(t.Id, "No learning objectives");
            if (t.Rules.Count == 0) Err(t.Id, "No rules");
            if (t.Sources.Count == 0) Warn(t.Id, "No source metadata");
            foreach (var s in t.Sources) if (!sources.Contains(s)) Err(t.Id, $"Unknown source '{s}'");
            foreach (var r in t.Prerequisites.Concat(t.Related)) if (!topics.Contains(r)) Err(t.Id, $"Unknown topic reference '{r}'");
            if (t.Prerequisites.Contains(t.Id)) Err(t.Id, "Topic is its own prerequisite");
            if (t.Rules.Sum(r => r.Examples.Count) < 5) Warn(t.Id, "Fewer than five examples");
            foreach (var r in t.Rules)
            {
                Id(r.Id, "rule"); Text(r.Title, r.Id, "Title"); Text(r.Statement, r.Id, "Statement");
                if (r.Examples.Count == 0) Err(r.Id, "Rule has no examples");
                foreach (var e in r.Examples) { Id(e.Id, "example"); Text(e.Text, e.Id, "Text"); }
                foreach (var e in r.SubRules) { Id(e.Id, "sub-rule"); Text(e.Text, e.Id, "Text"); }
                foreach (var e in r.Exceptions) { Id(e.Id, "exception"); Text(e.Text, e.Id, "Text"); }
                foreach (var m in r.Mistakes) { Id(m.Id, "mistake"); Text(m.Wrong, m.Id, "Wrong"); Text(m.Right, m.Id, "Right"); Text(m.Why, m.Id, "Why"); if (m.Wrong == m.Right) Err(m.Id, "Mistake and correction are identical"); }
            }
            var ruleIds = t.Rules.Select(r => r.Id).ToHashSet();
            if (t.Questions.Count == 0) Err(t.Id, "No questions");
            foreach (var q in t.Questions)
            {
                Id(q.Id, "question");
                if (q.TopicId != t.Id) Err(q.Id, "Question belongs to a different topic");
                if (q.RuleId is not null && !ruleIds.Contains(q.RuleId)) Err(q.Id, $"Unknown rule '{q.RuleId}'");
                issues.AddRange(ValidateQuestion(q));
            }
        }
        // Prerequisites must not be circular or sit at a higher level than the topic that needs them.
        var map = p.Topics.GroupBy(t => t.Id).ToDictionary(g => g.Key, g => g.First()); var state = new Dictionary<string, int>();
        bool Cycle(string id)
        {
            if (!map.TryGetValue(id, out var t) || state.GetValueOrDefault(id) == 2) return false;
            if (state.GetValueOrDefault(id) == 1) return true;
            state[id] = 1; bool c = t.Prerequisites.Any(Cycle); state[id] = 2; return c;
        }
        foreach (var t in p.Topics)
        {
            if (Cycle(t.Id)) Err(t.Id, "Circular prerequisites");
            foreach (var q in t.Prerequisites) if (map.TryGetValue(q, out var pt) && Cefr.Rank(pt.Level) > Cefr.Rank(t.Level)) Err(t.Id, $"Prerequisite {q} ({pt.Level}) is above this topic's level ({t.Level})");
        }
        foreach (var e in p.Index)
        {
            Id(e.Id, "index entry"); Text(e.Title, e.Id, "Title");
            if (!domains.Contains(e.DomainId)) Err(e.Id, $"Unknown section '{e.DomainId}'");
            foreach (var t in e.Topics) if (!topics.Contains(t)) Err(e.Id, $"Unknown topic '{t}'");
            if (e.Status != CoverageStatus.Pending && e.Topics.Count == 0) Err(e.Id, "Entry is marked as covered but links to no topic");
        }
        foreach (var t in p.Terms) { Id(t.Id, "term"); Text(t.Name, t.Id, "Name"); Text(t.Definition, t.Id, "Definition"); if (t.TopicId is not null && !topics.Contains(t.TopicId)) Err(t.Id, $"Unknown topic '{t.TopicId}'"); }
        foreach (var c in p.Comparisons)
        {
            Id(c.Id, "comparison"); Text(c.Title, c.Id, "Title"); Text(c.KeyDifference, c.Id, "Key difference");
            if (c.Sides.Count < 2) Err(c.Id, "A comparison needs at least two sides");
            foreach (var s in c.Sides) if (s.Examples.Count == 0) Err(c.Id, $"'{s.Name}' has no examples");
            foreach (var t in c.Topics) if (!topics.Contains(t)) Err(c.Id, $"Unknown topic '{t}'");
        }
        foreach (var x in p.Passages)
        {
            Id(x.Id, "passage"); Text(x.Title, x.Id, "Title"); Text(x.Text, x.Id, "Text");
            if (x.Kind is not ("reading" or "cloze")) Err(x.Id, $"Unknown passage kind '{x.Kind}'");
            if (Cefr.Rank(x.Level) < 0) Err(x.Id, $"Unknown CEFR level '{x.Level}'");
            if (x.Questions.Count == 0) Err(x.Id, "No questions");
            foreach (var q in x.Questions) { Id(q.Id, "question"); if (!topics.Contains(q.TopicId)) Err(q.Id, $"Unknown topic '{q.TopicId}'"); issues.AddRange(ValidateQuestion(q)); }
            if (x.Kind == "cloze") for (int i = 1; i <= x.Questions.Count; i++) if (!x.Text.Contains($"({i}) ____")) Err(x.Id, $"The text has no gap ({i})");
        }
        foreach (var w in p.WritingTasks)
        {
            Id(w.Id, "writing task"); Text(w.Title, w.Id, "Title"); Text(w.Prompt, w.Id, "Prompt"); Text(w.Model, w.Id, "Model");
            if (Cefr.Rank(w.Level) < 0) Err(w.Id, $"Unknown CEFR level '{w.Level}'");
            if (w.MinWords < 1 || w.MaxWords < w.MinWords) Err(w.Id, "Word limits are not valid");
            if (w.Checklist.Count == 0) Err(w.Id, "No checklist");
            foreach (var t in w.Topics) if (!topics.Contains(t)) Err(w.Id, $"Unknown topic '{t}'");
        }
        var terms = p.Terms.Select(t => t.Id).ToHashSet();
        foreach (var t in p.Translations) { string w = $"{t.TermId}/{t.Language}"; Text(t.Name, w, "Name"); Text(t.Note, w, "Note"); if (!terms.Contains(t.TermId)) Err(w, "Unknown term"); }
        if (p.Translations.DistinctBy(t => (t.TermId, t.Language)).Count() != p.Translations.Count) Err("translations", "A term is translated twice into one language");
        var keys = p.Explanations.Count == 0 ? [] : ExplanationKeys.All(p).ToHashSet();
        foreach (var x in p.Explanations) { string w = $"{x.ItemId}/{x.Language}"; Text(x.Text, w, "Explanation"); Text(x.Language, w, "Language"); if (!keys.Contains(x.ItemId) && !x.ItemId.StartsWith("page:") && !x.ItemId.StartsWith("issue:")) Err(w, "Explains an unknown item"); }
        if (p.Explanations.DistinctBy(x => (x.ItemId, x.Language)).Count() != p.Explanations.Count) Err("explanations", "An item is explained twice in one language");
        return issues;
    }

    public static IEnumerable<ValidationIssue> ValidateQuestion(Question q)
    {
        ValidationIssue E(string m) => new(true, q.Id, m);
        if (string.IsNullOrWhiteSpace(q.Prompt)) yield return E("Empty prompt");
        if (string.IsNullOrWhiteSpace(q.Explanation)) yield return E("No answer explanation");
        if (Cefr.Rank(q.Level) < 0) yield return E("Unknown CEFR level");
        if (q.Points < 1) yield return E("Points must be positive");
        if (q.Difficulty is < 1 or > 5) yield return E("Difficulty must be 1 to 5");
        if (q.Answers.Count == 0 || q.Answers.Any(string.IsNullOrWhiteSpace)) yield return E("Missing answer");
        if (q.Options.Count != q.Options.Distinct(StringComparer.Ordinal).Count()) yield return E("Duplicate options");
        if (q.Format == QuestionFormat.Matching)
        {
            if (q.Options.Count != q.Answers.Count || q.Options.Count < 2) yield return E("Matching items and answers do not line up");
            if (q.Answers.Distinct().Count() != q.Answers.Count) yield return E("Matching answers are ambiguous");
        }
        else if (q.IsChoice)
        {
            if (q.Options.Count < 2) yield return E("Needs at least two options");
            if (q.Answers.Count != 1 || !q.Options.Contains(q.Answers[0])) yield return E("The correct answer must be exactly one of the options");
        }
        else if (q.Format is QuestionFormat.FillBlank or QuestionFormat.VerbForm && !q.Prompt.Contains("___")) yield return E("Prompt has no blank");
        if (q.Format is QuestionFormat.MultipleChoice or QuestionFormat.TrueFalse && q.Options.Count == 0) yield return E("Choice question has no options");
    }
}
