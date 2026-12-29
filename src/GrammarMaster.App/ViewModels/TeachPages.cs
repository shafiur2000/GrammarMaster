using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GrammarMaster.App.Services;
using GrammarMaster.Core;
using GrammarMaster.Data;
namespace GrammarMaster.App.ViewModels;

public sealed partial class WorksheetPage : TestSetupPage
{
    public WorksheetPage(AppContextServices app) : base(app) { }
    public override string Title => "Worksheets"; [ObservableProperty] private bool _withKey = true; public List<Choice> Contents { get; } = [new("questions", "Grammar questions"), new("reading", "A reading text with questions"), new("cloze", "A text with gaps")]; public ObservableCollection<Choice> Passages { get; } = []; [ObservableProperty] private Choice? _passage;
    List<Passage> _all = [];
    protected override async Task OnLoad() { _all = await Bg(() => Content.Passages()); await base.OnLoad(); Kind ??= Contents[0]; }
    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsQuestions))] private Choice? _kind; public bool IsQuestions => Kind?.Value == "questions";
    partial void OnKindChanged(Choice? value) { Fill(Passages, _all.Where(p => p.Kind == value?.Value).Select(p => new Choice(p.Id, $"{p.Title} ({p.Level})"))); Passage = Passages.FirstOrDefault(); }
    [RelayCommand] async Task PrintSheet()
    {
        Message = null; List<Question> q; string title;
        if (IsQuestions) { var f = Filter(); q = await Bg(() => App.Tests.Build(f, Count, IncludeGenerated)); title = Describe(); } else { var p = _all.First(p => p.Id == Passage!.Value); q = p.Questions; title = p.Title; }
        if (q.Count == 0) { Message = "No questions match this choice. Try a different level or topic."; return; } Print(() => Documents.Worksheet(title, q, WithKey, x => _all.FirstOrDefault(p => x.Id.StartsWith(p.Id + "-Q"))), title);
    }
}

