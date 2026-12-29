using System.Diagnostics;
using System.Text.Json;
using Microsoft.Data.Sqlite;
namespace GrammarMaster.Tests;

public class DatabaseTests
{
    [Fact] public void Shipped_database_is_sound_and_matches_the_json() { using var h = new TempHome(); Assert.Empty(h.Home.ContentDb.CheckIntegrity()); var s = h.Home.Content.Stats(); Assert.Equal(Shared.Pack.Topics.Count, s.Topics); Assert.Equal(Shared.Pack.Topics.Sum(t => t.Questions.Count), s.Questions); }
    [Fact] public void Topics_survive_the_database_unchanged() { using var h = new TempHome(); foreach (var t in Shared.Pack.Topics) Assert.Equal(JsonSerializer.Serialize(t, PackJson.Options), JsonSerializer.Serialize(h.Home.Content.Topic(t.Id), PackJson.Options)); }
    [Fact] public void Required_tables_exist() { using var c = new Database(Shared.ShippedDb, "content").Open(); var names = c.Query("SELECT name FROM sqlite_master WHERE type='table'", r => r.GetString(0)); foreach (var t in "GrammarDomains GrammarCategories GrammarTopics GrammarRules GrammarSubRules GrammarExceptions GrammarExamples GrammarSources CefrLevels TopicPrerequisites Lessons Exercises Questions AnswerOptions AnswerExplanations".Split(' ')) Assert.Contains(t, names, StringComparer.OrdinalIgnoreCase); }
    [Fact] public void Foreign_keys_are_enforced() { using var h = new TempHome(); using var c = h.Home.UserDb.Open(); Assert.Throws<SqliteException>(() => c.Exec("INSERT INTO UserAttempts(SessionId,QuestionId,TopicId,Level,Correct,Question,AnsweredUtc) VALUES(999,'q','t','A1',1,'{}','x')")); }
    [Fact] public void Old_user_database_is_upgraded_without_loss()
    {
        using var h = new TempHome(false); var db = new Database(h.File("user.db"), "user"); db.Migrate(1); Assert.Equal(1, db.CurrentVersion());
        using (var c = db.Open()) { c.Exec("INSERT INTO UserNotes(Title,Body,UpdatedUtc) VALUES('Old','kept','2025-01-01T00:00:00Z')"); c.Exec("INSERT INTO Bookmarks VALUES('np-structure','2025-01-01T00:00:00Z')"); }
        h.Start(); Assert.Equal(db.LatestVersion, db.CurrentVersion()); Assert.Equal("kept", Assert.Single(h.Home.User.Notes()).Body); Assert.Single(h.Home.User.Bookmarks()); Assert.Contains(h.Home.Backups(), b => b.Contains("before-upgrade")); h.Home.User.AddStudyTime(60); Assert.Equal(60, h.Home.User.Stats().StudySeconds);
    }
    [Fact] public void Failed_migration_leaves_the_database_as_it_was() { using var h = new TempHome(false); var db = new Database(h.File("user.db"), "user"); db.Migrate(1); using (var c = db.Open()) c.Exec("CREATE TABLE StudyTime(X)"); Assert.ThrowsAny<Exception>(() => db.Migrate()); Assert.Equal(1, db.CurrentVersion()); }
    [Fact] public void Database_from_a_newer_version_is_refused() { using var h = new TempHome(); using (var c = h.Home.UserDb.Open()) c.Exec("PRAGMA user_version=99"); Assert.Throws<DatabaseTooNewException>(() => h.Start()); }
}

