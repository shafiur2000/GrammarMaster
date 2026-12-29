using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using GrammarMaster.App.ViewModels;
using GrammarMaster.Core;
using GrammarMaster.Data;
namespace GrammarMaster.App.Services;

public interface IPrinter { /// <returns>False when the learner cancels.</returns>
    bool Print(FlowDocument doc, string title); }
public sealed class Printer : IPrinter
{
    public bool Print(FlowDocument doc, string title)
    {
        var d = new PrintDialog(); if (d.ShowDialog() != true) return false;
        Documents.Fit(doc, d.PrintableAreaWidth, d.PrintableAreaHeight); d.PrintDocument(((IDocumentPaginatorSource)doc).DocumentPaginator, "GrammarMaster - " + title); return true;
    }
}

/// <summary>Black-on-white documents for paper or PDF.</summary>
public static class Documents
{
    public static void Fit(FlowDocument d, double width, double height) { d.PageWidth = width; d.PageHeight = height; d.PagePadding = new Thickness(Math.Min(64, width / 10)); d.ColumnWidth = double.PositiveInfinity; }
    static FlowDocument New(string title, string under)
    {
        var d = new FlowDocument { FontFamily = new FontFamily("Segoe UI, Tahoma"), FontSize = 13.5, Foreground = Brushes.Black, Background = Brushes.White, TextAlignment = TextAlignment.Left, IsHyphenationEnabled = false }; Fit(d, 816, 1056);
        d.Blocks.Add(new Paragraph(new Run(title)) { FontSize = 24, FontWeight = FontWeights.SemiBold, Margin = new(0, 0, 0, 2) }); d.Blocks.Add(new Paragraph(new Run(under)) { Foreground = Brushes.DimGray, FontSize = 12, Margin = new(0, 0, 0, 14) }); return d;
    }
    static void H(FlowDocument d, string t, double size = 17) => d.Blocks.Add(new Paragraph(new Run(t)) { FontSize = size, FontWeight = FontWeights.SemiBold, Margin = new(0, 16, 0, 4), KeepWithNext = true });
    static Paragraph P(FlowDocument d, string t, double left = 0, double after = 6) { var p = new Paragraph(new Run(t)) { Margin = new(left, 0, 0, after), KeepTogether = true }; d.Blocks.Add(p); return p; }
    static void Bullets(FlowDocument d, IEnumerable<string> items) { foreach (var i in items) P(d, "•  " + i, 14, 3); }
    static string Foot(string what) => $"{what}  ·  GrammarMaster  ·  {DateTime.Now:MMMM d, yyyy}";

    /// <summary>A lesson, followed by its Bangla explanations when they are given.</summary>
    public static FlowDocument Lesson(Topic t, IEnumerable<ViewModels.BanglaItem>? bangla = null)
    {
        var d = New(t.Title, Foot(Cefr.Label(t.Level))); P(d, t.Introduction); H(d, "Objectives"); Bullets(d, t.Objectives);
        foreach (var r in t.Rules)
        {
            H(d, r.Title); P(d, r.Statement); if (r.Pattern is { } f) P(d, "Form: " + f).FontWeight = FontWeights.SemiBold; Bullets(d, r.SubRules.Select(x => x.Text));
            foreach (var e in r.Examples) P(d, e.Text + (e.Note is null ? "" : $"  ({e.Note})"), 14, 3).FontFamily = new("Constantia, Georgia, Times New Roman"); if (r.Exceptions.Count > 0) { H(d, "Exceptions", 14); Bullets(d, r.Exceptions.Select(x => x.Text)); }
            if (r.Mistakes.Count > 0) { H(d, "Common mistakes", 14); foreach (var m in r.Mistakes) { P(d, (m.Kind switch { MistakeKind.Style => "Often avoided: ", MistakeKind.Misconception => "Common belief: ", _ => "Incorrect: " }) + m.Wrong, 14, 0); P(d, (m.Kind switch { MistakeKind.Style => "Preferred: ", MistakeKind.Misconception => "In fact: ", _ => "Correct: " }) + m.Right.Replace(" / ", "  or  ") + "  –  " + m.Why, 14, 7); } }
            foreach (var x in new[] { r.Register, r.Variation }.OfType<string>()) P(d, x);
        }
        H(d, "Use it"); P(d, t.Application);
        if (bangla?.ToList() is { Count: > 0 } bn)
        {
            void B(Paragraph p) { p.FontFamily = new("Nirmala UI, Vrinda, Segoe UI"); p.KeepTogether = true; }
            H(d, "বাংলা ব্যাখ্যা (Bengali explanation)"); B((Paragraph)d.Blocks.LastBlock); foreach (var i in bn) { if (i.Heading != "") { H(d, i.Heading, 14); B((Paragraph)d.Blocks.LastBlock); } B(P(d, i.Text, i.Heading == "" ? 14 : 0)); }
            B(P(d, ViewModels.Page.BanglaNote));
        }
        return d;
    }

