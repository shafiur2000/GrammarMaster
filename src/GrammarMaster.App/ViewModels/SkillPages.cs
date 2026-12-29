using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GrammarMaster.App.Services;
using GrammarMaster.Core;
using GrammarMaster.Data;
using GrammarMaster.Engine;
namespace GrammarMaster.App.ViewModels;

public sealed partial class ReadingPage(AppContextServices app) : Page(app)
{
    public override string Title => "Reading"; public ObservableCollection<Row> Texts { get; } = []; public ObservableCollection<Row> Gaps { get; } = [];
    protected override async Task OnLoad()
    {
        var (all, best) = await Bg(() => (Content.Passages(), User.Sessions(1000).Where(s => s.Kind == "Reading").GroupBy(s => s.Title).ToDictionary(g => g.Key, g => g.Max(s => s.Percent))));
        Row R(Passage p) => new(p.Title, $"{p.Text.Split([' ', '\n'], StringSplitOptions.RemoveEmptyEntries).Length} words, {p.Questions.Count} questions", p.Level, best.TryGetValue(p.Title, out var b) ? $"Best result {b:F0}%" : "", new AsyncRelayCommand(() => StartTest(p.Title, p.Questions, "Reading")));
        Fill(Texts, all.Where(p => p.Kind == "reading").Select(R)); Fill(Gaps, all.Where(p => p.Kind == "cloze").Select(R));
    }
}