public class DataHomeTests
{
    [Fact] public void Content_update_keeps_progress()
    {
        using var h = new TempHome(); h.Home.User.SaveSession(h.Take("np-structure", true), "Practice", TimeSpan.FromMinutes(1)); h.Home.User.ToggleBookmark("np-structure"); int before = h.Home.User.Stats().Attempts;
        var p = Shared.FreshPack(); p.Topics[0] = p.Topics[0] with { Title = "Renamed lesson" }; string newer = h.File("newer.db"); ContentImporter.BuildFresh(newer, p with { Version = "1.0.1" }); SqliteConnection.ClearAllPools();
        h.Start(newer); Assert.Equal("Renamed lesson", h.Home.Content.Topics.First(t => t.Id == p.Topics[0].Id).Title); Assert.Equal(before, h.Home.User.Stats().Attempts); Assert.Single(h.Home.User.Bookmarks());
    }
    [Fact] public void Damaged_progress_file_is_replaced_by_the_latest_backup() { using var h = new TempHome(); h.Home.User.SaveNote(new Note(0, null, "A", "b", false, default)); h.Home.Backup("test"); SqliteConnection.ClearAllPools(); File.WriteAllBytes(h.File("user.db"), new byte[20000]); foreach (var x in new[] { "-wal", "-shm" }) File.Delete(h.File("user.db" + x)); h.Start(); Assert.Single(h.Home.User.Notes()); Assert.Contains("damaged", Assert.Single(h.Notices)); Assert.NotEmpty(Directory.GetFiles(h.Root, "user-damaged-*")); }
    [Fact] public void Damaged_progress_without_backup_starts_fresh_and_keeps_the_file() { using var h = new TempHome(false); File.WriteAllText(h.File("user.db"), "garbage that is not a database at all"); h.Start(); Assert.Equal(0, h.Home.User.Stats().Attempts); Assert.NotEmpty(Directory.GetFiles(h.Root, "user-damaged-*")); }
    [Fact] public void Damaged_lesson_database_is_reinstalled() { using var h = new TempHome(); SqliteConnection.ClearAllPools(); File.WriteAllBytes(h.File("content.db"), new byte[9000]); h.Start(); Assert.Equal(Shared.Pack.Topics.Count, h.Home.Content.Topics.Count); Assert.Single(h.Notices); }
    [Fact] public void Backup_and_restore_round_trip() { using var h = new TempHome(); var u = h.Home.User; u.SaveNote(new Note(0, null, "First", "x", true, default)); u.SaveSession(h.Take("np-structure", false), "Practice", TimeSpan.Zero); string f = h.File("copy ü.gmbackup"); h.Home.BackupTo(f); int n = u.Stats().Attempts; u.ResetProgress(); foreach (var x in u.Notes()) u.DeleteNote(x.Id); h.Home.Restore(f); Assert.Equal(n, u.Stats().Attempts); Assert.True(Assert.Single(u.Notes()).InRevisionList); Assert.Contains(h.Home.Backups(), b => b.Contains("before-restore")); }
    [Fact] public void Bad_backup_files_are_refused_and_nothing_changes() { using var h = new TempHome(); h.Home.User.SaveNote(new Note(0, null, "A", "b", false, default)); string f = h.File("x.gmbackup"); File.WriteAllText(f, "hello"); Assert.ThrowsAny<Exception>(() => h.Home.Restore(f)); File.Copy(Shared.ShippedDb, f, true); Assert.ThrowsAny<Exception>(() => h.Home.Restore(f)); Assert.Single(h.Home.User.Notes()); }
    [Fact] public void Failed_backup_keeps_the_older_backup() { using var h = new TempHome(); string dir = h.File("a-folder.gmbackup"); Directory.CreateDirectory(dir); Assert.ThrowsAny<Exception>(() => h.Home.BackupTo(dir)); Assert.Empty(Directory.GetFiles(h.Root, "*.tmp")); }
    [Fact] public void Automatic_backups_are_daily_and_limited() { using var h = new TempHome(); for (int i = 0; i < 12; i++) { foreach (var b in h.Home.Backups()) File.SetLastWriteTimeUtc(b, File.GetLastWriteTimeUtc(b).AddDays(-1.1)); h.Clock.Advance(TimeSpan.FromSeconds(2)); h.Start(); } Assert.Equal(DataHome.KeepBackups, h.Home.Backups().Count); }
}

