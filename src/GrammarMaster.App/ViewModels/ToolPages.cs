using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GrammarMaster.App.Services;
using GrammarMaster.Core;
using GrammarMaster.Data;
using GrammarMaster.Engine;
namespace GrammarMaster.App.ViewModels;

public sealed partial class AnalyzerPage(AppContextServices app, SentenceAnalyzer analyzer) : Page(app)
{
    public override string Title => "Sentence analyzer"; [ObservableProperty] private string _input = "The book that you lent me was written by a friend of mine."; [ObservableProperty] private IReadOnlyList<SentenceAnalysis> _results = []; [ObservableProperty] private bool _modelEnabled; [ObservableProperty] private string _modelStatus = ""; [ObservableProperty] private IReadOnlyList<string> _models = []; [ObservableProperty] private string? _model; [ObservableProperty] private string _modelAnswer = ""; [ObservableProperty] private bool _modelReady; public int MaxLength => SentenceAnalyzer.MaxCharacters; CancellationTokenSource? _cts;
    protected override async Task OnLoad() { ModelEnabled = App.Prefs.LocalModel; if (ModelEnabled) { try { using var m = new LocalModel(App.Prefs.LocalModelAddress); var s = await m.CheckAsync(); ModelStatus = s.Message; Models = s.Models; Model ??= s.Models.FirstOrDefault(); ModelReady = s.Available; } catch (ArgumentException e) { ModelStatus = e.Message; ModelReady = false; } } }
    [RelayCommand] async Task Analyze() { Message = null; ModelAnswer = ""; var t = Input; if (string.IsNullOrWhiteSpace(t)) { Results = []; Message = "Type a sentence first."; return; } try { IsBusy = true; Results = await Bg(() => analyzer.Analyze(t)); if (Results.Count == 0) Message = "No English words were found."; } catch (Exception e) { Fail(e); } finally { IsBusy = false; } }
    [RelayCommand] async Task AskModel() { if (Model is null || string.IsNullOrWhiteSpace(Input)) return; _cts?.Cancel(); var ct = (_cts = new()).Token; ModelAnswer = "The local model is working. This can take a while."; try { using var m = new LocalModel(App.Prefs.LocalModelAddress); var a = await m.ExplainAsync(Model, Input, ct); ModelAnswer = a.Trim() == "" ? "The model returned an empty answer." : a; } catch (OperationCanceledException) { ModelAnswer = ""; } catch (Exception e) when (e is System.Net.Http.HttpRequestException or System.Text.Json.JsonException or KeyNotFoundException) { ModelAnswer = "The local model did not answer. Check that Ollama is still running."; } }
    public override void Leaving() => _cts?.Cancel();
}

public sealed record IssueView(string Kind, string Original, string Suggestion, string Message, Row? Lesson, string Code = "") { public string AccessibleName => $"{Kind}: {Original}. {Message}"; }
public sealed partial class CorrectionPage(AppContextServices app, Corrector corrector) : Page(app)
{
    public override string Title => "Sentence correction"; [ObservableProperty] private string _input = ""; [ObservableProperty] private string _corrected = ""; [ObservableProperty] private bool _hasResult; [ObservableProperty] private string _summary = ""; [ObservableProperty] private IReadOnlyList<IssueView> _issues = []; public int MaxLength => Corrector.MaxCharacters;
    [RelayCommand] void Example() => Input = "She don't know nothing about it. I have seen him yesterday, he was very tired. Many informations is wrong.";
    [RelayCommand]
    async Task Check()
    {
        Message = null; var t = Input; if (string.IsNullOrWhiteSpace(t)) { HasResult = false; Message = "Type or paste some text first."; return; }
        try
        {
            IsBusy = true; var r = await Bg(() => corrector.Check(t)); Corrected = r.Corrected;
            Issues = ViewOf(r, t);
            int e = r.Issues.Count(i => i.Kind == IssueKind.Error), p = r.Issues.Count(i => i.Kind == IssueKind.Possible), st = r.Issues.Count(i => i.Kind == IssueKind.Style);
            Summary = e + p + st == 0 ? "No problems found by the built-in rules. This does not prove that the text is free of errors." : $"{e} error{(e == 1 ? "" : "s")}, {p} possible, {st} style suggestion{(st == 1 ? "" : "s")}. Only errors are changed in the corrected version."; HasResult = true;
        }
        catch (Exception e) { Fail(e); }
        finally { IsBusy = false; }
    }
    [RelayCommand] async Task Copy() => Message = await Platform.Copy(Corrected) ? "Copied." : "Another program is using the clipboard. Try again.";
}

