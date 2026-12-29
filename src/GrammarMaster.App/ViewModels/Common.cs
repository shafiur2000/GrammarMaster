using System.Collections.ObjectModel;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GrammarMaster.App.Services;
using GrammarMaster.Core;
using GrammarMaster.Data;
using Microsoft.Extensions.Logging;
namespace GrammarMaster.App.ViewModels;

/// <summary>Services that every page needs.</summary>
public sealed record AppContextServices(DataHome Home, Navigator Nav, Preferences Prefs, IDialogs Dialogs, TestBuilder Tests, ILoggerFactory Logs);

public abstract partial class Page(AppContextServices app) : ObservableObject
{
    protected AppContextServices App => app; protected ContentStore Content => app.Home.Content; protected UserStore User => app.Home.User; protected Navigator Nav => app.Nav;
    public abstract string Title { get; }
    /// <summary>The navigation entry that is highlighted while this page is open.</summary>
    public virtual string Section => GetType().Name.Replace("Page", "");
    public virtual bool KeepInHistory => true;
    public virtual bool CanLeave() => true; public virtual void Leaving() { }
    [ObservableProperty] private bool _isBusy; [ObservableProperty] private string? _message;
    public async Task LoadAsync() { IsBusy = true; try { await OnLoad(); } catch (Exception e) { Fail(e); } finally { IsBusy = false; } }
    protected virtual Task OnLoad() => Task.CompletedTask;
    protected void Fail(Exception e) { app.Logs.CreateLogger(GetType().Name).LogError(e, "Operation failed"); Message = e is Microsoft.Data.Sqlite.SqliteException ? "The database could not be read. Restart GrammarMaster; if this continues, restore a backup in Settings." : e.Message; }
    protected static Task<T> Bg<T>(Func<T> f) => Task.Run(f);
    protected Task OpenLesson(string id) => Nav.Go<LessonPage>(p => p.TopicId = id);
    protected Row TopicRow(TopicSummary t, TopicProgress? p = null, string? detail = null) => new(t.Title, detail ?? t.Category, Cefr.Label(t.Level), State(p), new AsyncRelayCommand(() => OpenLesson(t.Id)));
    protected static string State(TopicProgress? p) => p is null ? "" : p.Attempts > 0 ? $"Mastery {p.Mastery:P0}{(p.Completed ? ", completed" : "")}" : p.Completed ? "Completed" : p.LastUtc is not null ? "Started" : "";
    public static void Fill<T>(ObservableCollection<T> c, IEnumerable<T> items) { c.Clear(); foreach (var i in items) c.Add(i); }
    protected Task StartTest(string title, List<Question> q, string kind, TimeSpan? limit = null)
    {
        if (q.Count == 0) { Message = "No questions match this choice. Try a different level, topic, or format."; return Task.CompletedTask; }
        return Nav.Go<TestPage>(p => p.Start(new TestSession(title, q, limit, kind is "Exam" or "Placement"), kind));
    }
}

/// <summary>A clickable list entry.</summary>
public sealed record Row(string Title, string Detail, string Badge, string State, ICommand Command) { public string AccessibleName => string.Join(", ", new[] { Title, Badge, State }.Where(s => s.Length > 0)); }
public sealed record Stat(string Value, string Label);
public sealed record Meter(string Label, double Value, string Text) { public string AccessibleName => $"{Label}: {Text}"; }
public sealed record Choice(string Value, string Label) { public override string ToString() => Label; }

public static class Choices
{
    public static readonly Choice AnyLevel = new("", "All levels");
    public static List<Choice> Levels(bool any = true, bool special = true) => [.. (any ? new[] { AnyLevel } : []), .. (special ? Cefr.All : Cefr.Levels).Select(l => new Choice(l, $"{Cefr.Label(l)}{(l == "SP" ? "" : " · " + l switch { "A1" => "Beginner", "A2" => "Elementary", "B1" => "Intermediate", "B2" => "Upper intermediate", "C1" => "Advanced", _ => "Proficient" })}"))];
    public static string Format(QuestionFormat f) => f switch { QuestionFormat.MultipleChoice => "Multiple choice", QuestionFormat.FillBlank => "Fill in the blank", QuestionFormat.ErrorIdentification => "Error identification", QuestionFormat.SentenceCorrection => "Sentence correction", QuestionFormat.Transformation => "Sentence transformation", QuestionFormat.Rearrangement => "Word order", QuestionFormat.Matching => "Matching", QuestionFormat.TrueFalse => "Correct or incorrect", QuestionFormat.CompleteSentence => "Complete the sentence", QuestionFormat.PartOfSpeech => "Parts of speech", QuestionFormat.ClauseIdentification => "Clauses and phrases", QuestionFormat.VerbForm => "Verb forms", QuestionFormat.Punctuation => "Punctuation", _ => "Grammar in context" };
}