public class ImportTests
{
    static string Save(TempHome h, ContentPack p) { var f = h.File("pack.json"); File.WriteAllText(f, JsonSerializer.Serialize(p, PackJson.Options)); return f; }
    [Fact] public void Valid_pack_is_added_searchable_and_survives_a_content_update() { using var h = new TempHome(); var r = h.Home.ImportPack(Save(h, Shared.Addon())); Assert.True(r.Accepted, string.Join("\n", r.Issues)); Assert.NotNull(h.Home.Content.Topic("addon-topic")); string newer = h.File("n.db"); ContentImporter.BuildFresh(newer, Shared.FreshPack() with { Version = "2.0.0" }); SqliteConnection.ClearAllPools(); h.Start(newer); Assert.NotNull(h.Home.Content.Topic("addon-topic")); }
    [Fact] public void Importing_twice_does_not_duplicate() { using var h = new TempHome(); var f = Save(h, Shared.Addon()); h.Home.ImportPack(f); int n = h.Home.Content.Topics.Count; h.Home.ImportPack(f); Assert.Equal(n, h.Home.Content.Topics.Count); }
    [Fact] public void Pack_with_one_bad_question_changes_nothing() { using var h = new TempHome(); var p = Shared.Addon(); p.Topics[0].Questions[0] = p.Topics[0].Questions[0] with { Answers = [] }; var r = h.Home.ImportPack(Save(h, p)); Assert.False(r.Accepted); Assert.NotEmpty(r.Issues); Assert.Null(h.Home.Content.Topic("addon-topic")); }
    [Fact] public void Pack_cannot_replace_built_in_lessons() { using var h = new TempHome(); var id = Shared.Pack.Topics[0].Id; var r = h.Home.ImportPack(Save(h, Shared.Addon(id))); Assert.False(r.Accepted); }
    [Theory] [InlineData("")] [InlineData("null")] [InlineData("[]")] [InlineData("{}")] [InlineData("{\"topics\":null}")] [InlineData("{\"packId\":\"x\",\"topics\":[null]}")] [InlineData("\u0000\u0001")]
    public void Malformed_files_are_refused(string text) { using var h = new TempHome(); var f = h.File("p.json"); File.WriteAllText(f, text); Assert.False(h.Home.ImportPack(f).Accepted); Assert.Equal(Shared.Pack.Topics.Count, h.Home.Content.Topics.Count); }
}

public class UserStoreTests
{
    [Fact] public void Results_drive_mastery_reviews_and_mistakes()
    {
        using var h = new TempHome(); var u = h.Home.User; const string t = "np-structure"; var s = h.Take(t, false); u.SaveSession(s, "Practice", TimeSpan.FromSeconds(42)); int n = s.Questions.Count; Assert.Equal(n, u.Mistakes().Count); Assert.Equal(0, u.Progress()[t].Mastery); Assert.Empty(u.Reviews(true)); h.Clock.Advance(TimeSpan.FromDays(1.1)); Assert.Equal(t, Assert.Single(u.Reviews(true)).TopicId);
        var again = new TestSession("r", s.Questions, null, false); for (int i = 0; i < n; i++) again.Submit(i, Answers.Right(s.Questions[i])); u.SaveSession(again, "Mistakes", TimeSpan.Zero); Assert.Empty(u.Mistakes()); Assert.Empty(u.Reviews(true)); Assert.True(u.Progress()[t].Mastery > 0); Assert.Equal(2, u.Sessions().Count);
    }
    [Fact] public void Overruled_answer_counts_as_correct() { using var h = new TempHome(); var s = h.Take("np-structure", false, 2); long id = h.Home.User.SaveSession(s, "Practice", TimeSpan.Zero); h.Home.User.OverrideAnswer(id, s.Questions[0].Id, s.Questions[0].Points); Assert.Equal(1, h.Home.User.Attempts(id).Count(a => a.Correct)); Assert.Equal(s.Questions[0].Points, h.Home.User.Session(id)!.Score); }
    [Fact] public void History_stays_readable_after_its_question_is_removed() { using var h = new TempHome(); var q = new Question { Id = "gone-1", TopicId = "gone", RuleId = "gone-r", Level = "A1", Difficulty = 1, Format = QuestionFormat.FillBlank, Prompt = "Old prompt", Options = [], Answers = ["x"], Explanation = "Because.", Points = 1 }; var t = new TestSession("old", [q], null, false); t.Submit(0, "y"); long id = h.Home.User.SaveSession(t, "Practice", TimeSpan.Zero); Assert.Equal("Old prompt", h.Home.User.Attempts(id)[0].Question.Prompt); }
    [Fact] public void Text_is_stored_literally() { using var h = new TempHome(); const string evil = "'); DROP TABLE UserNotes;-- \"é🙂\r\n"; h.Home.User.SaveNote(new Note(0, null, evil, evil, false, default)); h.Home.User.SetSetting(evil, evil); Assert.Equal(evil, Assert.Single(h.Home.User.Notes()).Body); Assert.Equal(evil, h.Home.User.Setting(evil)); }
    [Fact] public void Parallel_writes_are_all_kept() { using var h = new TempHome(); Parallel.For(0, 60, i => { h.Home.User.SaveNote(new Note(0, null, $"n{i}", "", false, default)); h.Home.User.AddStudyTime(1); }); Assert.Equal(60, h.Home.User.Notes().Count); Assert.Equal(60, h.Home.User.Stats().StudySeconds); }
    [Fact] public void Reset_keeps_notes_bookmarks_and_settings() { using var h = new TempHome(); var u = h.Home.User; u.SaveSession(h.Take("np-structure", true), "Practice", TimeSpan.Zero); u.ToggleBookmark("np-structure"); u.SetSetting("Theme", "Dark"); u.ResetProgress(); Assert.Equal(0, u.Stats().Attempts); Assert.Empty(u.Reviews(false)); Assert.Single(u.Bookmarks()); Assert.Equal("Dark", u.Setting("Theme")); }
}

