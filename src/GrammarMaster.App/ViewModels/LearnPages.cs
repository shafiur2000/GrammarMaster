using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GrammarMaster.Core;
using GrammarMaster.Data;
namespace GrammarMaster.App.ViewModels;

public sealed partial class WelcomePage(AppContextServices app) : Page(app)
{
    public override string Title => "Welcome to GrammarMaster"; public override bool KeepInHistory => false;
    public List<Choice> Levels { get; } = Choices.Levels(false, false); [ObservableProperty] private Choice? _level; public int[] Goals { get; } = [5, 10, 15, 20, 30, 45, 60]; [ObservableProperty] private int _goal = 15;
    protected override Task OnLoad() { Level = Levels.First(l => l.Value == App.Prefs.Level); Goal = App.Prefs.DailyGoal; return Task.CompletedTask; }
    void Save() { App.Prefs.DailyGoal = Goal; App.Prefs.Level = Level!.Value; }
    [RelayCommand] async Task Begin() { Save(); App.Prefs.Onboarded = true; await Nav.Go<HomePage>(replace: true); }
    [RelayCommand] async Task Placement() { Save(); await StartTest("Placement test", await Bg(() => App.Tests.Placement()), "Placement"); }
}

/// <summary>A test that was left, with the commands to continue and to remove it.</summary>
public sealed record UnfinishedRow(Row Row, IAsyncRelayCommand Remove) { public string RemoveName => "Remove " + Row.Title; }
public sealed partial class HomePage(AppContextServices app) : Page(app)
{
    public override string Title => "Home";
    [ObservableProperty] private string _level = ""; [ObservableProperty] private string _goalText = ""; [ObservableProperty] private double _goalValue; [ObservableProperty] private Row? _continue; [ObservableProperty] private string _dueText = ""; [ObservableProperty] private bool _hasDue; [ObservableProperty] private string _planText = ""; List<PracticePart> _plan = [];
    public ObservableCollection<UnfinishedRow> Unfinished { get; } = []; public ObservableCollection<Stat> Stats { get; } = []; public ObservableCollection<Row> Next { get; } = []; public ObservableCollection<Row> Paths { get; } = [];
    protected override async Task OnLoad()
    {
        var (st, pr, due, last, topics, open, plan) = await Bg(() => (User.Stats(), User.Progress(), User.Reviews(true).Count, User.LastLesson(), Content.Topics, User.Unfinished(), App.Tests.Plan(App.Prefs.Level)));
        _plan = plan; PlanText = PracticePlan.Describe(plan);
        Fill(Unfinished, open.Select(u => new UnfinishedRow(new(u.Title, $"{u.Answered} of {u.QuestionCount} answered{(u.SecondsLeft is { } s ? $"  ·  {s / 60}:{s % 60:00} left" : "")}  ·  {u.SavedUtc.ToLocalTime():MMM d, h:mm tt}", "", "", new AsyncRelayCommand(() => Resume(u.Id))), new AsyncRelayCommand(() => Remove(u)))));
        string lv = App.Prefs.Level; Level = $"{lv}: {Cefr.Describe(lv)}"; int today = st.SecondsByDay.GetValueOrDefault(DateOnly.FromDateTime(DateTime.Now)) / 60, goal = App.Prefs.DailyGoal; GoalValue = Math.Min(100, 100.0 * today / goal); GoalText = $"{today} of {goal} minutes studied today";
        HasDue = due > 0; DueText = due == 0 ? "Nothing is due for review today." : due == 1 ? "1 topic is due for review." : $"{due} topics are due for review.";
        Fill(Stats, [new(st.CompletedLessons.ToString(), "Lessons completed"), new(st.Streak.ToString(), "Day streak"), new(st.Attempts == 0 ? "–" : $"{(double)st.Correct / st.Attempts:P0}", "Answers correct"), new(st.Attempts.ToString(), "Questions answered")]);
        Continue = last is not null && topics.FirstOrDefault(t => t.Id == last) is { } l ? TopicRow(l, pr.GetValueOrDefault(l.Id)) : null;
        // Recommend unfinished lessons at the learner's level, then the levels above it.
        Fill(Next, topics.Where(t => t.Level != Cefr.Specialized && Cefr.Rank(t.Level) >= Cefr.Rank(lv) && t.Id != last && !(pr.GetValueOrDefault(t.Id)?.Completed ?? false)).Take(5).Select(t => TopicRow(t, pr.GetValueOrDefault(t.Id))));
        Fill(Paths, [new("Grammar learning", "A1 to C2 lessons, exercises, and exams", "", "", new AsyncRelayCommand(() => Nav.Go<LevelsPage>())), new("Grammar encyclopedia", "All 81 sections of the master index", "", "", new AsyncRelayCommand(() => Nav.Go<ExplorerPage>())), new("Linguistics laboratory", "Morphology, syntax, corpus, and computational topics", "", "", new AsyncRelayCommand(() => Nav.Go<ExplorerPage>(p => p.Laboratory = true)))]);
    }
    async Task Resume(long id)
    {
        Message = null; if (await Bg(() => User.Unfinished(id)) is { } t) { await Nav.Go<TestPage>(p => p.Resume(id, t)); return; }
        await Bg(() => { User.DeleteUnfinished(id); return true; }); await LoadAsync(); Message = "This test could not be read, so it was removed from the list.";
    }
    async Task Remove(UnfinishedTest u) { Message = null; if (!await App.Dialogs.Confirm($"Remove “{u.Title}”? Its answers will be deleted.", "Remove test")) return; await Bg(() => { User.DeleteUnfinished(u.Id); return true; }); await LoadAsync(); }
    [RelayCommand] async Task Practice() { Message = null; await StartTest("Practice for you", await Bg(() => App.Tests.FromPlan(_plan)), "Practice"); }
    [RelayCommand] Task Review() => Nav.Go<RevisionPage>();
    [RelayCommand] async Task QuickQuiz() => await StartTest($"Quick practice, {App.Prefs.Level}", await Bg(() => App.Tests.Build(new QuestionFilter { Levels = [App.Prefs.Level] }, 10)), "Practice");
}

