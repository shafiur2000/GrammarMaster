using System.Collections.ObjectModel;
using GrammarMaster.App.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GrammarMaster.Core;
using GrammarMaster.Data;
using GrammarMaster.Engine;
namespace GrammarMaster.App.ViewModels;

public sealed partial class FormatOption(QuestionFormat f) : ObservableObject { public QuestionFormat Format => f; public string Label => Choices.Format(f); [ObservableProperty] private bool _isChecked = true; }
public abstract partial class TestSetupPage(AppContextServices app) : Page(app)
{
    public List<Choice> Levels { get; } = Choices.Levels(); [ObservableProperty] private Choice? _level; [ObservableProperty] private IReadOnlyList<Choice> _areas = []; [ObservableProperty] private Choice? _area; public int[] Counts { get; } = [5, 10, 15, 20, 30, 40, 50]; [ObservableProperty] private int _count = 10;
    public List<Choice> Difficulties { get; } = [new("1-5", "Any difficulty"), new("1-2", "Easier (1–2)"), new("3-3", "Medium (3)"), new("4-5", "Harder (4–5)")]; [ObservableProperty] private Choice? _difficulty; [ObservableProperty] private bool _includeGenerated = true; [ObservableProperty] private string _available = "";
    protected override async Task OnLoad() { if (Areas.Count == 0) { Areas = [new("", "All topics"), .. (await Bg(() => Content.Domains)).Select(d => new Choice(d.Id, $"{d.Number}. {d.Title}"))]; Area = Areas[0]; Difficulty = Difficulties[0]; Level = Levels.First(l => l.Value == App.Prefs.Level); } await Recount(); }
    partial void OnLevelChanged(Choice? value) => _ = Recount(); partial void OnAreaChanged(Choice? value) => _ = Recount(); partial void OnDifficultyChanged(Choice? value) => _ = Recount();
    protected virtual IReadOnlyCollection<QuestionFormat>? Formats => null;
    protected QuestionFilter Filter() { var d = Difficulty!.Value.Split('-'); return new() { Levels = Level!.Value == "" ? null : [Level.Value], Topics = Area!.Value == "" ? null : [.. Content.TopicsInSection(Area.Value).Select(t => t.Id)], Formats = Formats, MinDifficulty = int.Parse(d[0]), MaxDifficulty = int.Parse(d[1]) }; }
    protected async Task Recount() { if (Level is null || Area is null || Difficulty is null) return; try { var f = Filter(); int n = await Bg(() => App.Tests.Available(f)); Available = n == 1 ? "1 stored question matches." : $"{n} stored questions match."; } catch (Exception e) { Fail(e); } }
    protected string Describe() => (Area!.Value == "" ? "Mixed grammar" : Area.Label[(Area.Label.IndexOf(' ') + 1)..]) + (Level!.Value == "" ? "" : $", {Cefr.Label(Level.Value)}");
}

public sealed partial class ExercisePage : TestSetupPage
{
    public override string Title => "Exercise center"; public List<FormatOption> FormatOptions { get; } = [.. Enum.GetValues<QuestionFormat>().Select(f => new FormatOption(f))]; [ObservableProperty, NotifyPropertyChangedFor(nameof(MistakeText))] private int _mistakeCount; public string MistakeText => MistakeCount switch { 0 => "No questions are waiting.", 1 => "1 question is waiting. It leaves this list when you answer it correctly.", _ => $"{MistakeCount} questions are waiting. A question leaves this list when you answer it correctly." };
    public ExercisePage(AppContextServices app) : base(app) { foreach (var f in FormatOptions) f.PropertyChanged += (_, _) => _ = Recount(); }
    protected override IReadOnlyCollection<QuestionFormat>? Formats => FormatOptions.All(f => f.IsChecked) ? null : [.. FormatOptions.Where(f => f.IsChecked).Select(f => f.Format)];
    protected override async Task OnLoad() { await base.OnLoad(); MistakeCount = await Bg(() => User.Mistakes().Count); }
    [RelayCommand] async Task Start() { Message = null; var f = Filter(); await StartTest(Describe(), await Bg(() => App.Tests.Build(f, Count, IncludeGenerated)), "Practice"); }
    [RelayCommand] async Task PracticeMistakes() { Message = null; if (MistakeCount == 0) { Message = "You have no open mistakes. Questions that you answer incorrectly will appear here."; return; } await StartTest("My mistakes", await Bg(() => User.Mistakes(20).Select(m => m.Question).ToList()), "Mistakes"); }
    [RelayCommand] void AllFormats() => SetAll(true); [RelayCommand] void NoFormats() => SetAll(false); void SetAll(bool v) { foreach (var f in FormatOptions) f.IsChecked = v; }
}