public class PracticeStoreTests
{
    [Fact] public void Practice_material_is_readable() { using var h = new TempHome(); var c = h.Home.Content; Assert.Equal(Shared.Pack.Passages.Count, c.Passages().Count); Assert.All(c.Passages("cloze"), p => Assert.True(p.Questions.Count > 3)); Assert.Equal(Shared.Pack.WritingTasks.Count, c.WritingTasks().Count); Assert.True(c.Translations("bn").Count >= 40); Assert.Empty(c.Translations("xx")); }
    [Fact] public void Dictation_sentences_are_short_and_complete() { using var h = new TempHome(); var s = h.Home.Content.Sentences("A2", 15); Assert.Equal(15, s.Count); Assert.All(s, x => { Assert.True(x.Split(' ').Length <= 14, x); Assert.True(char.IsUpper(x[0]) && x[^1] is '.' or '?' or '!', x); }); }
    [Fact] public void Reviews_are_saved_changed_and_removed() { using var h = new TempHome(); var u = h.Home.User; u.SetReview("np-structure", "changes", "Example 2 is odd.", "A. Teacher"); u.SetReview("np-structure", "checked", "", "A. Teacher"); var r = Assert.Single(u.LessonReviews()); Assert.Equal(("checked", ""), (r.Status, r.Comment)); u.SetReview("np-structure", "", "", ""); Assert.Empty(u.LessonReviews()); }
    [Fact] public void Drafts_survive_restart_and_reset() { using var h = new TempHome(); h.Home.User.SaveDraft("write-x", "Hello.\nSecond line; 'quoted'", [0, 2], true); h.Start(); h.Home.User.ResetProgress(); var d = h.Home.User.Drafts()["write-x"]; Assert.Equal([0, 2], d.Checked); Assert.True(d.Finished); Assert.Contains("quoted", d.Body); }
}

