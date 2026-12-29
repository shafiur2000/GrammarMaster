using System.Globalization;
using System.Text.Json;
using GrammarMaster.Core;
namespace GrammarMaster.Data;

public sealed record TopicProgress(string TopicId, bool Completed, double Mastery, int Attempts, DateTime? LastUtc);
public sealed record SessionSummary(long Id, string Title, string Kind, DateTime FinishedUtc, int QuestionCount, double Score, double MaxScore, int DurationSeconds) { public double Percent => MaxScore <= 0 ? 0 : 100 * Score / MaxScore; }
public sealed record AttemptRecord(string QuestionId, string TopicId, string Level, bool Correct, string? Response, Question Question, DateTime AnsweredUtc);
public sealed record Note(long Id, string? TopicId, string Title, string Body, bool InRevisionList, DateTime UpdatedUtc);
/// <summary>Status is "checked" or "changes".</summary>
public sealed record LessonReview(string TopicId, string Status, string Comment, string Reviewer, DateTime UpdatedUtc);
public sealed record WritingDraft(string TaskId, string Body, List<int> Checked, bool Finished, DateTime UpdatedUtc);
public sealed record LearningStats(int CompletedLessons, int Streak, int StudySeconds, int Attempts, int Correct, int Sessions, IReadOnlyDictionary<DateOnly, int> SecondsByDay, IReadOnlyDictionary<string, (int Total, int Correct)> ByLevel);

public sealed record UnfinishedTest(long Id, string Title, string Kind, int Answered, int QuestionCount, int? SecondsLeft, DateTime SavedUtc);