public sealed record LevelCard(string Level, string Label, string Description, string Progress, double Value, bool IsMine, IAsyncRelayCommand Open) { public string AccessibleName => $"{Label}. {Description}. {Progress}"; }
public sealed partial class LevelsPage(AppContextServices app) : Page(app)
{
    public override string Title => "CEFR levels"; public ObservableCollection<LevelCard> Levels { get; } = [];
    protected override async Task OnLoad()
    {
        var (topics, pr) = await Bg(() => (Content.Topics, User.Progress()));
        Fill(Levels, Cefr.All.Select(l => { var ts = topics.Where(t => t.Level == l).ToList(); int done = ts.Count(t => pr.GetValueOrDefault(t.Id)?.Completed ?? false); return new LevelCard(l, Cefr.Label(l), Cefr.Describe(l), $"{done} of {ts.Count} lessons completed", ts.Count == 0 ? 0 : 100.0 * done / ts.Count, l == App.Prefs.Level, new AsyncRelayCommand(() => Nav.Go<LibraryPage>(p => p.StartLevel = l))); }));
    }
    [RelayCommand] async Task Placement() => await StartTest("Placement test", await Bg(() => App.Tests.Placement()), "Placement");
}

public sealed partial class LibraryPage(AppContextServices app) : Page(app)
{
    public override string Title => "Grammar library"; public string StartLevel { get; set; } = "";
    List<(TopicSummary T, TopicProgress? P)> _all = []; bool _ready;
    public List<Choice> Levels { get; } = Choices.Levels(); public List<Choice> States { get; } = [new("", "Any progress"), new("new", "Not started"), new("open", "Started"), new("done", "Completed")];
    [ObservableProperty] private Choice? _level; [ObservableProperty] private Choice? _state; [ObservableProperty] private string _filter = ""; [ObservableProperty] private string _count = ""; [ObservableProperty] private IReadOnlyList<Row> _rows = [];
    partial void OnLevelChanged(Choice? value) => Apply(); partial void OnStateChanged(Choice? value) => Apply(); partial void OnFilterChanged(string value) => Apply();
    protected override async Task OnLoad() { _all = await Bg(() => { var p = User.Progress(); return Content.Topics.Select(t => (t, p.GetValueOrDefault(t.Id))).ToList(); }); _ready = true; Level ??= Levels.First(l => l.Value == StartLevel); State ??= States[0]; Apply(); }
    void Apply()
    {
        if (!_ready || Level is null || State is null) return; var f = Filter.Trim();
        Rows = [.. _all.Where(x => (Level.Value == "" || x.T.Level == Level.Value) && (f == "" || x.T.Title.Contains(f, StringComparison.OrdinalIgnoreCase) || x.T.Category.Contains(f, StringComparison.OrdinalIgnoreCase)) && State.Value switch { "new" => x.P is null, "open" => x.P is { Completed: false }, "done" => x.P is { Completed: true }, _ => true }).Select(x => TopicRow(x.T, x.P))];
        Count = Rows.Count == 1 ? "1 lesson" : $"{Rows.Count} lessons";
    }
}