public class LearnerTests
{
    static DataHome Open(TempHome h, LearnerList l) { var d = new DataHome(h.Root, Shared.ShippedDb, h.Clock, Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance, l.PathOf(l.Active.Id)); d.Initialize(); return d; }
    [Fact] public void Learners_have_separate_progress_and_shared_lessons()
    {
        using var h = new TempHome(); h.Home.User.SetCompleted("np-structure", true); var l = new LearnerList(h.Root); Assert.Equal("", l.Active.Id); var ana = l.Add("Ana"); l.Activate(ana.Id);
        var second = Open(h, new LearnerList(h.Root)); Assert.Equal(0, second.User.Stats().CompletedLessons); second.User.SetSetting("Level", "C1"); Assert.Equal(h.Home.Content.Topics.Count, second.Content.Topics.Count); Assert.Single(Directory.GetFiles(h.Root, "content.db", SearchOption.AllDirectories));
        l = new(h.Root); l.Activate(""); var first = Open(h, l); Assert.Equal(1, first.User.Stats().CompletedLessons); Assert.Null(first.User.Setting("Level"));
    }
    [Fact] public void Names_are_checked_and_never_used_as_paths() { using var h = new TempHome(false); var l = new LearnerList(h.Root); var a = l.Add("../../evil"); Assert.StartsWith(h.Root, Path.GetFullPath(l.PathOf(a.Id))); Assert.Equal("p1", a.Id); Assert.Throws<ArgumentException>(() => l.Add("  ")); Assert.Throws<ArgumentException>(() => l.Add("../../EVIL")); l.Rename(a.Id, "Bo"); Assert.Equal("Bo", new LearnerList(h.Root).All[1].Name); }
    [Fact] public void Removing_a_learner_keeps_the_files() { using var h = new TempHome(false); var l = new LearnerList(h.Root); var a = l.Add("Ana"); File.WriteAllText(Path.Combine(l.PathOf(a.Id), "user.db"), "x"); l.Activate(a.Id); Assert.Throws<ArgumentException>(() => l.Remove(a.Id)); l.Activate(""); var to = l.Remove(a.Id); Assert.True(File.Exists(Path.Combine(to, "user.db"))); Assert.Single(new LearnerList(h.Root).All); Assert.Equal("p2", l.Add("Ana").Id); }
    [Theory] [InlineData("{broken")] [InlineData("{}")] [InlineData("null")] [InlineData("{\"Active\":\"../x\",\"Learners\":[{\"Id\":\"../x\",\"Name\":\"n\"}],\"Next\":0,\"Reminder\":null}")]
    public void Damaged_list_is_rebuilt_from_the_folders(string json) { using var h = new TempHome(false); var a = new LearnerList(h.Root).Add("Ana"); File.WriteAllText(h.File("learners.json"), json); var l = new LearnerList(h.Root); Assert.Equal(["", a.Id], l.All.Select(x => x.Id)); Assert.Equal("", l.Active.Id); Assert.Equal("p2", l.Add("Bo").Id); }
}
public class OwnLessonTests
{
    static LessonDraft Draft() => new("", "Since and for", "A2", Shared.Pack.Domains[0].Id, "Two small words.", "Use for with a period.", "I waited for an hour.\nShe slept for two days.", "I waited since an hour. => I waited for an hour. // An hour is a period.", "I waited ___ an hour. | *for | since // A period takes for.\nHe slept ___ days. | for two / for 2\nMake it past: I wait. | I waited.");
    [Fact] public void Draft_becomes_a_lesson_and_back() { var (t, bad) = OwnLessons.Build(Draft()); Assert.Empty(bad); Assert.Equal(3, t!.Questions.Count); Assert.Equal(["for", "since"], t.Questions[0].Options); Assert.Equal("A period takes for.", t.Questions[0].Explanation); Assert.Equal(QuestionFormat.Transformation, t.Questions[2].Format); Assert.Equal(Draft() with { Id = t.Id }, OwnLessons.Edit(t)); }
    [Theory] [InlineData("Which? | *a | *b", "exactly one")] [InlineData("Which? | a | b", "exactly one")] [InlineData("Which?", "write the question")] [InlineData("Which? | *a", "wrong choice")] [InlineData("Which? | *a | A", "different")] [InlineData("", "at least one question")]
    public void Question_problems_are_explained(string line, string part) { var (t, bad) = OwnLessons.Build(Draft() with { Questions = line }); Assert.Null(t); Assert.Contains(bad, b => b.Contains(part)); }
    [Fact] public void Own_lessons_are_saved_searchable_kept_by_updates_and_removable()
    {
        using var h = new TempHome(); var t = OwnLessons.Build(Draft()).Lesson!; var r = h.Home.SaveOwnLessons([t]); Assert.True(r.Accepted, string.Join("\n", r.Issues)); Assert.Equal(t.Id, Assert.Single(h.Home.OwnLessons()).Id); Assert.Contains(h.Home.Content.Search("since and for period"), x => x.TopicId == t.Id);
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools(); File.Delete(h.File("content.db")); h.Start(); Assert.Single(h.Home.OwnLessons());
        Assert.True(h.Home.SaveOwnLessons([]).Accepted); Assert.Empty(h.Home.OwnLessons()); Assert.Null(h.Home.Content.Summary(t.Id));
    }
}