/// <summary>Everything that belongs to the learner. Lives in its own file so content updates cannot affect it.</summary>
public sealed class UserStore(Database db, TimeProvider clock)
{
    public Database Database => db;
    DateTime Now => clock.GetUtcNow().UtcDateTime; static string S(DateTime d) => d.ToString("O", CultureInfo.InvariantCulture);
    DateOnly Today => DateOnly.FromDateTime(clock.GetLocalNow().DateTime);
    DateOnly Local(DateTime utc) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), clock.LocalTimeZone));

    public string? Setting(string key) { using var c = db.Open(); return c.Scalar<string?>("SELECT Value FROM ApplicationSettings WHERE Key=$k", ("$k", key)); }
    public void SetSetting(string key, string value) { using var c = db.Open(); c.Exec("INSERT INTO ApplicationSettings VALUES($k,$v) ON CONFLICT(Key) DO UPDATE SET Value=excluded.Value", ("$k", key), ("$v", value)); }

    public void OpenLesson(string topicId) { using var c = db.Open(); c.Exec("INSERT INTO UserProgress(TopicId,Opened,LastOpenedUtc) VALUES($t,1,$n) ON CONFLICT(TopicId) DO UPDATE SET Opened=Opened+1,LastOpenedUtc=excluded.LastOpenedUtc", ("$t", topicId), ("$n", S(Now))); }
    public void SetCompleted(string topicId, bool done)
    {
        using var c = db.Open(); using var tx = c.BeginTransaction();
        c.Exec("INSERT INTO UserProgress(TopicId,CompletedUtc) VALUES($t,$n) ON CONFLICT(TopicId) DO UPDATE SET CompletedUtc=CASE WHEN $n IS NULL THEN NULL ELSE coalesce(CompletedUtc,$n) END", ("$t", topicId), ("$n", done ? S(Now) : null));
        if (done) c.Exec("INSERT OR IGNORE INTO RevisionSchedules VALUES($t,$e,1,0,0,$d)", ("$t", topicId), ("$e", ReviewScheduler.StartEase), ("$d", S(Now.AddDays(1))));
        tx.Commit();
    }
    public string? LastLesson() { using var c = db.Open(); return c.Scalar<string?>("SELECT TopicId FROM UserProgress WHERE LastOpenedUtc IS NOT NULL ORDER BY LastOpenedUtc DESC LIMIT 1"); }
    public Dictionary<string, TopicProgress> Progress()
    {
        using var c = db.Open();
        var att = c.Query("SELECT TopicId,Correct FROM (SELECT TopicId,Correct,Id,row_number() OVER (PARTITION BY TopicId ORDER BY Id DESC) n FROM UserAttempts) WHERE n<=20 ORDER BY TopicId,n", r => (r.GetString(0), r.GetInt32(1) == 1)).ToLookup(x => x.Item1, x => x.Item2);
        var pro = c.Query("SELECT TopicId,CompletedUtc IS NOT NULL,LastOpenedUtc FROM UserProgress", r => (Id: r.GetString(0), Done: r.GetInt32(1) == 1, Last: r.IsDBNull(2) ? (DateTime?)null : r.Utc(2))).ToDictionary(x => x.Id);
        return pro.Keys.Union(att.Select(g => g.Key)).ToDictionary(k => k, k => { var l = att[k].ToList(); pro.TryGetValue(k, out var p); return new TopicProgress(k, p.Done, Mastery.Compute(l), l.Count, p.Last); });
    }

    /// <summary>Keeps the file open until the result is disposed. When its last connection closes, SQLite merges and deletes the journal, which is slow on Windows; a page that saves often should not wait for that each time.</summary>
    public IDisposable KeepOpen() { var c = db.Open(); c.Scalar<long>("SELECT count(*) FROM UnfinishedTests"); return c; }
    public const int KeepUnfinished = 10;
    /// <summary>Stores a test that is still open, under its id or as a new entry. Only the latest ten are kept.</summary>
    public long SaveUnfinished(long id, SavedTest t)
    {
        using var c = db.Open(); int? left = t.LimitSeconds is { } l ? (int)Math.Max(0, l - t.ElapsedSeconds) : null; string Json<T>(T x) => JsonSerializer.Serialize(x, Compact);
        List<(string, object?)> p = [("$i", id), ("$a", t.Answers.Count(a => a.Checked || a.Response is not null)), ("$l", left), ("$n", S(Now)), ("$s", Json(new SavedState(t.Index, t.ElapsedSeconds, t.Answers)))];
        // This runs after every answer. Not waiting for the disk is quicker; a power failure could lose the last answer but not damage the file. The setting ends with this connection.
        c.Exec("PRAGMA synchronous=NORMAL"); using var tx = c.BeginTransaction();
        if (id <= 0 || c.Exec("UPDATE UnfinishedTests SET Answered=$a,SecondsLeft=$l,SavedUtc=$n,State=$s WHERE Id=$i", [.. p]) == 0)
        {
            c.Exec("INSERT INTO UnfinishedTests(Title,Kind,Answered,QuestionCount,SecondsLeft,SavedUtc,Body,State) VALUES($t,$k,$a,$q,$l,$n,$b,$s)", [.. p, ("$t", t.Title), ("$k", t.Kind), ("$q", t.Questions.Count), ("$b", Json(t with { Answers = [] }))]); id = c.Scalar<long>("SELECT last_insert_rowid()");
            c.Exec("DELETE FROM UnfinishedTests WHERE Id NOT IN (SELECT Id FROM UnfinishedTests ORDER BY SavedUtc DESC,Id DESC LIMIT $n)", ("$n", KeepUnfinished));
        }
        tx.Commit(); return id;
    }
    static readonly JsonSerializerOptions Compact = new(PackJson.Options) { WriteIndented = false };
    public List<UnfinishedTest> Unfinished() { using var c = db.Open(); return c.Query("SELECT Id,Title,Kind,Answered,QuestionCount,SecondsLeft,SavedUtc FROM UnfinishedTests ORDER BY SavedUtc DESC,Id DESC", r => new UnfinishedTest(r.GetInt64(0), r.GetString(1), r.GetString(2), r.GetInt32(3), r.GetInt32(4), r.IsDBNull(5) ? null : r.GetInt32(5), r.Utc(6))); }
    /// <summary>The stored test, or null when it is gone or cannot be read.</summary>
    public SavedTest? Unfinished(long id)
    {
        using var c = db.Open(); if (c.Query("SELECT Body,State FROM UnfinishedTests WHERE Id=$i", r => (Body: r.GetString(0), State: r.GetString(1)), ("$i", id)) is not [var row]) return null;
        try { return JsonSerializer.Deserialize<SavedTest>(row.Body, Compact) is { } t && JsonSerializer.Deserialize<SavedState>(row.State, Compact) is { } s && t with { Index = s.Index, ElapsedSeconds = s.ElapsedSeconds, Answers = s.Answers } is { IsUsable: true } whole ? whole : null; } catch (JsonException) { return null; }
    }
    public void DeleteUnfinished(long id) { using var c = db.Open(); c.Exec("DELETE FROM UnfinishedTests WHERE Id=$i", ("$i", id)); }

    public Dictionary<string, ReviewState> Cards() { using var c = db.Open(); return ReadCards(c, "").ToDictionary(x => x.TopicId); }
    static List<ReviewState> ReadCards(Microsoft.Data.Sqlite.SqliteConnection c, string tail, params (string, object?)[] p) => c.Query("SELECT CardId,Ease,IntervalDays,Repetitions,Lapses,DueUtc FROM Flashcards " + tail, r => new ReviewState(r.GetString(0), r.GetDouble(1), r.GetInt32(2), r.GetInt32(3), r.GetInt32(4), r.Utc(5)), p);
    /// <summary>Records how well a card was known and returns when it comes back. A card that is repeated before its day keeps its date, unless it was forgotten.</summary>
    public ReviewState RateCard(string cardId, CardRating rating)
    {
        using var c = db.Open(); using var tx = c.BeginTransaction(); var old = ReadCards(c, "WHERE CardId=$c", ("$c", cardId)).FirstOrDefault(); var now = Now; if (old is not null && old.DueUtc > now && rating != CardRating.Forgot) return old;
        var s = ReviewScheduler.Next(old, cardId, CardDeck.Accuracy(rating), now);
        c.Exec("INSERT INTO Flashcards VALUES($t,$e,$i,$r,$l,$d) ON CONFLICT(CardId) DO UPDATE SET Ease=excluded.Ease,IntervalDays=excluded.IntervalDays,Repetitions=excluded.Repetitions,Lapses=excluded.Lapses,DueUtc=excluded.DueUtc", ("$t", s.TopicId), ("$e", s.Ease), ("$i", s.IntervalDays), ("$r", s.Repetitions), ("$l", s.Lapses), ("$d", S(s.DueUtc)));
        tx.Commit(); return s;
    }

    /// <summary>Stores a finished test, its answers, and the resulting review dates in one transaction, and removes its unfinished copy.</summary>
    public long SaveSession(TestSession t, string kind, TimeSpan duration, long unfinished = 0)
    {
        using var c = db.Open(); using var tx = c.BeginTransaction(); var now = Now;
        c.Exec("INSERT INTO TestSessions(Title,Kind,FinishedUtc,QuestionCount,Score,MaxScore,DurationSeconds) VALUES($t,$k,$f,$q,$s,$m,$d)", ("$t", t.Title), ("$k", kind), ("$f", S(now)), ("$q", t.Questions.Count), ("$s", t.Score), ("$m", t.MaxScore), ("$d", (int)Math.Max(0, duration.TotalSeconds)));
        long id = c.Scalar<long>("SELECT last_insert_rowid()");
        for (int i = 0; i < t.Questions.Count; i++)
        {
            var q = t.Questions[i];
            c.Exec("INSERT INTO UserAttempts(SessionId,QuestionId,TopicId,Level,Correct,Response,Question,AnsweredUtc) VALUES($s,$q,$t,$l,$c,$r,$j,$n)", ("$s", id), ("$q", q.Id), ("$t", q.TopicId), ("$l", q.Level), ("$c", t.Grades[i]?.Correct == true ? 1 : 0), ("$r", t.Responses[i]), ("$j", JsonSerializer.Serialize(q, PackJson.Options)), ("$n", S(now)));
        }
        foreach (var g in t.Questions.Select((q, i) => (q.TopicId, Ok: t.Grades[i]?.Correct == true)).GroupBy(x => x.TopicId))
        {
            var old = Read(c, "WHERE TopicId=$t", ("$t", g.Key)).FirstOrDefault(); double acc = g.Average(x => x.Ok ? 1.0 : 0.0);
            // Extra practice before the due date must not inflate the interval; a poor result always counts.
            if (old is not null && old.DueUtc > now && ReviewScheduler.QualityFromAccuracy(acc) >= 3) continue;
            var s = ReviewScheduler.Next(old, g.Key, acc, now);
            c.Exec("INSERT INTO RevisionSchedules VALUES($t,$e,$i,$r,$l,$d) ON CONFLICT(TopicId) DO UPDATE SET Ease=excluded.Ease,IntervalDays=excluded.IntervalDays,Repetitions=excluded.Repetitions,Lapses=excluded.Lapses,DueUtc=excluded.DueUtc", ("$t", s.TopicId), ("$e", s.Ease), ("$i", s.IntervalDays), ("$r", s.Repetitions), ("$l", s.Lapses), ("$d", S(s.DueUtc)));
        }
        if (unfinished > 0) c.Exec("DELETE FROM UnfinishedTests WHERE Id=$i", ("$i", unfinished));
        tx.Commit(); return id;
    }
    /// <summary>Records that the learner judged their own typed answer to be acceptable.</summary>
    public void OverrideAnswer(long sessionId, string questionId, double points)
    {
        using var c = db.Open(); using var tx = c.BeginTransaction();
        if (c.Exec("UPDATE UserAttempts SET Correct=1 WHERE SessionId=$s AND QuestionId=$q AND Correct=0", ("$s", sessionId), ("$q", questionId)) > 0)
            c.Exec("UPDATE TestSessions SET Score=min(MaxScore,Score+$p) WHERE Id=$s", ("$s", sessionId), ("$p", points));
        tx.Commit();
    }
    public List<SessionSummary> Sessions(int limit = 50, int offset = 0) { using var c = db.Open(); return c.Query("SELECT Id,Title,Kind,FinishedUtc,QuestionCount,Score,MaxScore,DurationSeconds FROM TestSessions ORDER BY Id DESC LIMIT $n OFFSET $o", r => new SessionSummary(r.GetInt64(0), r.GetString(1), r.GetString(2), r.Utc(3), r.GetInt32(4), r.GetDouble(5), r.GetDouble(6), r.GetInt32(7)), ("$n", limit), ("$o", offset)); }
    public SessionSummary? Session(long id) { using var c = db.Open(); return c.Query("SELECT Id,Title,Kind,FinishedUtc,QuestionCount,Score,MaxScore,DurationSeconds FROM TestSessions WHERE Id=$i", r => new SessionSummary(r.GetInt64(0), r.GetString(1), r.GetString(2), r.Utc(3), r.GetInt32(4), r.GetDouble(5), r.GetDouble(6), r.GetInt32(7)), ("$i", id)).FirstOrDefault(); }
    const string AttemptCols = "SELECT QuestionId,TopicId,Level,Correct,Response,Question,AnsweredUtc FROM UserAttempts";
    static AttemptRecord Attempt(Microsoft.Data.Sqlite.SqliteDataReader r) => new(r.GetString(0), r.GetString(1), r.GetString(2), r.GetInt32(3) == 1, r.Str(4), JsonSerializer.Deserialize<Question>(r.GetString(5), PackJson.Options)!, r.Utc(6));
    public List<AttemptRecord> Attempts(long sessionId) { using var c = db.Open(); return c.Query(AttemptCols + " WHERE SessionId=$s ORDER BY Id", Attempt, ("$s", sessionId)); }
    /// <summary>Questions whose most recent answer was wrong.</summary>
    public List<AttemptRecord> Mistakes(int limit = 100) { using var c = db.Open(); return c.Query(AttemptCols + " WHERE Id IN (SELECT max(Id) FROM UserAttempts GROUP BY QuestionId) AND Correct=0 ORDER BY Id DESC LIMIT $n", Attempt, ("$n", limit)); }

    static List<ReviewState> Read(Microsoft.Data.Sqlite.SqliteConnection c, string tail, params (string, object?)[] p) => c.Query("SELECT TopicId,Ease,IntervalDays,Repetitions,Lapses,DueUtc FROM RevisionSchedules " + tail, r => new ReviewState(r.GetString(0), r.GetDouble(1), r.GetInt32(2), r.GetInt32(3), r.GetInt32(4), r.Utc(5)), p);
    public List<ReviewState> Reviews(bool dueOnly) { using var c = db.Open(); return dueOnly ? Read(c, "WHERE DueUtc<=$n ORDER BY DueUtc", ("$n", S(Now))) : Read(c, "ORDER BY DueUtc"); }

    public HashSet<string> Bookmarks() { using var c = db.Open(); return [.. c.Query("SELECT TopicId FROM Bookmarks ORDER BY CreatedUtc DESC", r => r.GetString(0))]; }
    public bool ToggleBookmark(string topicId)
    {
        using var c = db.Open(); if (c.Exec("DELETE FROM Bookmarks WHERE TopicId=$t", ("$t", topicId)) > 0) return false;
        c.Exec("INSERT INTO Bookmarks VALUES($t,$n)", ("$t", topicId), ("$n", S(Now))); return true;
    }
    public List<Note> Notes(string? topicId = null) { using var c = db.Open(); return c.Query("SELECT Id,TopicId,Title,Body,InRevisionList,UpdatedUtc FROM UserNotes WHERE $t IS NULL OR TopicId=$t ORDER BY UpdatedUtc DESC", r => new Note(r.GetInt64(0), r.Str(1), r.GetString(2), r.GetString(3), r.GetInt32(4) == 1, r.Utc(5)), ("$t", topicId)); }
    public long SaveNote(Note n)
    {
        using var c = db.Open(); (string, object?)[] p = [("$i", n.Id), ("$t", n.TopicId), ("$h", n.Title), ("$b", n.Body), ("$r", n.InRevisionList ? 1 : 0), ("$n", S(Now))];
        if (n.Id > 0 && c.Exec("UPDATE UserNotes SET TopicId=$t,Title=$h,Body=$b,InRevisionList=$r,UpdatedUtc=$n WHERE Id=$i", p) > 0) return n.Id;
        c.Exec("INSERT INTO UserNotes(TopicId,Title,Body,InRevisionList,UpdatedUtc) VALUES($t,$h,$b,$r,$n)", p); return c.Scalar<long>("SELECT last_insert_rowid()");
    }
    public void DeleteNote(long id) { using var c = db.Open(); c.Exec("DELETE FROM UserNotes WHERE Id=$i", ("$i", id)); }

    public List<LessonReview> LessonReviews() { using var c = db.Open(); return c.Query("SELECT TopicId,Status,Comment,Reviewer,UpdatedUtc FROM LessonReviews ORDER BY UpdatedUtc DESC", r => new LessonReview(r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(3), r.Utc(4))); }
    /// <summary>Stores a teacher's verdict on a lesson. An empty status removes it.</summary>
    public void SetReview(string topicId, string status, string comment, string reviewer)
    {
        using var c = db.Open(); if (status == "") { c.Exec("DELETE FROM LessonReviews WHERE TopicId=$t", ("$t", topicId)); return; }
        c.Exec("INSERT INTO LessonReviews VALUES($t,$s,$c,$r,$n) ON CONFLICT(TopicId) DO UPDATE SET Status=excluded.Status,Comment=excluded.Comment,Reviewer=excluded.Reviewer,UpdatedUtc=excluded.UpdatedUtc", ("$t", topicId), ("$s", status), ("$c", comment), ("$r", reviewer), ("$n", S(Now)));
    }
    public Dictionary<string, WritingDraft> Drafts() { using var c = db.Open(); return c.Query("SELECT TaskId,Body,Checked,Finished,UpdatedUtc FROM WritingDrafts", r => new WritingDraft(r.GetString(0), r.GetString(1), [.. r.GetString(2).Split(',', StringSplitOptions.RemoveEmptyEntries).Select(x => int.Parse(x, CultureInfo.InvariantCulture))], r.GetInt32(3) == 1, r.Utc(4))).ToDictionary(d => d.TaskId); }
    public void SaveDraft(string taskId, string body, IEnumerable<int> ticked, bool finished) { using var c = db.Open(); c.Exec("INSERT INTO WritingDrafts VALUES($t,$b,$c,$f,$n) ON CONFLICT(TaskId) DO UPDATE SET Body=excluded.Body,Checked=excluded.Checked,Finished=excluded.Finished,UpdatedUtc=excluded.UpdatedUtc", ("$t", taskId), ("$b", body), ("$c", string.Join(',', ticked)), ("$f", finished ? 1 : 0), ("$n", S(Now))); }

    public void AddStudyTime(int seconds) { if (seconds <= 0) return; using var c = db.Open(); c.Exec("INSERT INTO StudyTime VALUES($d,$s) ON CONFLICT(Day) DO UPDATE SET Seconds=Seconds+excluded.Seconds", ("$d", Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)), ("$s", seconds)); }
    public LearningStats Stats()
    {
        using var c = db.Open();
        var time = c.Query("SELECT Day,Seconds FROM StudyTime ORDER BY Day", r => (DateOnly.ParseExact(r.GetString(0), "yyyy-MM-dd", CultureInfo.InvariantCulture), r.GetInt32(1))).ToDictionary(x => x.Item1, x => x.Item2);
        var lv = c.Query("SELECT Level,count(*),sum(Correct) FROM UserAttempts GROUP BY Level", r => (r.GetString(0), (r.GetInt32(1), r.GetInt32(2)))).ToDictionary(x => x.Item1, x => x.Item2);
        // A day counts toward the streak when a test was finished or a lesson was completed.
        var days = c.Query("SELECT FinishedUtc FROM TestSessions UNION ALL SELECT CompletedUtc FROM UserProgress WHERE CompletedUtc IS NOT NULL", r => Local(r.Utc(0))).ToHashSet();
        return new(c.Scalar<int>("SELECT count(*) FROM UserProgress WHERE CompletedUtc IS NOT NULL"), Mastery.Streak(days, Today), time.Values.Sum(), lv.Values.Sum(x => x.Item1), lv.Values.Sum(x => x.Item2), c.Scalar<int>("SELECT count(*) FROM TestSessions"), time, lv);
    }
    public void ResetProgress()
    {
        using var c = db.Open(); using var tx = c.BeginTransaction();
        foreach (var t in (string[])["UserAttempts", "TestSessions", "UserProgress", "RevisionSchedules", "StudyTime", "UnfinishedTests", "Flashcards"]) c.Exec($"DELETE FROM {t}");
        tx.Commit();
    }
}
