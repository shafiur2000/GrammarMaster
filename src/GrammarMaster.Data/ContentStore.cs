using System.Text.Json;
using GrammarMaster.Core;
using Microsoft.Data.Sqlite;
namespace GrammarMaster.Data;

public sealed record TopicSummary(string Id, string Title, string Level, int Difficulty, string DomainId, string Category, int Order);
public sealed record SearchHit(string Kind, string RefId, string? TopicId, string Level, string DomainId, string Title, string Snippet);
public sealed record QuestionFilter
{
    public IReadOnlyCollection<string>? Topics { get; init; }
    public IReadOnlyCollection<string>? Levels { get; init; }
    public IReadOnlyCollection<QuestionFormat>? Formats { get; init; }
    public int MinDifficulty { get; init; } = 1;
    public int MaxDifficulty { get; init; } = 5;
}

/// <summary>Read access to the curriculum. Topic summaries are cached; full lessons load on demand.</summary>
public sealed class ContentStore(Database db)
{
    readonly Lock _gate = new(); List<TopicSummary>? _topics; List<DomainInfo>? _domains; ILookup<string, string>? _byDomain; HashSet<string>? _vocab; readonly Dictionary<string, IReadOnlyDictionary<string, string>> _explained = [];
    public Database Database => db;
    public void Invalidate() { lock (_gate) { _topics = null; _domains = null; _byDomain = null; _vocab = null; _explained.Clear(); } }

    public IReadOnlyList<TopicSummary> Topics
    {
        get { lock (_gate) { if (_topics is null) { using var c = db.Open(); _topics = c.Query("SELECT t.Id,t.Title,t.Level,t.Difficulty,k.DomainId,k.Title,t.SortOrder FROM GrammarTopics t JOIN GrammarCategories k ON k.Id=t.CategoryId JOIN CefrLevels l ON l.Level=t.Level ORDER BY l.Rank,t.SortOrder", r => new TopicSummary(r.GetString(0), r.GetString(1), r.GetString(2), r.GetInt32(3), r.GetString(4), r.GetString(5), r.GetInt32(6))); } return _topics; } }
    }
    public IReadOnlyList<DomainInfo> Domains
    {
        get { lock (_gate) { if (_domains is null) { using var c = db.Open(); _domains = c.Query("SELECT Id,Number,Title,PartNumber,Part FROM GrammarDomains ORDER BY Number", r => new DomainInfo(r.GetString(0), r.GetInt32(1), r.GetString(2), r.GetInt32(3), r.GetString(4))); } return _domains; } }
    }
    /// <summary>All lessons linked to a section through the index, plus those whose home section it is.</summary>
    public IReadOnlyList<TopicSummary> TopicsInSection(string domainId)
    {
        lock (_gate)
        {
            if (_byDomain is null) { using var c = db.Open(); _byDomain = c.Query("SELECT e.DomainId,x.TopicId FROM IndexEntryTopics x JOIN IndexEntries e ON e.Id=x.EntryId UNION SELECT k.DomainId,t.Id FROM GrammarTopics t JOIN GrammarCategories k ON k.Id=t.CategoryId", r => (r.GetString(0), r.GetString(1))).ToLookup(x => x.Item1, x => x.Item2); }
            var ids = _byDomain[domainId].ToHashSet(); return [.. Topics.Where(t => ids.Contains(t.Id))];
        }
    }
    public TopicSummary? Summary(string id) => Topics.FirstOrDefault(t => t.Id == id);

    public List<IndexEntry> IndexEntries(string domainId)
    {
        using var c = db.Open();
        var links = c.Query("SELECT x.EntryId,x.TopicId FROM IndexEntryTopics x JOIN IndexEntries e ON e.Id=x.EntryId WHERE e.DomainId=$d", r => (r.GetString(0), r.GetString(1)), ("$d", domainId)).ToLookup(x => x.Item1, x => x.Item2);
        return c.Query("SELECT Id,Title,Status FROM IndexEntries WHERE DomainId=$d ORDER BY SortOrder", r => new IndexEntry(r.GetString(0), domainId, r.GetString(1), Enum.Parse<CoverageStatus>(r.GetString(2)), [.. links[r.GetString(0)]]), ("$d", domainId));
    }

