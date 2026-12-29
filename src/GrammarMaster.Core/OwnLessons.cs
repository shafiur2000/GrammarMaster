using System.Text.RegularExpressions;
namespace GrammarMaster.Core;

/// <summary>What the lesson editor shows: plain text boxes. Lists have one item per line.</summary>
public sealed record LessonDraft(string Id, string Title, string Level, string DomainId, string Introduction, string Rule, string Examples, string Mistakes, string Questions);

/// <summary>Turns the editor's text into a lesson and back.</summary>
public static partial class OwnLessons
{
    public const string PackId = "my-lessons", Verification = "own-lesson";
    public static string NewId() => "my-" + Guid.NewGuid().ToString("N")[..10];
    [GeneratedRegex(@"\s+(?://)\s*(?=\S[^/]*$)")] private static partial Regex Note();
    static List<string> Lines(string s) => [.. s.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0)];
    static List<string> Cells(string s) => [.. s.Split('|').Select(x => x.Trim()).Where(x => x.Length > 0)];

    /// <summary>Returns the lesson, or the problems in words that a teacher can act on.</summary>
    public static (Topic? Lesson, List<string> Problems) Build(LessonDraft d)
    {
        var bad = new List<string>(); string id = d.Id == "" ? NewId() : d.Id;
        if (string.IsNullOrWhiteSpace(d.Title)) bad.Add("Give the lesson a title."); if (string.IsNullOrWhiteSpace(d.Introduction)) bad.Add("Write a short introduction."); if (string.IsNullOrWhiteSpace(d.Rule)) bad.Add("Explain the rule.");
        var ex = Lines(d.Examples); if (ex.Count == 0) bad.Add("Add at least one example sentence.");
        var mistakes = new List<Mistake>(); int n = 0;
        foreach (var l in Lines(d.Mistakes))
        {
            n++; var (body, why) = Split(l); var p = body.Split("=>"); if (p.Length != 2 || p[0].Trim() == "" || p[1].Trim() == "") { bad.Add($"Mistake {n}: write the wrong sentence, then =>, then the correct one."); continue; }
            if (p[0].Trim() == p[1].Trim()) { bad.Add($"Mistake {n}: both sentences are the same."); continue; }
            mistakes.Add(new($"{id}-m{n}", p[0].Trim(), p[1].Trim(), why ?? "See the rule above.", MistakeKind.Error));
        }
        var questions = new List<Question>(); n = 0;
        foreach (var l in Lines(d.Questions))
        {
            n++; var (body, why) = Split(l); var c = Cells(body); if (c.Count < 2) { bad.Add($"Question {n}: write the question, then |, then the answer or the choices."); continue; }
            var q = new Question { Id = $"{id}-q{n}", TopicId = id, Level = d.Level, Difficulty = 3, Prompt = c[0], Answers = [], Explanation = "" };
            if (c.Count == 2)
            {
                if (c[1].StartsWith('*')) { bad.Add($"Question {n}: add at least one wrong choice, or remove the * for a typed answer."); continue; }
                var a = c[1].Split(" / ").Select(x => x.Trim()).Where(x => x.Length > 0).ToList(); questions.Add(q with { Format = c[0].Contains("___") ? QuestionFormat.FillBlank : QuestionFormat.Transformation, Answers = a, Explanation = why ?? $"The answer is “{a[0]}.”" }); continue;
            }
            var right = c.Skip(1).Where(x => x.StartsWith('*')).ToList(); if (right.Count != 1) { bad.Add($"Question {n}: put * in front of exactly one choice, the correct one."); continue; }
            var options = c.Skip(1).Select(x => x.TrimStart('*').Trim()).ToList(); if (options.Any(o => o == "") || options.Distinct(StringComparer.OrdinalIgnoreCase).Count() < options.Count) { bad.Add($"Question {n}: every choice must be different."); continue; }
            string answer = right[0].TrimStart('*').Trim(); questions.Add(q with { Format = QuestionFormat.MultipleChoice, Options = options, Answers = [answer], Explanation = why ?? $"The answer is “{answer}.”" });
        }
        if (Lines(d.Questions).Count == 0) bad.Add("Add at least one question.");
        if (bad.Count > 0) return (null, bad);
        return (new Topic
        {
            Id = id, DomainId = d.DomainId, Category = "My lessons", Title = d.Title.Trim(), Level = d.Level, Difficulty = 3, Order = 9000, Introduction = d.Introduction.Trim(), Objectives = [$"Understand and use: {d.Title.Trim()}"], Application = "Write two sentences of your own with this rule.", Revision = "Come back to this lesson tomorrow, and take the quiz again.", Verification = Verification,
            Rules = [new Rule { Id = $"{id}-r1", Title = d.Title.Trim(), Status = RuleStatus.Convention, Statement = d.Rule.Trim(), Examples = [.. ex.Select((e, i) => new Example($"{id}-e{i + 1}", ExampleKind.Positive, e, null))], Mistakes = mistakes }], Questions = questions
        }, bad);
    }
    static (string, string?) Split(string l) { var m = Note().Match(l); return m.Success ? (l[..m.Index], l[(m.Index + m.Length)..].Trim()) : (l, null); }

    public static LessonDraft Edit(Topic t)
    {
        var r = t.Rules[0]; string Why(string w, string auto) => w == auto ? "" : $" // {w}";
        return new(t.Id, t.Title, t.Level, t.DomainId, t.Introduction, r.Statement, string.Join('\n', r.Examples.Select(e => e.Text)), string.Join('\n', r.Mistakes.Select(m => $"{m.Wrong} => {m.Right}{Why(m.Why, "See the rule above.")}")),
            string.Join('\n', t.Questions.Select(q => q.Prompt + " | " + (q.IsChoice ? string.Join(" | ", q.Options.Select(o => o == q.Answers[0] ? "*" + o : o)) : string.Join(" / ", q.Answers)) + Why(q.Explanation, $"The answer is “{q.Answers[0]}.”"))));
    }
    public static ContentPack Pack(IEnumerable<Topic> lessons, string id = PackId, string title = "My lessons") => new() { PackId = id, Version = "1.0.0", Title = title, Topics = [.. lessons] };
}