public sealed record WordView(string Text, string Mark, string Help) { public string AccessibleName => Help == "" ? Text : $"{Text}, {Help}"; }
/// <summary>A round of sentences that the learner hears. Dictation and speaking differ only in how the answer comes in.</summary>
public abstract partial class SentencePage(AppContextServices app) : Page(app)
{
    public const int Round = 10; List<string> _sentences = []; int _at; readonly List<double> _scores = [];
    public List<Choice> Levels { get; } = Choices.Levels(false, false); public List<Choice> Speeds { get; } = [new("-6", "Very slow"), new("-4", "Slow"), new("-1", "Normal"), new("2", "Fast")];
    [ObservableProperty] private Choice? _level; [ObservableProperty] private Choice? _speed; [ObservableProperty] private IReadOnlyList<string> _voices = []; [ObservableProperty] private string? _voice; [ObservableProperty] private string? _voiceProblem;
    [ObservableProperty] private bool _isRunning; [ObservableProperty] private string _position = ""; [ObservableProperty] private bool _isChecked; [ObservableProperty] private IReadOnlyList<WordView> _words = []; [ObservableProperty] private string _verdict = ""; [ObservableProperty] private string _nextText = "Next sentence"; [ObservableProperty] private string _roundResult = ""; [ObservableProperty] private bool _perfect;
    [ObservableProperty] private string _sentence = ""; protected abstract bool ReadFirst { get; }
    protected override async Task OnLoad()
    {
        Level ??= Levels.First(l => l.Value == App.Prefs.Level); Speed ??= Speeds.MinBy(s => Math.Abs(int.Parse(s.Value) - App.Prefs.SpeechRate)); if (Voices.Count > 0) return;
        Voices = await Bg(() => App.Speech.Voices); Voice = Voices.Contains(App.Prefs.Voice) ? App.Prefs.Voice : Voices.FirstOrDefault(); VoiceProblem = Voices.Count == 0 ? Platform.NoVoice : null;
    }
    partial void OnSpeedChanged(Choice? value) { if (value is not null) App.Prefs.SpeechRate = int.Parse(value.Value); } partial void OnVoiceChanged(string? value) { if (value is not null) App.Prefs.Voice = value; }
    [RelayCommand] async Task Start() { var l = Level!.Value; _sentences = await Bg(() => Content.Sentences(l, Round * 4).Where(s => !s.Any(char.IsDigit)).Take(Round).ToList()) /* "10" and "ten" sound the same */; _at = 0; _scores.Clear(); RoundResult = ""; if (_sentences.Count == 0) { Message = "No sentences were found for this level."; return; } IsRunning = true; Show(); }
    void Show() { Sentence = _sentences[_at]; Position = $"Sentence {_at + 1} of {_sentences.Count}"; IsChecked = false; Words = []; Verdict = ""; Perfect = false; NextText = _at == _sentences.Count - 1 ? "Finish" : "Next sentence"; Fresh(); if (ReadFirst) Listen(); }
    protected virtual void Fresh() { }
    [RelayCommand] void Listen() => Say(Sentence); [RelayCommand] void ListenSlowly() => Say(Sentence, 4);
    protected void Judge(string answer)
    {
        var r = WordCheck.Compare(Sentence, answer); double s = WordCheck.Score(r); if (_scores.Count > _at) _scores[_at] = Math.Max(_scores[_at], s); else _scores.Add(s); Perfect = r.All(w => w.Mark == WordMark.Right); int wrong = r.Count(w => w.Mark != WordMark.Right);
        Words = [.. r.Select(w => w.Mark switch { WordMark.Right => new WordView(w.Text, "right", ""), WordMark.Wrong => new(w.Text, "wrong", $"you had “{w.Heard}”"), WordMark.Missing => new(w.Text, "missing", "missing"), _ => new(w.Text, "extra", "not in the sentence") })];
        Verdict = Perfect ? "Every word is right." : $"{wrong} word{(wrong == 1 ? "" : "s")} to look at."; IsChecked = true;
    }
    [RelayCommand] void Next() { Message = null; if (_scores.Count <= _at) _scores.Add(0); if (++_at < _sentences.Count) { Show(); return; } IsRunning = false; RoundResult = $"Round finished. {_scores.Average():P0} of the words were right, and {_scores.Count(s => s == 1)} of {_scores.Count} sentences were perfect."; }
    public override void Leaving() => App.Speech.Stop();
}
public sealed partial class ListeningPage(AppContextServices app) : SentencePage(app)
{
    public override string Title => "Listening and dictation"; protected override bool ReadFirst => true; [ObservableProperty] private string _typed = ""; protected override void Fresh() => Typed = "";
    [RelayCommand] void Check() { if (string.IsNullOrWhiteSpace(Typed)) { Message = "Type what you hear first."; return; } Message = null; Judge(Typed); }
}
public sealed partial class SpeakingPage(AppContextServices app) : SentencePage(app)
{
    CancellationTokenSource? _cts; public override string Title => "Speaking (experimental)"; protected override bool ReadFirst => false; [ObservableProperty] private string? _listenProblem; [ObservableProperty] private bool _canRecord; [ObservableProperty] private bool _isRecording; [ObservableProperty] private string _heard = ""; protected override void Fresh() { Heard = ""; _cts?.Cancel(); }
    protected override async Task OnLoad() { await base.OnLoad(); ListenProblem = await Bg(() => App.Speech.ListenProblem); CanRecord = ListenProblem is null; }
    [RelayCommand]
    async Task Record()
    {
        Message = null; _cts?.Cancel(); var ct = (_cts = new()).Token; IsRecording = true;
        try { var t = await App.Speech.ListenAsync(ct); if (ct.IsCancellationRequested) return; if (t == "") { Message = "Nothing was heard. Speak close to the microphone, and try again."; return; } Heard = $"{Platform.Listener} heard: “{t}”"; Judge(t); }
        catch (OperationCanceledException) { } catch (Exception e) { Message = "Recording did not work. " + e.Message; } finally { if (_cts?.Token == ct) IsRecording = false; }
    }
    [RelayCommand] void StopRecording() => _cts?.Cancel(); public override void Leaving() { _cts?.Cancel(); base.Leaving(); }
}