    public Topic? Topic(string id)
    {
        using var c = db.Open(); (string, object?) p = ("$t", id);
        List<string> L(string sql) => c.Query(sql, r => r.GetString(0), p);
        ILookup<string, T> By<T>(string sql, Func<SqliteDataReader, T> f) => c.Query(sql, r => (r.GetString(0), f(r)), p).ToLookup(x => x.Item1, x => x.Item2);
        var head = c.Query("SELECT t.Title,t.Level,t.Difficulty,t.SortOrder,t.Verification,k.DomainId,k.Title,l.Introduction,l.Objectives,l.Application,l.Revision FROM GrammarTopics t JOIN GrammarCategories k ON k.Id=t.CategoryId JOIN Lessons l ON l.TopicId=t.Id WHERE t.Id=$t",
            r => new Topic { Id = id, Title = r.GetString(0), Level = r.GetString(1), Difficulty = r.GetInt32(2), Order = r.GetInt32(3), Verification = r.GetString(4), DomainId = r.GetString(5), Category = r.GetString(6), Introduction = r.GetString(7), Objectives = [.. r.GetString(8).Split('\n', StringSplitOptions.RemoveEmptyEntries)], Application = r.GetString(9), Revision = r.GetString(10) }, p).FirstOrDefault();
        if (head is null) return null;
        const string J = " x JOIN GrammarRules r ON r.Id=x.RuleId WHERE r.TopicId=$t ORDER BY r.SortOrder,x.SortOrder";
        var sub = By("SELECT x.RuleId,x.Id,x.Text FROM GrammarSubRules" + J, r => new SubRule(r.GetString(1), r.GetString(2)));
        var exc = By("SELECT x.RuleId,x.Id,x.Text FROM GrammarExceptions" + J, r => new RuleException(r.GetString(1), r.GetString(2)));
        var exa = By("SELECT x.RuleId,x.Id,x.Kind,x.Text,x.Note FROM GrammarExamples" + J, r => new Example(r.GetString(1), Enum.Parse<ExampleKind>(r.GetString(2)), r.GetString(3), r.Str(4)));
        var mis = By("SELECT x.RuleId,x.Id,x.Wrong,x.Correction,x.Why,x.Kind FROM GrammarMistakes" + J, r => new Mistake(r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), (MistakeKind)r.GetInt32(5)));
        var rules = c.Query("SELECT Id,Title,Status,Statement,Pattern,RegisterNote,VariationNote FROM GrammarRules WHERE TopicId=$t ORDER BY SortOrder", r => new Rule
        {
            Id = r.GetString(0), Title = r.GetString(1), Status = Enum.Parse<RuleStatus>(r.GetString(2)), Statement = r.GetString(3), Pattern = r.Str(4), Register = r.Str(5), Variation = r.Str(6),
            SubRules = [.. sub[r.GetString(0)]], Exceptions = [.. exc[r.GetString(0)]], Examples = [.. exa[r.GetString(0)]], Mistakes = [.. mis[r.GetString(0)]]
        }, p);
        return head with
        {
            Rules = rules, Prerequisites = L("SELECT PrerequisiteId FROM TopicPrerequisites WHERE TopicId=$t ORDER BY PrerequisiteId"), Related = L("SELECT RelatedId FROM TopicRelations WHERE TopicId=$t ORDER BY SortOrder"),
            Sources = L("SELECT SourceId FROM TopicSources WHERE TopicId=$t ORDER BY SourceId"), Questions = Load(c, "q.TopicId=$t", "q.rowid", [p])
        };
    }

    static List<Question> Load(SqliteConnection c, string where, string order, (string, object?)[] ps, int limit = -1)
    {
        string pick = $"SELECT q.Id FROM Questions q WHERE {where} ORDER BY {order} LIMIT {limit}";
        var ids = c.Query(pick, r => r.GetString(0), ps); if (ids.Count == 0) return [];
        var json = ("$ids", (object?)JsonSerializer.Serialize(ids));
        var ans = c.Query("SELECT QuestionId,Role,Text FROM AnswerOptions WHERE QuestionId IN (SELECT value FROM json_each($ids)) ORDER BY SortOrder", r => (r.GetString(0), r.GetString(1), r.GetString(2)), json).ToLookup(x => (x.Item1, x.Item2), x => x.Item3);
        var map = c.Query("SELECT q.Id,q.TopicId,q.RuleId,q.Format,q.Level,q.Difficulty,q.Prompt,q.Points,e.Text FROM Questions q JOIN AnswerExplanations e ON e.QuestionId=q.Id WHERE q.Id IN (SELECT value FROM json_each($ids))", r => new Question
        {
            Id = r.GetString(0), TopicId = r.GetString(1), RuleId = r.Str(2), Format = Enum.Parse<QuestionFormat>(r.GetString(3)), Level = r.GetString(4), Difficulty = r.GetInt32(5), Prompt = r.GetString(6), Points = r.GetInt32(7), Explanation = r.GetString(8),
            Options = [.. ans[(r.GetString(0), "option")]], Answers = [.. ans[(r.GetString(0), "answer")]]
        }, json).ToDictionary(q => q.Id);
        return [.. ids.Select(i => map[i])];
    }
    static (string, (string, object?)[]) Where(QuestionFilter f)
    {
        var w = new List<string> { "q.Difficulty BETWEEN $a AND $b" }; var ps = new List<(string, object?)> { ("$a", f.MinDifficulty), ("$b", f.MaxDifficulty) };
        void In<T>(IReadOnlyCollection<T>? v, string col, string n) { if (v is null) return; w.Add($"q.{col} IN (SELECT value FROM json_each({n}))"); ps.Add((n, JsonSerializer.Serialize(v.Select(x => x!.ToString())))); }
        In(f.Topics, "TopicId", "$tt"); In(f.Levels, "Level", "$ll"); In(f.Formats, "Format", "$ff");
        return (string.Join(" AND ", w), [.. ps]);
    }
    public List<Question> RandomQuestions(QuestionFilter f, int count) { var (w, p) = Where(f); using var c = db.Open(); return Load(c, w, "random()", p, Math.Clamp(count, 0, 1000)); }
    public int CountQuestions(QuestionFilter f) { var (w, p) = Where(f); using var c = db.Open(); return c.Scalar<int>($"SELECT count(*) FROM Questions q WHERE {w}", p); }

    // ---- search ----
    static List<string> Words(string s) => [.. System.Text.RegularExpressions.Regex.Matches(s.ToLowerInvariant().Replace('’', '\''), @"[\p{L}\p{N}]+").Select(m => m.Value).Take(12)];
    /// <summary>Full-text search. User text is split into words and quoted, so FTS operators in the input have no effect.</summary>
    public List<SearchHit> Search(string query, string? level = null, string? domainId = null, int limit = 40, int offset = 0)
    {
        var words = Words(query); if (words.Count == 0) return [];
        using var c = db.Open();
        List<SearchHit> Run(string sep, List<string> ws) => c.Query("""
            SELECT Kind,RefId,TopicId,Level,DomainId,Title,snippet(SearchIndex,6,'','',' … ',18) FROM SearchIndex
            WHERE SearchIndex MATCH $q AND ($l IS NULL OR Level=$l) AND ($d IS NULL OR DomainId=$d)
            ORDER BY bm25(SearchIndex,0,0,0,0,0,8,1) * CASE Kind WHEN 'topic' THEN 1.6 WHEN 'term' THEN 1.4 WHEN 'rule' THEN 1.2 ELSE 0.7 END, RefId LIMIT $n OFFSET $o
            """, r => new SearchHit(r.GetString(0), r.GetString(1), r.Str(2), r.GetString(3), r.GetString(4), r.GetString(5), r.GetString(6).Replace('\n', ' ')),
            ("$q", string.Join(sep, ws.Select((w, i) => $"\"{w}\"" + (i == ws.Count - 1 ? "*" : "")))), ("$l", level), ("$d", domainId), ("$n", limit), ("$o", offset));
        var hits = Run(" ", words); if (hits.Count > 0 || offset > 0) return hits;
        var fixedWords = words.Select(Closest).ToList(); hits = Run(" ", fixedWords);
        return hits.Count > 0 ? hits : Run(" OR ", fixedWords);
    }
    string Closest(string w)
    {
        lock (_gate) { if (_vocab is null) { using var c = db.Open(); _vocab = [.. c.Query("SELECT Title FROM GrammarTopics UNION SELECT Title FROM GrammarRules UNION SELECT Name FROM Terms", r => r.GetString(0)).SelectMany(Words)]; } }
        if (w.Length < 4 || _vocab.Contains(w)) return w;
        var best = _vocab.Where(v => Math.Abs(v.Length - w.Length) <= 2).Select(v => (v, d: Distance(v, w))).OrderBy(x => x.d).ThenBy(x => x.v, StringComparer.Ordinal).FirstOrDefault();
        return best.v is not null && best.d <= (w.Length > 6 ? 2 : 1) ? best.v : w;
    }
    static int Distance(string a, string b)
    {
        var d = new int[a.Length + 1, b.Length + 1]; for (int i = 0; i <= a.Length; i++) d[i, 0] = i; for (int j = 0; j <= b.Length; j++) d[0, j] = j;
        for (int i = 1; i <= a.Length; i++) for (int j = 1; j <= b.Length; j++)
            {
                d[i, j] = Math.Min(Math.Min(d[i - 1, j], d[i, j - 1]) + 1, d[i - 1, j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
                if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1]) d[i, j] = Math.Min(d[i, j], d[i - 2, j - 2] + 1);
            }
        return d[a.Length, b.Length];
    }

    public List<Term> Terms() { using var c = db.Open(); return c.Query("SELECT Id,Name,Definition,Example,SeeAlso,TopicId FROM Terms ORDER BY Name COLLATE NOCASE", r => new Term(r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(3), [.. r.GetString(4).Split('\n', StringSplitOptions.RemoveEmptyEntries)], r.Str(5))); }
    public List<Comparison> Comparisons() { using var c = db.Open(); return c.Query("SELECT Body FROM Comparisons ORDER BY Title", r => JsonSerializer.Deserialize<Comparison>(r.GetString(0), PackJson.Options)!); }
    public List<Passage> Passages(string? kind = null) { using var c = db.Open(); return c.Query("SELECT Body FROM Passages WHERE $k IS NULL OR Kind=$k ORDER BY SortOrder", r => JsonSerializer.Deserialize<Passage>(r.GetString(0), PackJson.Options)!, ("$k", kind)); }
    public List<WritingTask> WritingTasks() { using var c = db.Open(); return c.Query("SELECT Body FROM WritingTasks ORDER BY SortOrder", r => JsonSerializer.Deserialize<WritingTask>(r.GetString(0), PackJson.Options)!); }
    /// <summary>Explanations in one language by item; see <see cref="ExplanationKeys"/>. Cached, because the help panel looks many of them up at a time.</summary>
    public IReadOnlyDictionary<string, string> Explanations(string language)
    {
        lock (_gate) { if (!_explained.TryGetValue(language, out var d)) { using var c = db.Open(); _explained[language] = d = c.Query("SELECT ItemId,Text FROM Explanations WHERE Language=$l", r => (r.GetString(0), r.GetString(1)), ("$l", language)).ToDictionary(x => x.Item1, x => x.Item2); } return d; }
    }
    public List<TermTranslation> Translations(string language) { using var c = db.Open(); return c.Query("SELECT TermId,Language,Name,Note FROM TermTranslations WHERE Language=$l", r => new TermTranslation(r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(3)), ("$l", language)); }
    /// <summary>Correct example sentences, for listening and dictation.</summary>
    public List<string> Sentences(string? level, int count, int maxWords = 14)
    {
        using var c = db.Open();
        return [.. c.Query("SELECT DISTINCT e.Text FROM GrammarExamples e JOIN GrammarRules r ON r.Id=e.RuleId JOIN GrammarTopics t ON t.Id=r.TopicId WHERE t.Level=coalesce($l,t.Level) AND t.Level<>'SP' AND e.Note IS NULL AND r.Status IN ('Strict','Convention') AND length(e.Text) BETWEEN 12 AND 90 AND e.Text NOT GLOB '*[^A-Za-z ,.?!'']*' AND (e.Text GLOB '[A-Z]*.' OR e.Text GLOB '[A-Z]*?' OR e.Text GLOB '[A-Z]*!') ORDER BY random()", r => r.GetString(0), ("$l", level))
            .Where(s => s.Split(' ').Length is >= 3 and var n && n <= maxWords && s.Count(ch => ch is '.' or '?' or '!') == 1).Take(count)];
    }
    public List<SourceInfo> Sources() { using var c = db.Open(); return c.Query("SELECT Id,Title,Kind,License,Url,UsageNote FROM GrammarSources ORDER BY Id", r => new SourceInfo(r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetString(5))); }
    public (int Topics, int Rules, int Questions, int Entries, int Covered, string Build) Stats()
    {
        using var c = db.Open(); int N(string sql) => c.Scalar<int>(sql);
        return (N("SELECT count(*) FROM GrammarTopics"), N("SELECT count(*) FROM GrammarRules"), N("SELECT count(*) FROM Questions"), N("SELECT count(*) FROM IndexEntries"), N("SELECT count(*) FROM IndexEntries WHERE Status='Covered'"), c.Scalar<string>("SELECT Value FROM ContentMeta WHERE Key='BuildId'") ?? "");
    }
}