    /// <summary>An exercise sheet. Passages are printed once, before their first question.</summary>
    public static FlowDocument Worksheet(string title, IReadOnlyList<Question> qs, bool key, Func<Question, Passage?> passage)
    {
        var d = New(title, Foot($"{qs.Count} questions")); P(d, "Name: ______________________________      Date: ____________________", 0, 12); var shown = new HashSet<string>(); int n = 0;
        foreach (var q in qs)
        {
            if (passage(q) is { } x && shown.Add(x.Id)) { H(d, x.Title); foreach (var line in x.Text.Split('\n')) P(d, line); }
            var p = P(d, $"{++n}.  {q.Prompt}", 0, 3); p.KeepWithNext = true; p.Margin = new(0, 9, 0, 3);
            if (q.IsChoice) P(d, string.Join("\n", q.Options.Select((o, i) => $"{(char)('a' + i)})  {o}")), 22, 3);
            else if (q.Format == QuestionFormat.Matching) { var right = q.Answers.Order(StringComparer.Ordinal).ToList(); P(d, string.Join("\n", q.Options.Select((o, i) => $"____  {o}")), 22, 3); P(d, string.Join("\n", right.Select((o, i) => $"{(char)('a' + i)})  {o}")), 22, 3); }
            else { if (q.Format == QuestionFormat.Rearrangement) P(d, string.Join("   /   ", q.Options), 22, 3); P(d, "______________________________________________________________", 22, 3); }
        }
        if (!key) return d; d.Blocks.Add(new Paragraph(new Run("Answer key")) { FontSize = 20, FontWeight = FontWeights.SemiBold, BreakPageBefore = true, Margin = new(0, 0, 0, 8) }); n = 0;
        foreach (var q in qs) { string a = q.Format == QuestionFormat.Matching ? string.Join("; ", q.Options.Zip(q.Answers, (l, r) => $"{l} → {r}")) : q.IsChoice ? $"{(char)('a' + q.Options.IndexOf(q.Answers[0]))}) {q.Answers[0]}" : string.Join("  or  ", q.Answers); P(d, $"{++n}.  {a}   {q.Explanation}", 0, 4); }
        return d;
    }

    static void Grid(FlowDocument d, string[] head, IEnumerable<string[]> rows, params double[] widths)
    {
        var t = new Table { CellSpacing = 0, Margin = new(0, 4, 0, 8) }; foreach (var w in widths) t.Columns.Add(new() { Width = new(w, GridUnitType.Star) }); var g = new TableRowGroup(); t.RowGroups.Add(g);
        void Row(string[] r, bool bold) { var tr = new TableRow(); foreach (var c in r) tr.Cells.Add(new(new Paragraph(new Run(c)) { FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, FontSize = 12.5 }) { Padding = new(0, 4, 8, 4), BorderBrush = Brushes.LightGray, BorderThickness = new(0, 0, 0, 1) }); g.Rows.Add(tr); }
        Row(head, true); foreach (var r in rows) Row(r, false); d.Blocks.Add(t);
    }
    public static FlowDocument Progress(string learner, LearningStats s, IReadOnlyList<TopicSummary> topics, IReadOnlyDictionary<string, TopicProgress> p, IReadOnlyList<SessionSummary> tests)
    {
        var d = New("Progress report", Foot(learner)); P(d, $"{s.CompletedLessons} lesson{(s.CompletedLessons == 1 ? "" : "s")} completed. {s.StudySeconds / 60} minutes of study. {(s.Attempts == 0 ? "No questions answered yet." : $"{s.Correct} of {s.Attempts} answers correct ({(double)s.Correct / s.Attempts:P0}).")}");
        H(d, "By level"); Grid(d, ["Level", "Lessons completed", "Answers", "Correct"], Cefr.All.Select(l => { var t = topics.Where(x => x.Level == l).ToList(); var (n, c) = s.ByLevel.GetValueOrDefault(l); return new[] { Cefr.Label(l), $"{t.Count(x => p.GetValueOrDefault(x.Id)?.Completed ?? false)} of {t.Count}", n.ToString(), n == 0 ? "–" : $"{(double)c / n:P0}" }; }), 1, 1.3, 1, 1);
        var seen = topics.Where(t => p.ContainsKey(t.Id) && (p[t.Id].Completed || p[t.Id].Attempts > 0)).ToList();
        if (seen.Count > 0) { H(d, "By lesson"); Grid(d, ["Lesson", "Level", "Completed", "Mastery"], seen.Select(t => new[] { t.Title, Cefr.Label(t.Level), p[t.Id].Completed ? "Yes" : "", p[t.Id].Attempts == 0 ? "" : $"{p[t.Id].Mastery:P0}" }), 3.4, 1, 1, 1); }
        if (tests.Count > 0) { H(d, "Recent tests"); Grid(d, ["Test", "Date", "Score"], tests.Select(t => new[] { t.Title, $"{t.FinishedUtc.ToLocalTime():MMM d, yyyy}", $"{t.Percent:F0}%" }), 3.4, 1.4, 1); }
        return d;
    }
    public static FlowDocument Reviews(IReadOnlyList<TopicSummary> topics, IReadOnlyList<LessonReview> r)
    {
        var by = topics.ToDictionary(t => t.Id); var known = r.Where(x => by.ContainsKey(x.TopicId)).ToList(); var d = New("Teacher review of the lessons", Foot($"{known.Count} of {topics.Count} lessons reviewed"));
        foreach (var (s, h) in new[] { ("changes", "Needs changes"), ("checked", "Checked") }) { var l = known.Where(x => x.Status == s).OrderBy(x => by[x.TopicId].Title).ToList(); if (l.Count == 0) continue; H(d, $"{h} ({l.Count})"); Grid(d, ["Lesson", "Level", "Reviewer", "Comment"], l.Select(x => new[] { by[x.TopicId].Title, Cefr.Label(by[x.TopicId].Level), x.Reviewer, x.Comment }), 2.4, 0.7, 1.2, 3); }
        if (known.Count == 0) P(d, "No lesson has been reviewed yet."); return d;
    }
}