public sealed partial class OwnLessonsPage(AppContextServices app) : Page(app)
{
    public override string Title => "Lesson editor"; List<Topic> _lessons = []; string _id = ""; bool _filling, _dirty; Topic? _saved;
    [ObservableProperty] private IReadOnlyList<Topic> _items = []; [ObservableProperty, NotifyPropertyChangedFor(nameof(CanOpen))] private Topic? _selected; public bool CanOpen => Selected is not null; public List<Choice> Levels { get; } = Choices.Levels(false); [ObservableProperty] private IReadOnlyList<Choice> _areas = [];
    [ObservableProperty] private string _lessonTitle = ""; [ObservableProperty] private Choice? _level; [ObservableProperty] private Choice? _area; [ObservableProperty] private string _introduction = ""; [ObservableProperty] private string _rule = ""; [ObservableProperty] private string _examples = ""; [ObservableProperty] private string _mistakes = ""; [ObservableProperty] private string _questions = ""; public ObservableCollection<string> Problems { get; } = [];
    static readonly HashSet<string> Fields = [nameof(LessonTitle), nameof(Level), nameof(Area), nameof(Introduction), nameof(Rule), nameof(Examples), nameof(Mistakes), nameof(Questions)];
    protected override void OnPropertyChanged(System.ComponentModel.PropertyChangedEventArgs e) { base.OnPropertyChanged(e); if (!_filling && Fields.Contains(e.PropertyName ?? "")) _dirty = true; }
    protected override async Task OnLoad()
    {
        if (Areas.Count == 0) { _filling = true; Areas = [.. (await Bg(() => Content.Domains)).Select(d => new Choice(d.Id, $"{d.Number}. {d.Title}"))]; _filling = false; }
        _lessons = await Bg(App.Home.OwnLessons); Items = _lessons; if (_dirty) return; if (_lessons.FirstOrDefault(l => l.Id == _id) is { } same) Selected = same; else if (_lessons.Count > 0) Selected = _lessons[0]; else Show(null);
    }
    void Show(Topic? t)
    {
        _filling = true; _saved = t; var d = t is null ? new LessonDraft("", "", App.Prefs.Level, Areas[0].Value, "", "", "", "", "") : Core.OwnLessons.Edit(t); _id = d.Id; LessonTitle = d.Title; Level = Levels.First(l => l.Value == d.Level); Area = Areas.FirstOrDefault(a => a.Value == d.DomainId) ?? Areas[0]; Introduction = d.Introduction; Rule = d.Rule; Examples = d.Examples; Mistakes = d.Mistakes; Questions = d.Questions; Problems.Clear(); _filling = false; _dirty = false;
    }
    async partial void OnSelectedChanged(Topic? value) { if (value is null || value == _saved) return; if (_dirty && value.Id != _id && !await Discard()) { Selected = _lessons.FirstOrDefault(l => l.Id == _id); return; } Show(value); }
    Task<bool> Discard() => App.Dialogs.Confirm("This lesson has changes that are not saved. Discard them?", "Discard changes");
    [RelayCommand] async Task New() { if (_dirty && !await Discard()) return; _dirty = false; Selected = null; Show(null); Message = "New lesson. Fill in the boxes, and then choose Save lesson."; }
    [RelayCommand] async Task Save()
    {
        Message = null; Problems.Clear(); var (t, bad) = Core.OwnLessons.Build(new(_id, LessonTitle, Level!.Value, Area!.Value, Introduction.Replace("\r", ""), Rule.Replace("\r", ""), Examples.Replace("\r", ""), Mistakes.Replace("\r", ""), Questions.Replace("\r", ""))); if (t is null) { Fill(Problems, bad); return; }
        try { var next = _lessons.Where(l => l.Id != t.Id).Append(t).ToList(); var r = await Bg(() => App.Home.SaveOwnLessons(next)); if (!r.Accepted) { Fill(Problems, r.Issues.Where(i => i.IsError).Select(i => i.Message).Distinct()); return; } _id = t.Id; _dirty = false; await LoadAsync(); Message = "Saved. The lesson is now in the grammar library, in search, and in the exercise center."; } catch (Exception e) { Fail(e); }
    }
    [RelayCommand] async Task Delete()
    {
        if (_id == "") { Show(null); return; } if (!await App.Dialogs.Confirm($"Delete the lesson “{LessonTitle}”? This cannot be undone.", "Delete lesson")) return;
        try { var next = _lessons.Where(l => l.Id != _id).ToList(); await Bg(() => App.Home.SaveOwnLessons(next)); _id = ""; _dirty = false; Selected = null; await LoadAsync(); Message = "Deleted."; } catch (Exception e) { Fail(e); }
    }
    [RelayCommand] Task Open() => Selected is null || _dirty ? Say() : OpenLesson(Selected.Id); Task Say() { Message = "Save the lesson first."; return Task.CompletedTask; }
    /// <summary>Writes a pack with its own ID, so that it can sit beside the lessons that the other person wrote.</summary>
    [RelayCommand] async Task Share()
    {
        if (_lessons.Count == 0) { Message = "Save a lesson first."; return; } var f = await App.Dialogs.Save("Share my lessons", "GrammarMaster content pack (*.json)|*.json", "my-lessons.json"); if (f is null) return;
        try { string tag = _lessons.Select(l => l.Id).Min(StringComparer.Ordinal)!; string P(string s) => s.Replace("\"my-", "\"shared-my-"); System.IO.File.WriteAllText(f, P(System.Text.Json.JsonSerializer.Serialize(Core.OwnLessons.Pack(_lessons, "shared-pack-" + tag, "Shared lessons"), PackJson.Options))); Message = $"Saved to {f}. Another person can add the lessons in Settings, Import a content pack."; } catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException) { Fail(e); }
    }
    public override async Task<bool> CanLeave() => !_dirty || await Discard();
}