public sealed partial class ExamPage : TestSetupPage
{
    public ExamPage(AppContextServices app) : base(app) => Count = 20;
    public override string Title => "Exam center"; [ObservableProperty] private bool _isTimed = true; public int[] MinuteChoices { get; } = [5, 10, 15, 20, 30, 45, 60]; [ObservableProperty] private int _minutes = 20; public ObservableCollection<Row> History { get; } = []; [ObservableProperty] private bool _hasMoreHistory;
    protected override async Task OnLoad() { await base.OnLoad(); History.Clear(); await MoreHistory(); }
    [RelayCommand] async Task MoreHistory() { int off = History.Count; var s = await Bg(() => User.Sessions(21, off)); foreach (var x in s.Take(20)) History.Add(SessionRow(x)); HasMoreHistory = s.Count > 20; }
    Row SessionRow(SessionSummary s) => new(s.Title, $"{s.Kind}  ·  {s.FinishedUtc.ToLocalTime():MMM d, yyyy h:mm tt}  ·  {s.QuestionCount} question{(s.QuestionCount == 1 ? "" : "s")}", $"{s.Percent:F0}%", "", new AsyncRelayCommand(() => Nav.Go<ResultsPage>(p => p.SessionId = s.Id)));
    [RelayCommand] async Task Start() { Message = null; var f = Filter(); await StartTest("Exam: " + Describe(), await Bg(() => App.Tests.Build(f, Count, IncludeGenerated)), "Exam", IsTimed ? TimeSpan.FromMinutes(Minutes) : null); }
    /// <summary>Question types that are common in published English exams. The questions are GrammarMaster's own.</summary>
    [RelayCommand]
    async Task Paper(string kind)
    {
        Message = null; string? lv = Level!.Value == "" ? null : Level.Value; List<Question> Q(int n, params QuestionFormat[] f) => App.Tests.Build(new QuestionFilter { Levels = lv is null ? null : [lv], Topics = Filter().Topics, Formats = f }, n);
        var (title, minutes, make) = kind switch
        {
            "complete" => ("Sentence completion", 15, (Func<List<Question>>)(() => Q(20, QuestionFormat.MultipleChoice))),
            "error" => ("Error recognition", 15, () => Q(20, QuestionFormat.ErrorIdentification)),
            "rewrite" => ("Rewriting", 20, () => Q(15, QuestionFormat.Transformation, QuestionFormat.SentenceCorrection, QuestionFormat.Rearrangement)),
            "cloze" => ("Text completion", 10, () => Near(Content.Passages("cloze"), lv)),
            _ => ("Full practice paper", 45, () => [.. Q(15, QuestionFormat.MultipleChoice), .. Q(10, QuestionFormat.ErrorIdentification), .. Near(Content.Passages("cloze"), lv), .. Near(Content.Passages("reading"), lv), .. Q(5, QuestionFormat.Transformation, QuestionFormat.SentenceCorrection)])
        };
        await StartTest(title + (lv is null ? "" : $", {Cefr.Label(lv)}"), await Bg(make), "Exam", IsTimed ? TimeSpan.FromMinutes(minutes) : null);
    }
    /// <summary>A random text at the chosen level, or at the closest level that has one.</summary>
    static List<Question> Near(List<Passage> p, string? level) { if (p.Count == 0) return []; int want = level is null ? -1 : Math.Min(Cefr.Rank(level), 5); int best = p.Min(x => want < 0 ? 0 : Math.Abs(Cefr.Rank(x.Level) - want)); var fit = p.Where(x => want < 0 || Math.Abs(Cefr.Rank(x.Level) - want) == best).ToList(); return fit[Random.Shared.Next(fit.Count)].Questions; }
    [RelayCommand] async Task Placement() => await StartTest("Placement test", await Bg(() => App.Tests.Placement()), "Placement");
}

