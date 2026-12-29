using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using GrammarMaster.App.ViewModels;
using GrammarMaster.Core;
using GrammarMaster.Data;
using GrammarMaster.Engine;
using Microsoft.Extensions.DependencyInjection;
namespace GrammarMaster.App.Services;

/// <summary>Typed access to the stored preferences.</summary>
public sealed class Preferences(DataHome home)
{
    string Get(string k, string d) => home.User.Setting(k) ?? d;
    static int Int(string s, int d, int lo, int hi) => int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? Math.Clamp(v, lo, hi) : d;
    public string Theme { get => Get("Theme", "System"); set => home.User.SetSetting("Theme", value); }
    public int TextScale { get => Int(Get("TextScale", "100"), 100, 80, 175); set => home.User.SetSetting("TextScale", value.ToString(CultureInfo.InvariantCulture)); }
    public string Level { get => Get("Level", "A1") is var l && Cefr.Levels.Contains(l) ? l : "A1"; set => home.User.SetSetting("Level", value); }
    public int DailyGoal { get => Int(Get("DailyGoal", "15"), 15, 5, 240); set => home.User.SetSetting("DailyGoal", value.ToString(CultureInfo.InvariantCulture)); }
    public bool Onboarded { get => Get("Onboarded", "0") == "1"; set => home.User.SetSetting("Onboarded", value ? "1" : "0"); }
    /// <summary>Language of the extra term explanations: es, bn, zh, or empty for English only.</summary>
    public string HelpLanguage { get => Get("HelpLanguage", ""); set => home.User.SetSetting("HelpLanguage", value); }
    /// <summary>Whether the panel with Bangla explanations is open.</summary>
    public bool ShowBangla { get => Get("ShowBangla", "0") == "1"; set => home.User.SetSetting("ShowBangla", value ? "1" : "0"); }
    public string Voice { get => Get("Voice", ""); set => home.User.SetSetting("Voice", value); }
    public int SpeechRate { get => Int(Get("SpeechRate", "-1"), -1, -10, 10); set => home.User.SetSetting("SpeechRate", value.ToString(CultureInfo.InvariantCulture)); }
    public string Reviewer { get => Get("Reviewer", ""); set => home.User.SetSetting("Reviewer", value); }
    public bool LocalModel { get => Get("LocalModel", "0") == "1"; set => home.User.SetSetting("LocalModel", value ? "1" : "0"); }
    public string LocalModelAddress { get => Get("LocalModelAddress", "http://127.0.0.1:11434"); set => home.User.SetSetting("LocalModelAddress", value); }
}

public sealed class ThemeService(Preferences prefs)
{
    public bool IsDark { get; private set; }
    public void Apply()
    {
        var res = Application.Current.Resources;
        // High-contrast users keep the colors they chose in Windows.
        string name = SystemParameters.HighContrast ? "HighContrast" : (IsDark = prefs.Theme == "Dark" || prefs.Theme == "System" && SystemIsDark()) ? "Dark" : "Light";
        var dict = new ResourceDictionary { Source = new Uri($"/GrammarMaster;component/Themes/{name}.xaml", UriKind.Relative) };
        res.MergedDictionaries.RemoveAt(0); res.MergedDictionaries.Insert(0, dict);
    }
    static bool SystemIsDark()
    {
        try { return Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) is 0; }
        catch (Exception e) when (e is System.Security.SecurityException or System.IO.IOException) { return false; }
    }
}

/// <summary>Keeps the current page and the way back.</summary>
public sealed partial class Navigator(IServiceProvider services) : ObservableObject
{
    readonly Stack<Page> _back = new(); [ObservableProperty] private Page? _current;
    public bool CanGoBack => _back.Count > 0;
    public Task Go<T>(Action<T>? setup = null, bool replace = false) where T : Page { var p = services.GetRequiredService<T>(); setup?.Invoke(p); return Show(p, replace); }
    async Task Show(Page p, bool replace)
    {
        if (Current is { } old) { if (!old.CanLeave()) return; old.Leaving(); if (!replace && old.KeepInHistory) _back.Push(old); }
        Current = p; OnPropertyChanged(nameof(CanGoBack)); await p.LoadAsync();
    }
    public async Task Back() { if (_back.Count == 0 || Current is { } c && !c.CanLeave()) return; Current?.Leaving(); Current = _back.Pop(); OnPropertyChanged(nameof(CanGoBack)); await Current.LoadAsync(); }
    public void ClearHistory() { _back.Clear(); OnPropertyChanged(nameof(CanGoBack)); }
}