public sealed partial class BookmarksPage(AppContextServices app) : Page(app)
{
    public override string Title => "Bookmarks"; public ObservableCollection<Row> Items { get; } = []; [ObservableProperty] private bool _isEmpty;
    protected override async Task OnLoad() { var (m, p) = await Bg(() => (User.Bookmarks(), User.Progress())); Fill(Items, m.Select(Content.Summary).OfType<TopicSummary>().Select(t => TopicRow(t, p.GetValueOrDefault(t.Id)))); IsEmpty = Items.Count == 0; }
    [RelayCommand] Task Browse() => Nav.Go<LibraryPage>();
}

public sealed partial class NotebookPage(AppContextServices app) : Page(app)
{
    public override string Title => "Notebook"; [ObservableProperty] private string _filter = ""; List<Note> _all = []; [ObservableProperty] private IReadOnlyList<Note> _notes = []; [ObservableProperty] private Note? _selected; [ObservableProperty] private string _noteTitle = ""; [ObservableProperty] private string _body = ""; [ObservableProperty] private bool _inRevisionList; [ObservableProperty] private Row? _lesson; long _id; string? _topic; bool _dirty, _filling;
    protected override async Task OnLoad() { _all = await Bg(() => User.Notes()); Apply(); if (_id == 0 && !_dirty) Selected = Notes.FirstOrDefault(); }
    void Apply() { var f = Filter.Trim(); Notes = f == "" ? _all : [.. _all.Where(n => n.Title.Contains(f, StringComparison.OrdinalIgnoreCase) || n.Body.Contains(f, StringComparison.OrdinalIgnoreCase))]; }
    partial void OnFilterChanged(string value) => Apply(); partial void OnNoteTitleChanged(string value) => Touch(); partial void OnBodyChanged(string value) => Touch(); partial void OnInRevisionListChanged(bool value) => Touch(); void Touch() { if (!_filling) _dirty = true; }
    partial void OnSelectedChanged(Note? value) { if (value is null || value.Id == _id) return; SaveIfDirty(); Edit(value); }
    void Edit(Note n) { _filling = true; _id = n.Id; _topic = n.TopicId; NoteTitle = n.Title; Body = n.Body; InRevisionList = n.InRevisionList; Lesson = n.TopicId is { } t && Content.Summary(t) is { } s ? TopicRow(s) : null; _filling = false; _dirty = false; }
    void SaveIfDirty() { if (!_dirty || NoteTitle.Trim() == "" && Body.Trim() == "") return; _id = User.SaveNote(new Note(_id, _topic, NoteTitle.Trim() == "" ? "Untitled note" : NoteTitle.Trim(), Body, InRevisionList, default)); _dirty = false; }
    /// <summary>The phone app shows one note at a time. Going back to the list saves the note.</summary>
    public void CloseNote() { SaveIfDirty(); Message = null; _all = User.Notes(); Apply(); }
    [RelayCommand] void New() { SaveIfDirty(); _all = User.Notes(); Apply(); Selected = null; Edit(new Note(0, null, "", "", false, default)); Message = "New note. It is saved when you choose Save or leave the page."; }
    [RelayCommand] void Save() { if (NoteTitle.Trim() == "" && Body.Trim() == "") { Message = "Write a title or some text first."; return; } _dirty = true; SaveIfDirty(); _all = User.Notes(); Apply(); Selected = Notes.FirstOrDefault(n => n.Id == _id); Message = "Saved."; }
    [RelayCommand] async Task Delete() { if (_id == 0) return; if (!await App.Dialogs.Confirm($"Delete the note “{NoteTitle}”? This cannot be undone.", "Delete note")) return; User.DeleteNote(_id); _dirty = false; _id = 0; _all = User.Notes(); Apply(); Selected = Notes.FirstOrDefault(); if (Selected is null) Edit(new Note(0, null, "", "", false, default)); Message = "Deleted."; }
    public override void Leaving() => SaveIfDirty(); public override void Pausing() => SaveIfDirty();
}