public sealed partial class OptionItem(string text) : ObservableObject { public string Text => text; [ObservableProperty] private bool _isSelected; [ObservableProperty] private string _mark = ""; }
public sealed partial class MatchItem(string left, IReadOnlyList<string> choices) : ObservableObject { public string Left => left; public IReadOnlyList<string> Options => choices; [ObservableProperty] private string? _selected; }
public sealed class WordTile(string text, int index) { public string Text => text; public int Index => index; }

public sealed partial class QuestionItem : ObservableObject
{
    public Question Question { get; } public int Number { get; } public string Format => Choices.Format(Question.Format); public bool IsChoice => Question.IsChoice; public bool IsMatching => Question.Format == QuestionFormat.Matching; public bool IsOrdering => Question.Format == QuestionFormat.Rearrangement; public bool IsText => !IsChoice && !IsMatching && !IsOrdering;
    public List<OptionItem> Options { get; } = []; public List<MatchItem> Pairs { get; } = []; public ObservableCollection<WordTile> Bank { get; } = []; public ObservableCollection<WordTile> Built { get; } = [];
    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsAnswered))] private string _text = ""; [ObservableProperty] private bool _isCurrent; [ObservableProperty] private bool _isLocked;
    public string AccessibleName => $"Question {Number}{(IsAnswered ? ", answered" : ", not answered")}";
    public QuestionItem(Question q, int number)
    {
        Question = q; Number = number; void Changed() { OnPropertyChanged(nameof(IsAnswered)); OnPropertyChanged(nameof(AccessibleName)); }
        if (IsChoice) foreach (var o in q.Options) { var i = new OptionItem(o); i.PropertyChanged += (_, _) => Changed(); Options.Add(i); }
        else if (IsMatching) { var right = q.Answers.OrderBy(a => a, StringComparer.Ordinal).ToList(); foreach (var o in q.Options) { var m = new MatchItem(o, right); m.PropertyChanged += (_, _) => Changed(); Pairs.Add(m); } }
        else if (IsOrdering) { int n = 0; foreach (var o in q.Options) Bank.Add(new(o, n++)); Built.CollectionChanged += (_, _) => Changed(); }
        PropertyChanged += (_, e) => { if (e.PropertyName == nameof(Text)) OnPropertyChanged(nameof(AccessibleName)); };
    }
    public string? Response => IsChoice ? Options.FirstOrDefault(o => o.IsSelected)?.Text : IsMatching ? Pairs.All(p => p.Selected is null) ? null : string.Join(Grader.MatchSeparator, Pairs.Select(p => p.Selected ?? "")) : IsOrdering ? Built.Count == 0 ? null : string.Join(' ', Built.Select(b => b.Text)) : string.IsNullOrWhiteSpace(Text) ? null : Text;
    public bool IsAnswered => IsMatching ? Pairs.All(p => p.Selected is not null) : IsOrdering ? Bank.Count == 0 : Response is not null;
    // A second quick tap finds the word already moved. Adding it twice would break the list on the phone.
    [RelayCommand] void Place(WordTile w) { if (!IsLocked && Bank.Remove(w)) Built.Add(w); }
    [RelayCommand] void Unplace(WordTile w) { if (!IsLocked && Built.Remove(w)) Bank.Add(w); }
    /// <summary>The tiles of a word-order question in the order in which they were chosen.</summary>
    public List<int>? Order => IsOrdering && Built.Count > 0 ? [.. Built.Select(b => b.Index)] : null;
    /// <summary>Puts a stored answer back.</summary>
    public void Restore(SavedAnswer a)
    {
        if (IsOrdering) { foreach (int i in a.Order ?? []) if (Bank.FirstOrDefault(b => b.Index == i) is { } w) Place(w); return; }
        if (a.Response is not { } r) return;
        if (IsChoice) foreach (var o in Options) o.IsSelected = o.Text == r;
        else if (IsMatching) foreach (var (p, x) in Pairs.Zip(r.Split(Grader.MatchSeparator))) p.Selected = p.Options.Contains(x) ? x : null;
        else Text = r;
    }
    public void Reveal() { IsLocked = true; foreach (var o in Options) o.Mark = o.Text == Question.Answers[0] ? "correct" : o.IsSelected ? "wrong" : ""; }
}