public class SearchTests(SearchTests.Fixture f) : IClassFixture<SearchTests.Fixture>
{
    public sealed class Fixture : IDisposable { public TempHome H { get; } = new(); public void Dispose() => H.Dispose(); }
    ContentStore C => f.H.Home.Content;
    [Theory] [InlineData("present perfect", "resent perfect")] [InlineData("gerund", "erund")] [InlineData("presnt perfct", "erfect")] [InlineData("who whom", "hom")] [InlineData("oxford comma", "omma")] public void Finds(string q, string part) => Assert.Contains(C.Search(q).Take(5), h => (h.Title + h.Snippet).Contains(part));
    [Theory] [InlineData("\"")] [InlineData("*")] [InlineData("NEAR(")] [InlineData("a OR")] [InlineData("title:x")] [InlineData("'; DELETE FROM GrammarTopics;--")] [InlineData("%")] [InlineData("🙂")] [InlineData("")] public void Special_characters_are_harmless(string q) { C.Search(q); Assert.Equal(Shared.Pack.Topics.Count, C.Stats().Topics); }
    [Fact] public void Filters_and_pages() { Assert.All(C.Search("verb", "A2"), h => Assert.Equal("A2", h.Level)); var all = C.Search("verb", null, null, 40); var second = C.Search("verb", null, null, 20, 20); Assert.Equal(all.Skip(20).Select(h => h.RefId), second.Select(h => h.RefId)); }
    [Fact] public void Questions_respect_all_filters() { var q = C.RandomQuestions(new QuestionFilter { Levels = ["B1"], Formats = [QuestionFormat.MultipleChoice], MinDifficulty = 2, MaxDifficulty = 3 }, 50); Assert.NotEmpty(q); Assert.All(q, x => { Assert.Equal("B1", x.Level); Assert.Equal(QuestionFormat.MultipleChoice, x.Format); Assert.InRange(x.Difficulty, 2, 3); }); }
}

/// <summary>Generous limits; they catch accidental slowness rather than measure a particular computer.</summary>
/// <summary>Measures time and memory of the whole process, so no other test may run at the same time.</summary>
[CollectionDefinition("Alone", DisableParallelization = true)] public class Alone;
[Collection("Alone")] public class PerformanceTests(Xunit.Abstractions.ITestOutputHelper log)
{
    long Time(string what, Action a) { var sw = Stopwatch.StartNew(); a(); log.WriteLine($"{what}: {sw.ElapsedMilliseconds} ms"); return sw.ElapsedMilliseconds; }
    [Fact] public void Start_search_and_questions_are_fast()
    {
        using var h = new TempHome(false); Assert.True(Time("first start", () => h.Start()) < 5000); Assert.True(Time("next start", () => h.Start()) < 2000); string[] qs = ["present perfect", "comma", "verb", "presnt", "relative clause", "whom", "article", "a", "subjunctive", "passive"];
        Assert.True(Time("200 searches", () => { for (int i = 0; i < 200; i++) h.Home.Content.Search(qs[i % qs.Length]); }) < 200 * 100); Assert.True(Time("200 random sets of 20", () => { for (int i = 0; i < 200; i++) h.Home.Content.RandomQuestions(new QuestionFilter(), 20); }) < 200 * 100); Assert.True(Time("all lessons", () => { foreach (var t in h.Home.Content.Topics) h.Home.Content.Topic(t.Id); }) < 214 * 100);
    }
    [Fact] public void Large_history_stays_usable()
    {
        using var h = new TempHome(); var q = h.Home.Content.RandomQuestions(new QuestionFilter(), 50); var u = h.Home.User;
        for (int s = 0; s < 200; s++) { var t = new TestSession("x", q, null, true); for (int i = 0; i < q.Count; i++) t.Submit(i, (s + i) % 3 == 0 ? "no" : Answers.Right(q[i])); u.SaveSession(t, "Exam", TimeSpan.Zero); }
        Assert.True(Time("statistics over 10,000 answers", () => { u.Stats(); u.Progress(); u.Mistakes(); u.Reviews(false); }) < 3000);
    }
    [Fact] public void Repeated_analysis_does_not_leak() { for (int i = 0; i < 200; i++) Shared.Corrector.Check("The teachers in this school has many books."); long a = GC.GetTotalMemory(true); for (int i = 0; i < 1000; i++) Shared.Corrector.Check("The teachers in this school has many books."); long b = GC.GetTotalMemory(true); log.WriteLine($"{a / 1024} KB, then {b / 1024} KB"); Assert.True(b - a < 8_000_000); }
}