public sealed record DayBar(string Label, double Height, string Text);
public sealed partial class ProgressPage(AppContextServices app) : Page(app)
{
    public override string Title => "Progress"; public ObservableCollection<Stat> Stats { get; } = []; public ObservableCollection<Meter> Levels { get; } = []; public ObservableCollection<Meter> Accuracy { get; } = []; public ObservableCollection<DayBar> Days { get; } = []; public ObservableCollection<Row> Strong { get; } = []; public ObservableCollection<Row> Weak { get; } = []; public ObservableCollection<Row> Recent { get; } = []; [ObservableProperty] private bool _isEmpty;
    protected override async Task OnLoad()
    {
        var (s, p, tests, topics) = await Bg(() => (User.Stats(), User.Progress(), User.Sessions(8), Content.Topics)); IsEmpty = s.Attempts == 0 && s.CompletedLessons == 0; var time = TimeSpan.FromSeconds(s.StudySeconds);
        Fill(Stats, [new(s.CompletedLessons.ToString(), "Lessons completed"), new($"{s.Streak}", s.Streak == 1 ? "Day in a row" : "Days in a row"), new(time.TotalHours >= 1 ? $"{(int)time.TotalHours} h {time.Minutes} min" : $"{time.Minutes} min", "Study time"), new(s.Attempts == 0 ? "–" : $"{(double)s.Correct / s.Attempts:P0}", "Overall accuracy"), new(s.Sessions.ToString(), "Tests finished")]);
        Fill(Levels, Cefr.All.Select(l => { var t = topics.Where(x => x.Level == l).ToList(); int d = t.Count(x => p.GetValueOrDefault(x.Id)?.Completed ?? false); return new Meter(Cefr.Label(l), t.Count == 0 ? 0 : 100.0 * d / t.Count, $"{d} of {t.Count}"); }));
        Fill(Accuracy, Cefr.All.Where(s.ByLevel.ContainsKey).Select(l => { var (n, c) = s.ByLevel[l]; return new Meter(Cefr.Label(l), 100.0 * c / n, $"{(double)c / n:P0} of {n}"); }));
        var today = DateOnly.FromDateTime(DateTime.Now); var last = Enumerable.Range(0, 14).Select(i => today.AddDays(i - 13)).Select(d => (d, m: s.SecondsByDay.GetValueOrDefault(d) / 60.0)).ToList(); double max = Math.Max(10, last.Max(x => x.m)); Fill(Days, last.Select(x => new DayBar(x.d.ToString("MMM d"), x.m > 0 ? Math.Max(3, 110 * x.m / max) : 0, $"{x.d:MMMM d}: {x.m:F0} minutes")));
        var seen = p.Values.Where(x => x.Attempts >= 3 && Content.Summary(x.TopicId) is not null).ToList(); Fill(Strong, seen.Where(x => x.Mastery >= 0.8).OrderByDescending(x => x.Mastery).Take(5).Select(x => TopicRow(Content.Summary(x.TopicId)!, x))); Fill(Weak, seen.Where(x => x.Mastery < 0.6).OrderBy(x => x.Mastery).Take(5).Select(x => TopicRow(Content.Summary(x.TopicId)!, x)));
        Fill(Recent, tests.Select(t => new Row(t.Title, $"{t.Kind}  ·  {t.FinishedUtc.ToLocalTime():MMM d, h:mm tt}", $"{t.Percent:F0}%", "", new AsyncRelayCommand(() => Nav.Go<ResultsPage>(r => r.SessionId = t.Id)))));
    }
    [RelayCommand] Task Start() => Nav.Go<ExercisePage>();
#if WINDOWS
    [RelayCommand] async Task PrintReport() { var (st, p, tests) = await Bg(() => (User.Stats(), User.Progress(), User.Sessions(20))); Print(() => Services.Documents.Progress(App.Learners.Active.Name, st, Content.Topics, p, tests), "Progress report"); }
#endif
}