/// <summary>Runs a practice set (feedback after every answer) or an exam (feedback at the end).</summary>
public sealed partial class TestPage(AppContextServices app) : Page(app)
{
    TestSession _test = null!; DateTime _started; TimeSpan _before; IDisposable? _timer, _open; bool _finished; long _saved; SavedTest? _resume; TimeSpan Used => _before + (_started == default ? TimeSpan.Zero : DateTime.UtcNow - _started); public string Kind { get; private set; } = "Practice";
    public override string Title => _test.Title; public override string Section => _test.IsExam ? "Exam" : Kind == "Reading" ? "Reading" : "Exercise"; public override bool KeepInHistory => false;
    public List<QuestionItem> Items { get; private set; } = []; [ObservableProperty] private QuestionItem? _current; [ObservableProperty] private string _position = ""; [ObservableProperty] private double _progress; [ObservableProperty] private string? _timeLeft; [ObservableProperty] private bool _hasFeedback; [ObservableProperty] private bool _wasCorrect; [ObservableProperty] private string _feedbackTitle = ""; [ObservableProperty] private string _expected = ""; [ObservableProperty] private bool _canOverride; [ObservableProperty] private string _primaryText = "";
    public bool IsExam => _test.IsExam; [ObservableProperty] private Passage? _passage; [ObservableProperty] private bool _hideText; [RelayCommand] void ReadAloud() { if (Passage is { } p) Say(PassageSpeech(p)); } [RelayCommand] void StopReading() => App.Speech.Stop();
    static string PassageSpeech(Passage p) => System.Text.RegularExpressions.Regex.Replace(p.Text, @"\(\d+\) ____", "blank"); IReadOnlyList<Passage> _passages = []; int Index => Current is null ? 0 : Current.Number - 1; public TestSession Session => _test;
    public void Start(TestSession t, string kind) { _test = t; Kind = kind; Items = [.. t.Questions.Select((q, i) => new QuestionItem(q, i + 1))]; }
    /// <summary>Continues a test that was left. The clock goes on from where it stopped.</summary>
    public void Resume(long id, SavedTest t) { _saved = id; _resume = t; _before = TimeSpan.FromSeconds(Math.Max(0, t.ElapsedSeconds)); Start(new TestSession(t.Title, t.Questions, t.LimitSeconds is { } l ? TimeSpan.FromSeconds(l) : null, t.Exam), t.Kind); }
    protected override Task OnLoad()
    {
        if (_started != default) return Task.CompletedTask; _open = User.KeepOpen(); _started = DateTime.UtcNow; if (_test.Questions.Any(q => Content.Summary(q.TopicId) is null || q.Id.StartsWith("read-") || q.Id.StartsWith("cloze-"))) _passages = Content.Passages(); Show(PutBack());
        if (_test.Limit is not null) { _timer = Platform.Every(TimeSpan.FromMilliseconds(500), Tick); Tick(); }
        return Task.CompletedTask;
    }
    int PutBack()
    {
        if (_resume is not { } r) return 0; _resume = null;
        for (int i = 0; i < Items.Count; i++)
        {
            var a = r.Answers[i]; Items[i].Restore(a); if (!a.Checked) continue; _test.Submit(i, Items[i].Response); Items[i].Reveal();
            if (a.Overridden) { _test.Overridden[i] = true; _test.Grades[i] = _test.Grades[i]! with { Correct = true, Credit = 1 }; }
        }
        return Math.Clamp(r.Index, 0, Items.Count - 1);
    }
    /// <summary>Keeps the answers so far, so that leaving the test or closing the app loses nothing.</summary>
    void Save()
    {
        if (_finished || _started == default || !Items.Where((q, i) => q.Response is not null || _test.Grades[i] is not null).Any()) return;
        _saved = User.SaveUnfinished(_saved, new(_test.Title, Kind, IsExam, _test.Limit?.TotalSeconds, Used.TotalSeconds, Index, [.. _test.Questions], [.. Items.Select((q, i) => new SavedAnswer(q.Response, _test.Grades[i] is not null, _test.Overridden[i], q.Order))]));
    }
    bool TrySave() { try { Save(); return true; } catch (Exception e) { Fail(e); return false; } }
    public override void Pausing() => TrySave();
    void Tick() { var left = _test.Limit!.Value - Used; if (left <= TimeSpan.Zero) { _ = Finish(); return; } TimeLeft = left.TotalHours >= 1 ? $"{(int)left.TotalHours}:{left:mm\\:ss}" : $"{left:m\\:ss}"; }
    void Show(int i)
    {
        if (Current is not null) Current.IsCurrent = false; Current = Items[i]; Current.IsCurrent = true; var ps = _passages.FirstOrDefault(p => Current.Question.Id.StartsWith(p.Id + "-Q")); if (ps?.Id != Passage?.Id) Passage = ps; Position = $"Question {i + 1} of {Items.Count}"; Progress = 100.0 * i / Items.Count; HasFeedback = false; CanOverride = false;
        PrimaryText = IsExam ? i == Items.Count - 1 ? "Finish" : "Next" : "Check answer"; if (!IsExam && _test.Grades[i] is { } g) Feedback(i, g); PreviousCommand.NotifyCanExecuteChanged();
    }
    bool CanPrevious() => IsExam && Index > 0; [RelayCommand(CanExecute = nameof(CanPrevious))] void Previous() { Show(Index - 1); TrySave(); }
    [RelayCommand] void Jump(QuestionItem q) { if (IsExam) { Show(q.Number - 1); TrySave(); } }
    [RelayCommand]
    async Task Primary()
    {
        Message = null; if (IsExam) { if (Index < Items.Count - 1) { Show(Index + 1); TrySave(); } else await AskFinish(); return; }
        if (HasFeedback) { if (Index < Items.Count - 1) { Show(Index + 1); TrySave(); } else await Finish(); return; }
        if (Current!.Response is null) { Message = "Answer the question first, or choose Skip."; return; } Check();
    }
    [RelayCommand] void Skip() { if (!IsExam && !HasFeedback) { Message = null; Check(); } }
    void Check() { int i = Index; var g = _test.Submit(i, Current!.Response); Current.Reveal(); Feedback(i, g); TrySave(); }
    void Feedback(int i, GradeResult g)
    {
        WasCorrect = g.Correct; FeedbackTitle = _test.Overridden[i] ? "Counted as correct" : g.Correct ? "Correct" : Current!.Response is null ? "Skipped" : g.Credit > 0 ? "Partly correct" : "Not quite"; Expected = g.Correct || Current!.IsChoice ? "" : "Correct answer: " + g.ExpectedAnswer; CanOverride = !g.Correct && Current!.IsText && Current.Response is not null; HasFeedback = true; PrimaryText = i == Items.Count - 1 ? "See results" : "Continue";
    }
    /// <summary>Free-text keys cannot list every valid wording, so the learner may overrule the check. Results show that this was done.</summary>
    [RelayCommand] void Override() { int i = Index; _test.Overridden[i] = true; _test.Grades[i] = _test.Grades[i]! with { Correct = true, Credit = 1 }; WasCorrect = true; FeedbackTitle = "Counted as correct"; CanOverride = false; TrySave(); }
    [RelayCommand] async Task AskFinish() { int open = Items.Count(q => !q.IsAnswered); if (open > 0 && !await App.Dialogs.Confirm($"{open} question{(open == 1 ? " is" : "s are")} not answered. Finish the exam anyway?", "Finish exam")) return; await Finish(); }
    async Task Finish()
    {
        if (_finished) return; _finished = true; _timer?.Dispose();
        try
        {
            for (int i = 0; i < Items.Count; i++) if (_test.Grades[i] is null) _test.Submit(i, Items[i].Response);
            var time = Used; if (_test.Limit is { } l && time > l) time = l; long id = await Bg(() => User.SaveSession(_test, Kind, time, _saved)); PlacementResult? pl = null;
            if (Kind == "Placement") { pl = Placement.Evaluate(_test.Questions.Select((q, i) => (q, _test.Grades[i]!.Correct))); App.Prefs.Level = pl.Level; App.Prefs.Onboarded = true; }
            await Nav.Go<ResultsPage>(p => { p.SessionId = id; p.Placement = pl; }, replace: true);
        }
        catch (Exception e) { _finished = false; Fail(e); }
    }
    public override async Task<bool> CanLeave() => _finished || Items.Where((q, i) => q.Response is not null || _test.Grades[i] is not null).Count() == 0 || await App.Dialogs.Confirm(TrySave() ? "Leave this test? Your answers are saved. You can continue on the Home page." : "Leave this test? Your answers could not be saved.", "Leave test"); public override void Leaving() { _timer?.Dispose(); _open?.Dispose(); if (Passage is not null) App.Speech.Stop(); }
}