/// <summary>Counts time only while the window is active and the learner has used the keyboard, mouse, or touch in the past two minutes.</summary>
public sealed class StudyClock : IDisposable
{
    readonly DataHome _home; readonly DispatcherTimer _timer; readonly PreProcessInputEventHandler _input; DateTime _lastInput = DateTime.UtcNow; int _pending;
    public StudyClock(DataHome home) { _home = home; _timer = new DispatcherTimer(TimeSpan.FromSeconds(5), DispatcherPriority.Background, (_, _) => Tick(), Application.Current.Dispatcher); InputManager.Current.PreProcessInput += _input = (_, e) => { if (e.StagingItem.Input is KeyEventArgs or MouseEventArgs or TouchEventArgs) _lastInput = DateTime.UtcNow; }; }
    public void Dispose() { _timer.Stop(); InputManager.Current.PreProcessInput -= _input; }
    void Tick() { if (Application.Current.MainWindow is { IsActive: true } && DateTime.UtcNow - _lastInput < TimeSpan.FromMinutes(2)) _pending += 5; if (_pending >= 30) Flush(); }
    public void Flush() { if (_pending == 0) return; _home.User.AddStudyTime(_pending); _pending = 0; }
}

/// <summary>Rebuilds the app around the active learner.</summary>
public sealed record Reopen(Func<Task> Run);

/// <summary>File pickers and confirmations; replaceable in tests.</summary>
public interface IDialogs { string? Open(string title, string filter); string? Save(string title, string filter, string name); bool Confirm(string message, string action); void Tell(string message); }
public sealed class Dialogs : IDialogs
{
    public string? Open(string title, string filter) { var d = new Microsoft.Win32.OpenFileDialog { Title = title, Filter = filter, CheckFileExists = true }; return d.ShowDialog(Application.Current.MainWindow) == true ? d.FileName : null; }
    public string? Save(string title, string filter, string name) { var d = new Microsoft.Win32.SaveFileDialog { Title = title, Filter = filter, FileName = name, OverwritePrompt = true }; return d.ShowDialog(Application.Current.MainWindow) == true ? d.FileName : null; }
    public bool Confirm(string message, string action) => MessageBox.Show(message, action, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes;
    public void Tell(string message) => MessageBox.Show(message, "GrammarMaster", MessageBoxButton.OK, MessageBoxImage.Information);
}

/// <summary>Builds tests from stored and generated questions.</summary>
public sealed class TestBuilder(DataHome home)
{
    public static readonly QuestionFormat[] ChoiceFormats = [QuestionFormat.MultipleChoice, QuestionFormat.ErrorIdentification, QuestionFormat.Contextual, QuestionFormat.PartOfSpeech, QuestionFormat.ClauseIdentification];
    static List<Question> Shuffle(IEnumerable<Question> q) { var a = q.ToArray(); Random.Shared.Shuffle(a); return [.. a]; }
    public List<Question> Build(QuestionFilter f, int count, bool generated = true)
    {
        var made = !generated ? [] : QuestionGenerator.Generate(count, Random.Shared.Next(), q => (f.Topics is null || f.Topics.Contains(q.TopicId)) && (f.Levels is null || f.Levels.Contains(q.Level)) && (f.Formats is null || f.Formats.Contains(q.Format)) && q.Difficulty >= f.MinDifficulty && q.Difficulty <= f.MaxDifficulty);
        var stored = home.Content.RandomQuestions(f, count);
        // About one third generated when both kinds are available.
        int wantMade = Math.Min(made.Count, Math.Max(count / 3, count - stored.Count)); return Shuffle(stored.Take(count - wantMade).Concat(made.Take(wantMade)));
    }
    public int Available(QuestionFilter f) => home.Content.CountQuestions(f);
    public List<Question> Topic(string id, int count = 10) => Build(new QuestionFilter { Topics = [id] }, count);
    public List<Question> Placement(int perLevel = 4) => [.. Cefr.Levels.SelectMany(l => home.Content.RandomQuestions(new QuestionFilter { Levels = [l], Formats = ChoiceFormats }, 40).DistinctBy(q => q.TopicId).Take(perLevel))];
}
