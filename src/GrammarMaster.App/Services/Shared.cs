using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using GrammarMaster.App.ViewModels;
using GrammarMaster.Core;
using GrammarMaster.Data;
using GrammarMaster.Engine;
using Microsoft.Extensions.DependencyInjection;
namespace GrammarMaster.App.Services;

// This file and the view models are also compiled into the Android app (src/GrammarMaster.Mobile.Ui). What differs between the systems is in Platform and in the implementations of the interfaces below.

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

/// <summary>Keeps the current page and the way back.</summary>
public sealed partial class Navigator(IServiceProvider services) : ObservableObject
{
    readonly Stack<Page> _back = new(); [ObservableProperty] private Page? _current;
    public bool CanGoBack => _back.Count > 0;
    public Task Go<T>(Action<T>? setup = null, bool replace = false) where T : Page { var p = services.GetRequiredService<T>(); setup?.Invoke(p); return Show(p, replace); }
    async Task Show(Page p, bool replace)
    {
        if (Current is { } old) { if (!await old.CanLeave()) return; old.Leaving(); if (!replace && old.KeepInHistory) _back.Push(old); }
        Current = p; OnPropertyChanged(nameof(CanGoBack)); await p.LoadAsync();
    }
    public async Task Back() { if (_back.Count == 0 || Current is { } c && !await c.CanLeave()) return; Current?.Leaving(); Current = _back.Pop(); OnPropertyChanged(nameof(CanGoBack)); await Current.LoadAsync(); }
    public void ClearHistory() { _back.Clear(); OnPropertyChanged(nameof(CanGoBack)); }
}

/// <summary>Rebuilds the app around the active learner.</summary>
public sealed record Reopen(Func<Task> Run);

/// <summary>File pickers and confirmations; replaceable in tests.</summary>
public interface IDialogs
{
    Task<string?> Open(string title, string filter); Task<string?> Save(string title, string filter, string name); Task<bool> Confirm(string message, string action);
    /// <summary>Called when the file at the path from Save has been written. Returns where the learner finds it, or null when it was not kept.</summary>
    Task<string?> Saved(string path);
}

/// <summary>The voices and speech recognition of the system. Both work without a connection.</summary>
public interface ISpeech
{
    /// <summary>Names of the installed English voices. Empty when there is none.</summary>
    IReadOnlyList<string> Voices { get; }
    /// <summary>Why listening to the learner is not possible, or null when it is.</summary>
    string? ListenProblem { get; }
    /// <param name="rate">−10 (slowest) to 10 (fastest); 0 is normal.</param>
    void Speak(string text, string voice, int rate); void Stop();
    /// <summary>Records one sentence and returns the recognized words, or an empty string for silence.</summary>
    Task<string> ListenAsync(CancellationToken ct);
}

/// <summary>The optional daily reminder.</summary>
public interface IReminder { /// <returns>A problem in plain words, or null.</returns>
    Task<string?> Set(string time); Task Remove(); }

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
    /// <summary>What the learner should practice now, from their own results.</summary>
    public List<PracticePart> Plan(string level)
    {
        var topics = home.Content.Topics; var known = topics.ToDictionary(t => t.Id); var pr = home.User.Progress(); int rank = Cefr.Rank(level);
        var weak = pr.Values.Where(p => p.Attempts >= PracticePlan.WeakAttempts && p.Mastery < PracticePlan.WeakBelow && known.ContainsKey(p.TopicId)).OrderBy(p => p.Mastery).Select(p => p.TopicId).ToList();
        // New material: lessons that were opened but not practiced yet, then the learner's level and the levels above it.
        var fresh = topics.Where(t => t.Level != Cefr.Specialized && (pr.GetValueOrDefault(t.Id)?.Attempts ?? 0) == 0 && (pr.GetValueOrDefault(t.Id)?.LastUtc is not null || Cefr.Rank(t.Level) >= rank)).OrderByDescending(t => pr.GetValueOrDefault(t.Id)?.LastUtc ?? DateTime.MinValue).ThenBy(t => Cefr.Rank(t.Level)).ThenBy(t => t.Order).Select(t => t.Id).ToList();
        return PracticePlan.Make([.. home.User.Reviews(true).Select(r => r.TopicId).Where(known.ContainsKey)], home.User.Mistakes(PracticePlan.Size).Count, weak, fresh);
    }
    public List<Question> FromPlan(IReadOnlyList<PracticePart> plan)
    {
        var q = plan.Where(p => p.Reason == PracticeReason.Mistake).SelectMany(p => home.User.Mistakes(p.Count).Select(m => m.Question)).ToList(); foreach (var p in plan.Where(p => p.TopicId is not null)) q.AddRange(Topic(p.TopicId!, p.Count + 2).Where(x => q.All(y => y.Id != x.Id)).Take(p.Count)); return Shuffle(q);
    }
    public List<Question> Placement(int perLevel = 4) => [.. Cefr.Levels.SelectMany(l => home.Content.RandomQuestions(new QuestionFilter { Levels = [l], Formats = ChoiceFormats }, 40).DistinctBy(q => q.TopicId).Take(perLevel))];
}