public sealed record ReviewRow(TopicSummary Topic, string State) { public string Title => Topic.Title; public string Detail => $"{Cefr.Label(Topic.Level)}{(State == "" ? "" : "  ·  " + State)}"; public string AccessibleName => $"{Title}, {Detail}"; }
public sealed partial class ReviewPage(AppContextServices app) : Page(app)
{
    public override string Title => "Teacher review"; Dictionary<string, LessonReview> _done = []; public string? StartTopic { get; set; } bool _filling;
    public List<Choice> Filters { get; } = [new("", "All lessons"), new("open", "Not reviewed"), new("changes", "Needs changes"), new("checked", "Checked")]; [ObservableProperty] private Choice? _show; public List<Choice> Levels { get; } = Choices.Levels(); [ObservableProperty] private Choice? _level; [ObservableProperty] private string _summary = "";
    [ObservableProperty] private IReadOnlyList<ReviewRow> _rows = []; [ObservableProperty] private ReviewRow? _selected; public List<Choice> Verdicts { get; } = [new("", "Not reviewed"), new("checked", "Checked: the lesson is correct"), new("changes", "Needs changes")]; [ObservableProperty] private Choice? _verdict; [ObservableProperty] private string _comment = ""; [ObservableProperty] private string _reviewer = "";
    protected override async Task OnLoad() { _done = await Bg(() => User.LessonReviews().ToDictionary(r => r.TopicId)); _filling = true; Show ??= Filters[0]; Level ??= Levels[0]; Reviewer = Reviewer == "" ? App.Prefs.Reviewer : Reviewer; _filling = false; Apply(StartTopic ?? Selected?.Topic.Id); StartTopic = null; }
    partial void OnShowChanged(Choice? value) { if (!_filling) Apply(Selected?.Topic.Id); } partial void OnLevelChanged(Choice? value) { if (!_filling) Apply(Selected?.Topic.Id); }
    static string Word(string s) => s switch { "checked" => "Checked", "changes" => "Needs changes", _ => "" };
    void Apply(string? keep)
    {
        Rows = [.. Content.Topics.Where(t => Level!.Value == "" || t.Level == Level.Value).Select(t => (t, s: _done.GetValueOrDefault(t.Id)?.Status ?? "")).Where(x => Show!.Value switch { "" => true, "open" => x.s == "", var v => x.s == v } || x.t.Id == keep).Select(x => new ReviewRow(x.t, Word(x.s)))];
        int c = _done.Values.Count(r => r.Status == "checked"), n = _done.Values.Count(r => r.Status == "changes"); Summary = $"{c} checked, {n} need{(n == 1 ? "s" : "")} changes, {Math.Max(0, Content.Topics.Count - c - n)} not reviewed."; Selected = Rows.FirstOrDefault(r => r.Topic.Id == keep) ?? Rows.FirstOrDefault();
    }
    partial void OnSelectedChanged(ReviewRow? value) { var r = value is null ? null : _done.GetValueOrDefault(value.Topic.Id); Verdict = Verdicts.First(v => v.Value == (r?.Status ?? "")); Comment = r?.Comment ?? ""; if (r is not null && r.Reviewer != "") Reviewer = r.Reviewer; }
    [RelayCommand] void Save()
    {
        if (Selected is null || Verdict is null) return; Message = null; if (Verdict.Value == "changes" && Comment.Trim() == "") { Message = "Write what needs to change, so that it can be corrected."; return; }
        App.Prefs.Reviewer = Reviewer.Trim(); string id = Selected.Topic.Id; User.SetReview(id, Verdict.Value, Comment.Trim(), Reviewer.Trim()); _done = User.LessonReviews().ToDictionary(r => r.TopicId); Apply(id); Message = $"Saved the review of “{Selected?.Title}.”";
    }
    [RelayCommand] Task Open() => Selected is null ? Task.CompletedTask : OpenLesson(Selected.Topic.Id);
    [RelayCommand] void PrintReport() => Print(() => Documents.Reviews(Content.Topics, [.. _done.Values]), "Teacher review");
    [RelayCommand] async Task Export()
    {
        var f = await App.Dialogs.Save("Save the review", "Spreadsheet (*.csv)|*.csv", "lesson-review.csv"); if (f is null) return; var by = Content.Topics.ToDictionary(t => t.Id);
        // A leading =, +, -, or @ would run as a formula in a spreadsheet.
        static string Q(string s) => "\"" + (s.Length > 0 && s[0] is '=' or '+' or '-' or '@' ? "'" + s : s).Replace("\"", "\"\"") + "\"";
        try { System.IO.File.WriteAllLines(f, _done.Values.Where(r => by.ContainsKey(r.TopicId)).OrderBy(r => by[r.TopicId].Title).Select(r => string.Join(',', new[] { r.TopicId, by[r.TopicId].Title, by[r.TopicId].Level, Word(r.Status), r.Reviewer, r.Comment, r.UpdatedUtc.ToString("yyyy-MM-dd") }.Select(Q))).Prepend("Lesson ID,Title,Level,Status,Reviewer,Comment,Date"), new System.Text.UTF8Encoding(true)); Message = $"Saved to {f}."; } catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException) { Fail(e); }
    }
}