public sealed partial class ResultItem(AttemptRecord a, int number, Row? lesson) : ObservableObject
{
    public AttemptRecord Attempt => a; public int Number => number; public Row? Lesson => lesson; [ObservableProperty, NotifyPropertyChangedFor(nameof(Verdict))] private bool _correct = a.Correct; public string Verdict => Correct ? "Correct" : "Incorrect"; public string Prompt => a.Question.Prompt; public string Explanation => a.Question.Explanation;
    public string Yours => a.Response is null ? "No answer" : a.Question.Format == QuestionFormat.Matching ? string.Join("; ", a.Question.Options.Zip(a.Response.Split(Grader.MatchSeparator), (x, y) => $"{x} → {(y == "" ? "?" : y)}")) : a.Response;
    public string Answer => a.Question.Format == QuestionFormat.Matching ? string.Join("; ", a.Question.Options.Zip(a.Question.Answers, (x, y) => $"{x} → {y}")) : string.Join("  or  ", a.Question.Answers); public string Words => a.Question.IsChoice || a.Question.Format == QuestionFormat.Rearrangement ? string.Join("  /  ", a.Question.Options) : "";
    public bool CanAccept => !Correct && a.Response is not null && !a.Question.IsChoice && a.Question.Format is not (QuestionFormat.Matching or QuestionFormat.Rearrangement);
}
public sealed partial class ResultsPage(AppContextServices app) : Page(app)
{
    public long SessionId { get; set; } public PlacementResult? Placement { get; set; } public override string Title => "Results"; public override string Section => "Exam"; [ObservableProperty] private string _heading = ""; [ObservableProperty] private string _score = ""; [ObservableProperty] private string _facts = ""; [ObservableProperty] private string? _placementText; [ObservableProperty] private bool _onlyWrong; [ObservableProperty] private IReadOnlyList<ResultItem> _items = []; List<ResultItem> _all = []; public ObservableCollection<Meter> LevelMeters { get; } = []; public ObservableCollection<Row> Weak { get; } = []; [ObservableProperty] private bool _hasWrong;
    protected override async Task OnLoad()
    {
        var (s, at) = await Bg(() => (User.Session(SessionId), User.Attempts(SessionId))); if (s is null) { Message = "This result is no longer available."; return; }
        Heading = s.Title; Score = $"{s.Percent:F0}%"; var d = TimeSpan.FromSeconds(s.DurationSeconds); Facts = $"{at.Count(a => a.Correct)} of {at.Count} correct  ·  {s.Score:0.#} of {s.MaxScore:0} points  ·  {(d.TotalMinutes >= 1 ? $"{(int)d.TotalMinutes} min {d.Seconds} s" : $"{d.Seconds} s")}  ·  {s.FinishedUtc.ToLocalTime():MMMM d, yyyy}";
        _all = [.. at.Select((a, i) => new ResultItem(a, i + 1, Content.Summary(a.TopicId) is { } t ? TopicRow(t) : null))]; HasWrong = at.Any(a => !a.Correct); Apply();
        Fill(Weak, at.Where(a => !a.Correct).Select(a => a.TopicId).Distinct().Select(Content.Summary).OfType<TopicSummary>().Take(6).Select(t => TopicRow(t)));
        if (Placement is { } p) { PlacementText = $"Suggested starting level: {p.Level}. {Cefr.Describe(p.Level)}. This is a short check with four questions per level, not an official CEFR certificate. You can change your level in Settings."; Fill(LevelMeters, p.AccuracyByLevel.Select(k => new Meter(k.Key, 100 * k.Value, $"{k.Value:P0}"))); }
    }
    partial void OnOnlyWrongChanged(bool value) => Apply(); void Apply() => Items = OnlyWrong ? [.. _all.Where(i => !i.Correct)] : _all;
    [RelayCommand] async Task Accept(ResultItem r) { User.OverrideAnswer(SessionId, r.Attempt.QuestionId, r.Attempt.Question.Points); await LoadAsync(); }
    [RelayCommand] async Task Retry() => await StartTest("Retry: " + Heading, [.. _all.Where(i => !i.Correct).Select(i => i.Attempt.Question)], "Mistakes");
    [RelayCommand] Task Done() => Nav.Go<HomePage>();
}