public sealed record SectionItem(DomainInfo Domain, int Lessons) { public string Label => $"{Domain.Number}. {Domain.Title}"; public string Part => $"Part {Domain.PartNumber}. {Domain.Part}"; public override string ToString() => Label; }
public sealed record EntryItem(string Title, string Status, IReadOnlyList<Row> Lessons);
public sealed partial class ExplorerPage(AppContextServices app) : Page(app)
{
    /// <summary>Sections that belong to the linguistics laboratory: morphology, meaning, discourse, history, theory, and terminology.</summary>
    public static readonly HashSet<int> LabSections = [15, .. Enumerable.Range(46, 9), 55, 56, 65, .. Enumerable.Range(67, 9), 80];
    public override string Title => Laboratory ? "Linguistics laboratory" : "Category explorer"; [ObservableProperty, NotifyPropertyChangedFor(nameof(Title))] private bool _laboratory;
    [ObservableProperty] private IReadOnlyList<SectionItem> _sections = []; [ObservableProperty] private SectionItem? _selected; [ObservableProperty] private IReadOnlyList<EntryItem> _entries = []; [ObservableProperty] private string _summary = "";
    public string? StartSection { get; set; } bool _loaded;
    protected override async Task OnLoad()
    {
        var keep = Selected?.Domain.Id ?? StartSection; Sections = await Bg(() => Content.Domains.Where(d => !Laboratory || LabSections.Contains(d.Number)).Select(d => new SectionItem(d, Content.TopicsInSection(d.Id).Count)).ToList()); _loaded = true; Selected = Sections.FirstOrDefault(s => s.Domain.Id == keep) ?? Sections.FirstOrDefault();
    }
    partial void OnLaboratoryChanged(bool value) { if (_loaded) _ = LoadAsync(); }
    async partial void OnSelectedChanged(SectionItem? value)
    {
        if (value is null) return;
        try
        {
            var (es, pr) = await Bg(() => (Content.IndexEntries(value.Domain.Id), User.Progress())); if (Selected != value) return;
            Entries = [.. es.Select(e => new EntryItem(e.Title, e.Status switch { CoverageStatus.Covered => "Covered", CoverageStatus.Partial => "Partly covered", _ => "Not covered yet" }, [.. e.Topics.Select(Content.Summary).OfType<TopicSummary>().Select(t => TopicRow(t, pr.GetValueOrDefault(t.Id)))]))];
            Summary = $"{es.Count} entries: {es.Count(e => e.Status == CoverageStatus.Covered)} covered, {es.Count(e => e.Status == CoverageStatus.Partial)} partly covered{(es.Count(e => e.Status == CoverageStatus.Pending) is > 0 and var n ? $", {n} not covered yet" : "")}";
        }
        catch (Exception e) { Fail(e); }
    }
}