public sealed partial class SettingsPage(AppContextServices app, ThemeService theme, ShellViewModel shell, IReminder reminder, Reopen reopen) : Page(app)
{
    public List<Choice> HelpLanguages => Choices.HelpLanguages; [ObservableProperty] private Choice? _helpLanguage; partial void OnHelpLanguageChanged(Choice? value) { if (!_filling && value is not null) App.Prefs.HelpLanguage = value.Value; }
    // ---- learners ----
    [ObservableProperty] private IReadOnlyList<Learner> _learners = []; [ObservableProperty] private Learner? _learner; [ObservableProperty] private string _learnerName = "";
    void LoadLearners() { Learners = [.. App.Learners.All]; Learner = App.Learners.Active; } bool Named(Action a) { try { a(); LearnerName = ""; LoadLearners(); return true; } catch (ArgumentException e) { Message = e.Message; return false; } }
    [RelayCommand] void AddLearner() { Message = null; string n = LearnerName.Trim(); if (Named(() => App.Learners.Add(n))) Message = $"{n} was added. Choose the name in the list, and then Switch learner."; }
    [RelayCommand] void RenameLearner() { Message = null; if (Learner is not { } l) return; if (Named(() => App.Learners.Rename(l.Id, LearnerName))) { shell.Learner = App.Learners.All.Count > 1 ? App.Learners.Active.Name : ""; Message = "Renamed."; } }
    [RelayCommand] async Task RemoveLearner() { Message = null; if (Learner is not { } l) return; if (l.Id != "" && l.Id != App.Learners.Active.Id && !await App.Dialogs.Confirm($"Remove {l.Name} from the list? The progress files are moved to a folder named “removed” and are not deleted.", "Remove learner")) return; try { App.Learners.Remove(l.Id); LoadLearners(); Message = $"{l.Name} was removed."; } catch (Exception e) when (e is ArgumentException or System.IO.IOException) { Message = e.Message; } }
    [RelayCommand] async Task SwitchLearner() { Message = null; if (Learner is not { } l || l.Id == App.Learners.Active.Id) { Message = "Choose another learner in the list first."; return; } string old = App.Learners.Active.Id; try { App.Learners.Activate(l.Id); await reopen.Run(); } catch (Exception e) { App.Learners.Activate(old); Fail(e); } }
    // ---- reminder ----
    public List<Choice> Times { get; } = [new("", "No reminder"), .. Enumerable.Range(12, 34).Select(i => new Choice($"{i / 2:00}:{i % 2 * 30:00}", $"Every day at {new DateTime(2000, 1, 1, i / 2, i % 2 * 30, 0):h:mm tt}"))]; [ObservableProperty] private Choice? _remindAt;
    async partial void OnRemindAtChanged(Choice? value)
    {
        if (_filling || value is null) return; Message = null;
        try { if (value.Value == "") { await reminder.Remove(); App.Learners.Reminder = ""; Message = "The reminder is off."; return; } var bad = await reminder.Set(value.Value); if (bad is null) { App.Learners.Reminder = value.Value; Message = "The reminder is set. It appears only when today's goal is not finished and GrammarMaster is closed."; } else { Message = bad; _filling = true; RemindAt = Times.FirstOrDefault(t => t.Value == App.Learners.Reminder) ?? Times[0]; _filling = false; } } catch (Exception e) { Fail(e); }
    }
    bool _filling = true; public override string Title => "Settings"; public List<Choice> Themes { get; } = [new("System", Platform.SystemTheme), new("Light", "Light"), new("Dark", "Dark")]; public List<Choice> Levels { get; } = Choices.Levels(false, false); public int[] Scales { get; } = [80, 90, 100, 110, 125, 150, 175]; public int[] Goals { get; } = [5, 10, 15, 20, 30, 45, 60];
    [ObservableProperty] private Choice? _theme; [ObservableProperty] private Choice? _level; [ObservableProperty] private int _textScale; [ObservableProperty] private int _goal; [ObservableProperty] private bool _localModel; [ObservableProperty] private string _modelAddress = ""; [ObservableProperty] private string _modelStatus = ""; [ObservableProperty] private string _dataFolder = ""; [ObservableProperty] private string _backupText = ""; public ObservableCollection<string> ImportIssues { get; } = [];
    protected override async Task OnLoad() { _filling = true; HelpLanguage = HelpLanguages.FirstOrDefault(l => l.Value == App.Prefs.HelpLanguage) ?? HelpLanguages[0]; RemindAt = Times.FirstOrDefault(t => t.Value == App.Learners.Reminder) ?? Times[0]; LoadLearners(); Theme = Themes.First(t => t.Value == App.Prefs.Theme); Level = Levels.First(l => l.Value == App.Prefs.Level); TextScale = Scales.MinBy(s => Math.Abs(s - App.Prefs.TextScale)); Goal = Goals.MinBy(g => Math.Abs(g - App.Prefs.DailyGoal)); LocalModel = App.Prefs.LocalModel; ModelAddress = App.Prefs.LocalModelAddress; DataFolder = App.Home.Root; _filling = false; await Backups(); }
    async Task Backups() { var b = await Bg(App.Home.Backups); BackupText = b.Count == 0 ? "No backup yet." : $"{b.Count} backup{(b.Count == 1 ? "" : "s")} kept. Latest: {System.IO.File.GetLastWriteTime(b[0]):MMMM d, yyyy h:mm tt}."; }
    partial void OnThemeChanged(Choice? value) { if (_filling || value is null) return; App.Prefs.Theme = value.Value; theme.Apply(); } partial void OnLevelChanged(Choice? value) { if (!_filling && value is not null) App.Prefs.Level = value.Value; } partial void OnTextScaleChanged(int value) { if (_filling) return; App.Prefs.TextScale = value; shell.RefreshScale(); } partial void OnGoalChanged(int value) { if (!_filling) App.Prefs.DailyGoal = value; } partial void OnLocalModelChanged(bool value) { if (_filling) return; App.Prefs.LocalModel = value; ModelStatus = value ? "Choose Test connection to see whether Ollama is running." : ""; }
    [RelayCommand] async Task TestModel() { try { using var m = new LocalModel(ModelAddress.Trim()); App.Prefs.LocalModelAddress = ModelAddress.Trim(); ModelStatus = "Checking..."; ModelStatus = (await m.CheckAsync()).Message; } catch (ArgumentException e) { ModelStatus = e.Message; } }
    const string BackupFilter = "GrammarMaster backup (*.gmbackup)|*.gmbackup";
    [RelayCommand] async Task Backup() { var f = await App.Dialogs.Save("Save a backup", BackupFilter, $"GrammarMaster-{DateTime.Now:yyyy-MM-dd}.gmbackup"); if (f is null) return; try { await Task.Run(() => App.Home.BackupTo(f)); if (await App.Dialogs.Saved(f) is { } place) Message = $"Backup saved to {place}."; } catch (Exception e) { Fail(e); } await Backups(); }
    [RelayCommand] async Task Restore() { var f = await App.Dialogs.Open("Choose a backup", BackupFilter); if (f is null || !await App.Dialogs.Confirm("Replace your current progress, notes, and settings with this backup? Your current data will be backed up first.", "Restore backup")) return; try { await Task.Run(() => App.Home.Restore(f)); theme.Apply(); shell.RefreshScale(); Nav.ClearHistory(); await LoadAsync(); Message = "Backup restored. Your earlier data was saved in the backup folder."; } catch (Exception e) { Fail(e); } }
    [RelayCommand] async Task Import() { var f = await App.Dialogs.Open("Choose a content pack", "GrammarMaster content pack (*.json)|*.json"); if (f is null) return; try { IsBusy = true; var r = await Bg(() => App.Home.ImportPack(f)); Fill(ImportIssues, r.Issues.Take(20).Select(i => i.ToString())); Message = r.Accepted ? $"Imported {r.Topics} lesson{(r.Topics == 1 ? "" : "s")} and {r.Questions} question{(r.Questions == 1 ? "" : "s")}. Your progress was not changed." : "The pack was not imported because it has errors. Nothing was changed."; } catch (Exception e) { Fail(e); } finally { IsBusy = false; } }
    [RelayCommand] async Task ResetProgress() { if (!await App.Dialogs.Confirm("Erase all test results, unfinished tests, lesson progress, study time, review dates, and flashcard results? Notes, bookmarks, and settings are kept. A backup is made first.", "Reset progress")) return; try { await Task.Run(() => { App.Home.Backup("before-reset"); User.ResetProgress(); }); Message = "Progress was reset. A backup from before the reset is in the backup folder."; } catch (Exception e) { Fail(e); } await Backups(); }
#if WINDOWS
    [RelayCommand] void OpenFolder() { try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(App.Home.Root) { UseShellExecute = true }); } catch (System.ComponentModel.Win32Exception) { Message = $"The folder could not be opened. Its location is {App.Home.Root}."; } }
#endif
}

public sealed partial class AboutPage(AppContextServices app) : Page(app)
{
    public override string Title => "About and licenses"; [ObservableProperty] private string _version = ""; [ObservableProperty] private string _contentText = ""; [ObservableProperty] private string _notices = ""; [ObservableProperty] private IReadOnlyList<SourceInfo> _sources = [];
    protected override async Task OnLoad()
    {
        var v = typeof(AboutPage).Assembly.GetName().Version!; Version = $"Version {v.Major}.{v.Minor}.{v.Build}"; var s = await Bg(Content.Stats); ContentText = $"{s.Topics} lessons, {s.Rules} rules, and {s.Questions} stored questions. {s.Covered} of {s.Entries} master-index entries are fully named in a lesson; the rest are treated more briefly. Content build {s.Build}."; Sources = await Bg(Content.Sources);
        Notices = await Bg(() => { static string R(string n) => Platform.Shipped(n) ?? $"{n} is missing from this installation."; return R("LICENSE.txt") + "\n\n" + R("THIRD-PARTY-NOTICES.md"); });
    }
}
