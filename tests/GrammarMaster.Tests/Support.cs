using System.Text.Json;
using GrammarMaster.Engine.Nlp;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
namespace GrammarMaster.Tests;

public static class Shared
{
    public static readonly string Root = Find();
    static string Find() { var d = new DirectoryInfo(AppContext.BaseDirectory); while (d is not null && !File.Exists(Path.Combine(d.FullName, "GrammarMaster.slnx"))) d = d.Parent; return d?.FullName ?? throw new DirectoryNotFoundException("repository root"); }
    public static string ShippedDb => Path.Combine(Root, "database/content.db"); public static string Json => Path.Combine(Root, "content/json/grammarmaster-core.json");
    static readonly Lazy<ContentPack> _pack = new(() => JsonSerializer.Deserialize<ContentPack>(File.ReadAllText(Json), PackJson.Options)!);
    public static ContentPack Pack => _pack.Value; public static ContentPack FreshPack() => JsonSerializer.Deserialize<ContentPack>(File.ReadAllText(Json), PackJson.Options)!;
    public static readonly NlpPipeline Nlp = new(); public static readonly Corrector Corrector = new(Nlp);
    /// <summary>A small valid pack that adds one topic.</summary>
    public static ContentPack Addon(string id = "addon-topic") { var p = FreshPack(); var t = p.Topics.First(x => x.Questions.Count > 2); string json = JsonSerializer.Serialize(t, PackJson.Options).Replace($"\"{t.Id}", $"\"{id}"); var copy = JsonSerializer.Deserialize<Topic>(json, PackJson.Options)!; return JsonSerializer.Deserialize<ContentPack>(JsonSerializer.Serialize(p with { PackId = "addon", Title = "Add-on", Topics = [copy], Terms = [], Comparisons = [], Domains = [], Sources = [], Index = [], Passages = [], WritingTasks = [], Translations = [], Explanations = [] }, PackJson.Options), PackJson.Options)!; }
}

/// <summary>A data folder that is removed after the test.</summary>
public sealed class TempHome : IDisposable
{
    public string Root { get; } = Path.Combine(Path.GetTempPath(), "gm-test-" + Guid.NewGuid().ToString("N")); public FakeTimeProvider Clock { get; } = new(DateTimeOffset.UtcNow); public DataHome Home { get; private set; } = null!; public List<string> Notices { get; private set; } = [];
    public TempHome(bool start = true) { Directory.CreateDirectory(Root); if (start) Start(); }
    public DataHome Start(string? shipped = null) { Home = new(Root, shipped ?? Shared.ShippedDb, Clock, NullLogger.Instance); Notices = Home.Initialize(); return Home; }
    public string File(string n) => Path.Combine(Root, n);
    public TestSession Take(string topic, bool right, int n = 4) { var q = Home.Content.RandomQuestions(new QuestionFilter { Topics = [topic] }, n); var t = new TestSession("T", q, null, false); for (int i = 0; i < q.Count; i++) t.Submit(i, right ? Answers.Right(q[i]) : "wrong answer"); return t; }
    public void Dispose() { Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools(); Directory.Delete(Root, true); }
}
public static class Answers { public static string Right(Question q) => q.Format == QuestionFormat.Matching ? string.Join(Grader.MatchSeparator, q.Answers) : q.Answers[0]; }