public sealed record ExampleView(string Kind, string Text, string? Note, System.Windows.Input.ICommand? Listen) { public string ListenName => "Listen: " + Text; }
public sealed record TermView(string Name, string Own, string Note);
public sealed record MistakeView(string Wrong, string Right, string Why, MistakeKind Kind) { public string RightText => string.Join("  or  ", Right.Split(" / ")); public string WrongLabel => Kind switch { MistakeKind.Style => "Often avoided", MistakeKind.Misconception => "Common belief", _ => "Incorrect" }; public string RightLabel => Kind switch { MistakeKind.Style => "Preferred", MistakeKind.Misconception => "In fact", _ => "Correct" }; }
public sealed record RuleView(string Title, string Status, string StatusHelp, Rule Rule, IReadOnlyList<ExampleView> Examples, IReadOnlyList<MistakeView> Mistakes);
public sealed partial class LessonPage(AppContextServices app) : Page(app)
{
    public string TopicId { get; set; } = ""; public override string Title => Topic?.Title ?? "Lesson"; public override string Section => "Library";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(Title))] private Topic? _topic; [ObservableProperty] private IReadOnlyList<RuleView> _rules = []; [ObservableProperty] private bool _isBookmarked; [ObservableProperty] private bool _isCompleted; [ObservableProperty] private string _facts = ""; [ObservableProperty] private string _sectionNames = ""; [ObservableProperty] private string _sourceText = ""; [ObservableProperty] private string _quizText = "";
    public ObservableCollection<Row> Before { get; } = []; public ObservableCollection<Row> Related { get; } = []; public ObservableCollection<Note> Notes { get; } = []; [ObservableProperty] private string _newNote = "";
    protected override async Task OnLoad()
    {
        if (Topic is null) User.OpenLesson(TopicId);
        var (t, pr, marks, notes, src) = await Bg(() => (Content.Topic(TopicId), User.Progress(), User.Bookmarks(), User.Notes(TopicId), Content.Sources())); if (t is null) { Message = "This lesson is no longer part of the installed content."; return; }
        Topic = t; IsBookmarked = marks.Contains(t.Id); IsCompleted = pr.GetValueOrDefault(t.Id)?.Completed ?? false; Fill(Notes, notes);
        var sections = Content.Domains.Where(d => Content.TopicsInSection(d.Id).Any(x => x.Id == t.Id)).Select(d => $"{d.Number}. {d.Title}"); SectionNames = "Index sections: " + string.Join("; ", sections);
        Facts = $"{Cefr.Label(t.Level)}  ·  Difficulty {t.Difficulty} of 5  ·  {t.Category}";
        bool voice = await Bg(() => App.Speech.Voices.Count > 0); Rules = [.. t.Rules.Select(r => new RuleView(r.Title, r.Status.ToString(), Help(r.Status), r, [.. r.Examples.Select(e => new ExampleView(e.Kind.ToString(), e.Text, e.Note, voice ? new RelayCommand(() => Say(e.Text)) : null))], [.. r.Mistakes.Select(m => new MistakeView(m.Wrong, m.Right, m.Why, m.Kind))]))];
        Row Link(string id) => TopicRow(Content.Summary(id)!, pr.GetValueOrDefault(id)); Fill(Before, t.Prerequisites.Select(Link)); Fill(Related, t.Related.Select(Link));
        var review = User.LessonReviews().FirstOrDefault(r => r.TopicId == t.Id); ReviewText = review is null ? "" : $"{(review.Status == "checked" ? "Checked" : "Marked as needing changes")}{(review.Reviewer == "" ? "" : $" by {review.Reviewer}")} on {review.UpdatedUtc.ToLocalTime():MMMM d, yyyy}.{(review.Comment == "" ? "" : " " + review.Comment)}";
        await LoadTerms(t); SourceText = t.Verification == Core.OwnLessons.Verification ? "This lesson was written in the lesson editor. It is not part of the GrammarMaster course." : $"Review status: {t.Verification} (written for GrammarMaster and checked by automated tests; not reviewed by an independent linguist). Sources: {string.Join("; ", src.Where(s => t.Sources.Contains(s.Id)).Select(s => $"{s.Title} ({s.License})"))}.";
        QuizText = t.Questions.Count == 0 ? "" : $"{t.Questions.Count} stored question{(t.Questions.Count == 1 ? "" : "s")}{(Engine.QuestionGenerator.Topics.Contains(t.Id) ? ", plus generated ones" : "")}. Every answer comes with an explanation.";
    }
    [ObservableProperty] private string _reviewText = ""; [ObservableProperty] private IReadOnlyList<TermView> _terms = [];
    async Task LoadTerms(Topic t)
    {
        string lang = App.Prefs.HelpLanguage; if (lang == "") { Terms = []; return; } string text = string.Join(' ', t.Rules.Select(r => r.Title + " " + r.Statement).Prepend(t.Introduction).Prepend(t.Title));
        Terms = await Bg(() => { var tr = Content.Translations(lang).ToDictionary(x => x.TermId); return Content.Terms().Where(x => tr.ContainsKey(x.Id)).Select(x => (x, n: System.Text.RegularExpressions.Regex.Matches(text, $@"\b{System.Text.RegularExpressions.Regex.Escape(x.Name)}s?\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase).Count + (x.TopicId == t.Id ? 100 : 0))).Where(x => x.n > 0).OrderByDescending(x => x.n).Take(6).Select(x => new TermView(x.x.Name, tr[x.x.Id].Name, tr[x.x.Id].Note)).ToList(); });
    }
#if WINDOWS
    [RelayCommand] void PrintLesson() { if (Topic is { } t) Print(() => Services.Documents.Lesson(t, App.Prefs.ShowBangla ? BanglaContent() : null), t.Title); } [RelayCommand] Task Review() => Nav.Go<ReviewPage>(p => p.StartTopic = TopicId);
#endif
    public override void Leaving() => App.Speech.Stop();
    static string Help(RuleStatus s) => s switch { RuleStatus.Strict => "A rule of standard English", RuleStatus.Convention => "A convention that most edited writing follows", RuleStatus.Style => "A matter of style, not correctness", RuleStatus.Register => "Depends on how formal the situation is", RuleStatus.Regional => "Differs between varieties of English", _ => "Grammarians and style guides disagree" };
    [RelayCommand] void ToggleBookmark() => IsBookmarked = User.ToggleBookmark(TopicId);
    [RelayCommand] void ToggleCompleted() { User.SetCompleted(TopicId, !IsCompleted); IsCompleted = !IsCompleted; }
    [RelayCommand] async Task Quiz() => await StartTest(Topic!.Title, await Bg(() => App.Tests.Topic(TopicId)), "Lesson quiz");
    [RelayCommand] void AddNote() { if (string.IsNullOrWhiteSpace(NewNote) || Topic is null) return; User.SaveNote(new Note(0, TopicId, Topic.Title, NewNote.Trim(), false, default)); NewNote = ""; Fill(Notes, User.Notes(TopicId)); }
}

public sealed partial class DictionaryPage(AppContextServices app) : Page(app)
{
    public override string Title => "Grammar dictionary"; List<Term> _all = []; [ObservableProperty] private string _filter = ""; [ObservableProperty] private IReadOnlyList<Term> _terms = []; [ObservableProperty] private Term? _selected; [ObservableProperty] private IReadOnlyList<Row> _seeAlso = []; [ObservableProperty] private Row? _lesson; public string? StartTerm { get; set; } Dictionary<string, TermTranslation> _own = []; [ObservableProperty] private TermTranslation? _translation; [ObservableProperty] private string _translationNote = "";
    protected override async Task OnLoad() { _all = await Bg(Content.Terms); string lang = App.Prefs.HelpLanguage; _own = lang == "" ? [] : (await Bg(() => Content.Translations(lang))).ToDictionary(x => x.TermId); TranslationNote = Choices.HelpNote(lang); Apply(); Selected = _all.FirstOrDefault(t => t.Id == StartTerm) ?? Selected ?? Terms.FirstOrDefault(); }
    partial void OnFilterChanged(string value) => Apply();
    void Apply() { var f = Filter.Trim(); Terms = f == "" ? _all : [.. _all.Where(t => t.Name.Contains(f, StringComparison.OrdinalIgnoreCase)).OrderByDescending(t => t.Name.StartsWith(f, StringComparison.OrdinalIgnoreCase)), .. _all.Where(t => !t.Name.Contains(f, StringComparison.OrdinalIgnoreCase) && t.Definition.Contains(f, StringComparison.OrdinalIgnoreCase))]; if (Selected is null || !Terms.Contains(Selected)) Selected = Terms.FirstOrDefault(); }
    partial void OnSelectedChanged(Term? value)
    {
        SeeAlso = value is null ? [] : [.. value.SeeAlso.Select(n => _all.FirstOrDefault(t => t.Name == n)).OfType<Term>().Select(t => new Row(t.Name, "", "", "", new RelayCommand(() => { Filter = ""; Selected = t; })))];
        Translation = value is null ? null : _own.GetValueOrDefault(value.Id); Lesson = value?.TopicId is { } id && Content.Summary(id) is { } s ? TopicRow(s) : null;
    }
}

public sealed record ComparisonView(Comparison Item, IReadOnlyList<Row> Lessons);
public sealed partial class ComparePage(AppContextServices app) : Page(app)
{
    public override string Title => "Comparisons"; [ObservableProperty] private IReadOnlyList<Comparison> _items = []; [ObservableProperty] private Comparison? _selected; [ObservableProperty] private IReadOnlyList<Row> _lessons = [];
    protected override async Task OnLoad() { Items = await Bg(Content.Comparisons); Selected ??= Items.FirstOrDefault(); }
    partial void OnSelectedChanged(Comparison? value) => Lessons = value is null ? [] : [.. value.Topics.Select(Content.Summary).OfType<TopicSummary>().Select(t => TopicRow(t))];
}

public sealed partial class SearchPage(AppContextServices app) : Page(app)
{
    const int PageSize = 30; public override string Title => "Search"; CancellationTokenSource? _cts; int _offset;
    [ObservableProperty] private string _query = ""; public List<Choice> Levels { get; } = Choices.Levels(); [ObservableProperty] private Choice? _level; [ObservableProperty] private IReadOnlyList<Choice> _sections = []; [ObservableProperty] private Choice? _sectionFilter; [ObservableProperty] private string _status = ""; [ObservableProperty] private bool _hasMore; public ObservableCollection<Row> Results { get; } = []; public ObservableCollection<Row> Suggestions { get; } = [];
    protected override async Task OnLoad() { if (Sections.Count == 0) { Sections = [new("", "All sections"), .. (await Bg(() => Content.Domains)).Select(d => new Choice(d.Id, $"{d.Number}. {d.Title}"))]; SectionFilter = Sections[0]; Level = Levels[0]; } await Run(false, 0); }
    partial void OnQueryChanged(string value) => _ = Run(false, 120); partial void OnLevelChanged(Choice? value) => _ = Run(false, 0); partial void OnSectionFilterChanged(Choice? value) => _ = Run(false, 0);
    [RelayCommand] Task More() => Run(true, 0);
    async Task Run(bool more, int delay)
    {
        if (Level is null || SectionFilter is null) return; _cts?.Cancel(); var ct = (_cts = new()).Token;
        try
        {
            if (delay > 0) await Task.Delay(delay, ct); string q = Query; if (!more) _offset = 0; if (q.Trim() == "") { Results.Clear(); Suggestions.Clear(); _hits = []; HasMore = false; Status = "Type a rule, a term, or part of an example."; return; }
            string? lv = Level.Value == "" ? null : Level.Value, dm = SectionFilter.Value == "" ? null : SectionFilter.Value; int off = _offset; var hits = await Bg(() => Content.Search(q, lv, dm, PageSize + 1, off)); if (ct.IsCancellationRequested) return; _hits = more ? [.. _hits, .. hits.Take(PageSize)] : [.. hits.Take(PageSize)];
            HasMore = hits.Count > PageSize; var rows = hits.Take(PageSize).Select(h => new Row(h.Title, h.Snippet, Cefr.Label(h.Level), h.Kind switch { "topic" => "Lesson", "rule" => "Rule", "example" => "Example", _ => "Dictionary" }, new AsyncRelayCommand(() => h.Kind == "term" ? Nav.Go<DictionaryPage>(p => p.StartTerm = h.RefId) : OpenLesson(h.TopicId!)))).ToList();
            if (more) foreach (var r in rows) Results.Add(r); else Fill(Results, rows); _offset += PageSize; Status = Results.Count == 0 ? "Nothing found. Check the spelling, or try a broader word such as “tense.”" : $"{Results.Count}{(HasMore ? " or more" : "")} result{(Results.Count == 1 ? "" : "s")}";
            if (!more) { var top = hits.Where(h => h.TopicId is not null).Select(h => h.TopicId!).Distinct().Take(3).ToList(); var rel = await Bg(() => top.SelectMany(t => Content.Topic(t)?.Related.Take(3) ?? []).Distinct().Where(t => !top.Contains(t)).Take(5).Select(Content.Summary).OfType<TopicSummary>().ToList()); if (!ct.IsCancellationRequested) Fill(Suggestions, rel.Select(t => TopicRow(t))); }
        }
        catch (OperationCanceledException) { }
        catch (Exception e) { Fail(e); }
    }
}