public sealed partial class RevisionPage(AppContextServices app) : Page(app)
{
    public override string Title => "Revision center"; [ObservableProperty] private string _dueText = ""; [ObservableProperty] private bool _hasDue; public ObservableCollection<Row> Due { get; } = []; public ObservableCollection<Row> Coming { get; } = []; public ObservableCollection<Row> Weak { get; } = []; public ObservableCollection<Row> Mistakes { get; } = []; public ObservableCollection<Note> ReviewNotes { get; } = []; List<string> _due = [];
    protected override async Task OnLoad()
    {
        var (all, pr, mis, notes) = await Bg(() => (User.Reviews(false), User.Progress(), User.Mistakes(10), User.Notes().Where(n => n.InRevisionList).ToList())); var now = DateTime.UtcNow; var due = all.Where(r => r.DueUtc <= now && Content.Summary(r.TopicId) is not null).ToList(); _due = [.. due.Select(d => d.TopicId)]; HasDue = due.Count > 0;
        DueText = due.Count switch { 0 => "Nothing is due now. Finish a lesson or a quiz, and its next review will appear here.", 1 => "1 topic is ready for review.", _ => $"{due.Count} topics are ready for review." };
        Row R(ReviewState r) => TopicRow(Content.Summary(r.TopicId)!, pr.GetValueOrDefault(r.TopicId), r.DueUtc <= now ? $"Due {Day(r.DueUtc)}" : $"Next review {Day(r.DueUtc)}");
        Fill(Due, due.Take(30).Select(R)); Fill(Coming, all.Where(r => r.DueUtc > now && Content.Summary(r.TopicId) is not null).Take(10).Select(R));
        Fill(Weak, pr.Values.Where(p => p.Attempts >= PracticePlan.WeakAttempts && p.Mastery < PracticePlan.WeakBelow && Content.Summary(p.TopicId) is not null).OrderBy(p => p.Mastery).Take(8).Select(p => TopicRow(Content.Summary(p.TopicId)!, p))); Fill(ReviewNotes, notes);
        Fill(Mistakes, mis.Select(m => new Row(m.Question.Prompt.Replace('\n', ' '), $"Answer: {m.Question.Answers[0]}", Cefr.Label(m.Level), "", new AsyncRelayCommand(() => OpenLesson(m.TopicId)))));
    }
    static string Day(DateTime utc) { int d = DateOnly.FromDateTime(utc.ToLocalTime()).DayNumber - DateOnly.FromDateTime(DateTime.Now).DayNumber; return d switch { 0 => "today", 1 => "tomorrow", -1 => "yesterday", < 0 => $"{-d} days ago", _ => $"in {d} days" }; }
    [RelayCommand] async Task Review() { if (_due.Count == 0) { Message = "Nothing is due now."; return; } var pick = _due.Take(5).ToList(); await StartTest("Scheduled review", await Bg(() => pick.SelectMany(t => App.Tests.Topic(t, 4)).ToList()), "Review"); }
    [RelayCommand] async Task PracticeMistakes() => await StartTest("My mistakes", await Bg(() => User.Mistakes(20).Select(m => m.Question).ToList()), "Mistakes");
    [RelayCommand] async Task PracticeWeak() { var ids = (await Bg(User.Progress)).Values.Where(p => p.Attempts >= PracticePlan.WeakAttempts && p.Mastery < PracticePlan.WeakBelow).OrderBy(p => p.Mastery).Take(5).Select(p => p.TopicId).ToList(); await StartTest("Weak topics", ids.Count == 0 ? [] : await Bg(() => App.Tests.Build(new QuestionFilter { Topics = ids }, 15)), "Review"); }
}