public sealed partial class CheckLine(string text, bool on) : ObservableObject { public string Text => text; [ObservableProperty] private bool _isDone = on; }
public sealed partial class WritingPage(AppContextServices app, Corrector corrector) : Page(app)
{
    public override string Title => Task is null ? "Writing" : Task.Title; public ObservableCollection<Row> Tasks { get; } = [];
    [ObservableProperty, NotifyPropertyChangedFor(nameof(Title), nameof(IsList))] private WritingTask? _task; public bool IsList => Task is null; [ObservableProperty] private string _text = ""; [ObservableProperty] private string _wordCount = ""; [ObservableProperty] private string _limits = ""; [ObservableProperty] private IReadOnlyList<CheckLine> _checklist = []; [ObservableProperty] private IReadOnlyList<IssueView> _issues = []; [ObservableProperty] private string _feedback = ""; [ObservableProperty] private bool _showModel; [ObservableProperty] private bool _isFinished; public ObservableCollection<Row> Lessons { get; } = [];
    bool _filling, _dirty; public string? StartTask { get; set; } public int MaxLength => Corrector.MaxCharacters;
    protected override async Task OnLoad()
    {
        var (all, drafts) = await Bg(() => (Content.WritingTasks(), User.Drafts())); Fill(Tasks, all.Select(t => new Row(t.Title, $"{t.Category}, {t.MinWords} to {t.MaxWords} words", t.Level, drafts.TryGetValue(t.Id, out var d) ? d.Finished ? "Finished" : "Draft saved" : "", new RelayCommand(() => Open(t)))));
        if (Task is null && all.FirstOrDefault(t => t.Id == StartTask) is { } s) Open(s);
    }
    void Open(WritingTask t)
    {
        var d = User.Drafts().GetValueOrDefault(t.Id); _filling = true; Task = t; Text = d?.Body ?? ""; IsFinished = d?.Finished ?? false; Checklist = [.. t.Checklist.Select((c, i) => new CheckLine(c, d?.Checked.Contains(i) ?? false))]; foreach (var c in Checklist) c.PropertyChanged += (_, _) => _dirty = true;
        Limits = $"{t.MinWords} to {t.MaxWords} words"; Issues = []; Feedback = ""; ShowModel = false; Message = null; Fill(Lessons, t.Topics.Select(Content.Summary).OfType<TopicSummary>().Select(s => TopicRow(s))); Count(); _filling = false; _dirty = false;
    }
    int Words => Text.Split([' ', '\n', '\r', '\t'], StringSplitOptions.RemoveEmptyEntries).Count(w => w.Any(char.IsLetterOrDigit));
    void Count() { int n = Words; WordCount = $"{n} word{(n == 1 ? "" : "s")}" + (Task is null || n == 0 ? "" : n < Task.MinWords ? $", {Task.MinWords - n} more to reach the minimum" : n > Task.MaxWords ? $", {n - Task.MaxWords} over the maximum" : ", within the limits"); }
    partial void OnTextChanged(string value) { Count(); if (!_filling) _dirty = true; } partial void OnIsFinishedChanged(bool value) { if (!_filling) _dirty = true; }
    void Save() { if (Task is null || !_dirty) return; User.SaveDraft(Task.Id, Text, Checklist.Select((c, i) => (c, i)).Where(x => x.c.IsDone).Select(x => x.i), IsFinished); _dirty = false; }
    [RelayCommand] void SaveDraft() { _dirty = true; Save(); Message = "Saved."; }
    [RelayCommand] async Task BackToTasks() { Save(); Task = null; StartTask = null; Message = null; await LoadAsync(); }
    [RelayCommand] async Task Check()
    {
        Message = null; if (string.IsNullOrWhiteSpace(Text)) { Message = "Write something first."; return; } Save(); var t = Text;
        try { IsBusy = true; var r = await Bg(() => corrector.Check(t)); Issues = ViewOf(r, t); Feedback = Issues.Count == 0 ? "The built-in rules found no problems. They cannot judge ideas, tone, or organization, so use the checklist as well." : $"The built-in rules found {Issues.Count} place{(Issues.Count == 1 ? "" : "s")} to look at. They do not find every mistake."; } catch (Exception e) { Fail(e); } finally { IsBusy = false; }
    }
    [RelayCommand] void ToggleModel() => ShowModel = !ShowModel; public override void Leaving() => Save(); public override void Pausing() => Save();
}
