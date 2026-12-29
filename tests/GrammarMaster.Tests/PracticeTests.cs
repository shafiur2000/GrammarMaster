using GrammarMaster.Core;
using GrammarMaster.Data;
using GrammarMaster.Engine;
using Microsoft.Data.Sqlite;
namespace GrammarMaster.Tests;

public class UnfinishedTestTests
{
    static SavedTest Make(TempHome h, string title = "Set", int n = 4, double? limit = null) { var q = h.Home.Content.RandomQuestions(new QuestionFilter { Levels = ["A1"] }, n); return new(title, "Practice", false, limit, 65, 1, q, [.. q.Select((x, i) => new SavedAnswer(i == 0 ? "é “quote” '); DROP" : null, i == 0, i == 0, i == 0 ? [2, 0, 1] : null))]); }
    [Fact] public void A_test_that_was_left_comes_back_complete()
    {
        using var h = new TempHome(); var u = h.Home.User; var t = Make(h, limit: 600); long id = u.SaveUnfinished(0, t); h.Start(); u = h.Home.User; var row = Assert.Single(u.Unfinished()); Assert.Equal((id, 1, 4, 535), (row.Id, row.Answered, row.QuestionCount, row.SecondsLeft!.Value));
        var back = u.Unfinished(id)!; Assert.Equal(t.Answers[0].Response, back.Answers[0].Response); Assert.Equal([2, 0, 1], back.Answers[0].Order!); Assert.True(back.Answers[0].Checked && back.Answers[0].Overridden); Assert.Equal((1, 65d, "Practice"), (back.Index, back.ElapsedSeconds, back.Kind));
        Assert.All(t.Questions.Zip(back.Questions), p => { Assert.Equal(p.First.Id, p.Second.Id); Assert.Equal(p.First.Answers, p.Second.Answers); Assert.Equal(p.First.Options, p.Second.Options); Assert.Equal(p.First.Format, p.Second.Format); Assert.Equal(p.First.Explanation, p.Second.Explanation); Assert.Equal(p.First.Points, p.Second.Points); });
    }
    [Fact] public void Saving_again_replaces_the_entry_and_finishing_removes_it() { using var h = new TempHome(); var u = h.Home.User; long id = u.SaveUnfinished(0, Make(h)); Assert.Equal(id, u.SaveUnfinished(id, Make(h))); Assert.Equal("Set", Assert.Single(u.Unfinished()).Title); u.SaveSession(h.Take("np-structure", true), "Practice", TimeSpan.Zero, id); Assert.Empty(u.Unfinished()); Assert.Null(u.Unfinished(id)); Assert.True(u.SaveUnfinished(id, Make(h)) > 0); Assert.Single(u.Unfinished()); }
    [Fact] public void Only_the_latest_are_kept() { using var h = new TempHome(); var u = h.Home.User; for (int i = 0; i < 14; i++) { u.SaveUnfinished(0, Make(h, "Set " + i, 1)); h.Clock.Advance(TimeSpan.FromMinutes(1)); } var all = u.Unfinished(); Assert.Equal(UserStore.KeepUnfinished, all.Count); Assert.Equal(("Set 13", "Set 4"), (all[0].Title, all[^1].Title)); }
    [Theory] [InlineData("")] [InlineData("{")] [InlineData("null")] [InlineData("[]")] [InlineData("{}")] [InlineData("{\"index\":0,\"answers\":[null]}")] [InlineData("{\"title\":\"x\",\"kind\":\"Exam\",\"questions\":[],\"answers\":[]}")] [InlineData("{\"title\":\"x\",\"kind\":\"Exam\",\"questions\":[null],\"answers\":[null]}")]
    public void A_damaged_entry_is_not_opened(string body) { using var h = new TempHome(); var u = h.Home.User; long id = u.SaveUnfinished(0, Make(h)); foreach (var col in new[] { "State", "Body" }) { using (var c = u.Database.Open()) c.Exec($"UPDATE UnfinishedTests SET {col}=$b", ("$b", body)); Assert.Null(u.Unfinished(id)); } Assert.Single(u.Unfinished()); u.DeleteUnfinished(id); Assert.Empty(u.Unfinished()); }
    [Fact] public void Reset_removes_them_and_backups_contain_them() { using var h = new TempHome(); var u = h.Home.User; u.SaveUnfinished(0, Make(h)); u.RateCard("term-noun", CardRating.Easy); string f = h.File("b.gmbackup"); h.Home.BackupTo(f); u.ResetProgress(); Assert.Empty(u.Unfinished()); Assert.Empty(u.Cards()); h.Home.Restore(f); Assert.Single(h.Home.User.Unfinished()); Assert.Single(h.Home.User.Cards()); }
    [Fact] public void Data_of_version_1_2_is_kept_when_the_new_tables_are_added()
    {
        using var h = new TempHome(false); var db = new Database(h.File("user.db"), "user"); db.Migrate(3); var old = new UserStore(db, h.Clock); old.SaveNote(new Note(0, null, "Old note", "b", true, default)); old.SetCompleted("np-structure", true); old.SetSetting("Level", "B2"); old.SaveDraft("t", "draft", [1], false); old.AddStudyTime(60);
        using (var c = db.Open()) c.Exec("INSERT INTO TestSessions(Title,Kind,FinishedUtc,QuestionCount,Score,MaxScore,DurationSeconds) VALUES('Old','Exam','2026-01-02T03:04:05.0000000Z',1,1,1,9)"); SqliteConnection.ClearAllPools();
        h.Start(); var u = h.Home.User; Assert.Equal(4, u.Database.CurrentVersion()); Assert.Equal("Old note", Assert.Single(u.Notes()).Title); Assert.True(u.Progress()["np-structure"].Completed); Assert.Equal("B2", u.Setting("Level")); Assert.Equal("draft", u.Drafts()["t"].Body); Assert.Equal("Old", Assert.Single(u.Sessions()).Title); Assert.Equal(60, u.Stats().StudySeconds); Assert.Single(u.Reviews(false)); Assert.Empty(u.Unfinished()); Assert.Empty(u.Cards()); Assert.Contains(h.Home.Backups(), b => b.Contains("before-upgrade"));
    }
}

public class LargeHistoryTests(Xunit.Abstractions.ITestOutputHelper output)
{
    /// <summary>About ten years of daily study.</summary>
    [Fact] public void The_home_page_data_stays_fast_with_a_very_long_history()
    {
        using var h = new TempHome(); var u = h.Home.User; var qs = h.Home.Content.RandomQuestions(new QuestionFilter(), 1000); using (var c = u.Database.Open()) using (var tx = c.BeginTransaction())
        {
            for (int s = 1; s <= 4000; s++) c.Exec("INSERT INTO TestSessions(Id,Title,Kind,FinishedUtc,QuestionCount,Score,MaxScore,DurationSeconds) VALUES($i,'T','Practice','2026-01-02T03:04:05.0000000Z',15,10,15,300)", ("$i", s));
            for (int i = 0; i < 60000; i++) { var q = qs[i % 1000]; c.Exec("INSERT INTO UserAttempts(SessionId,QuestionId,TopicId,Level,Correct,Response,Question,AnsweredUtc) VALUES($s,$q,$t,$l,$c,'x',$j,'2026-01-02T03:04:05.0000000Z')", ("$s", i / 15 + 1), ("$q", q.Id), ("$t", q.TopicId), ("$l", q.Level), ("$c", i % 3 == 0 ? 0 : 1), ("$j", System.Text.Json.JsonSerializer.Serialize(q, PackJson.Options))); }
            tx.Commit();
        }
        var w = System.Diagnostics.Stopwatch.StartNew(); Assert.Equal(60000, u.Stats().Attempts); Assert.NotEmpty(u.Progress()); Assert.Equal(15, u.Mistakes(15).Count); u.Reviews(true); u.Unfinished(); u.Cards(); Assert.True(w.ElapsedMilliseconds < 3000, $"{w.ElapsedMilliseconds} ms");
    }
    [Fact] public void Saving_after_every_answer_is_quick_and_does_not_fill_the_disk()
    {
        using var h = new TempHome(); var u = h.Home.User; var q = h.Home.Content.RandomQuestions(new QuestionFilter(), 50); long id = 0;
        // A wait of less than a tenth of a second is not noticed; busy test machines are slower than the learner's computer.
        double Each(int n) { var w = System.Diagnostics.Stopwatch.StartNew(); for (int i = 0; i < n; i++) id = u.SaveUnfinished(id, new("T", "Exam", true, 3000, i, i % 50, q, [.. q.Select((x, k) => new SavedAnswer(k <= i % 50 ? "answer " + i : null, false, false))])); return w.Elapsed.TotalMilliseconds / n; }
        Each(1); double alone = Each(50), open; using (u.KeepOpen()) open = Each(400); output.WriteLine($"One save: {alone:0.0} ms alone, {open:0.0} ms while the file is kept open"); Assert.True(open < 100 && open < alone * 1.5, $"{alone:0.0} ms alone, {open:0.0} ms while the file is kept open");
        Assert.Equal(id, Assert.Single(u.Unfinished()).Id); Assert.False(File.Exists(h.File("user.db-wal")), "the journal stays"); Assert.True(new FileInfo(h.File("user.db")).Length < 3_000_000, $"{new FileInfo(h.File("user.db")).Length} bytes");
    }
    [Fact] public void A_backup_can_be_made_and_restored_while_the_file_is_kept_open()
    {
        using var h = new TempHome(); var u = h.Home.User; var q = h.Home.Content.RandomQuestions(new QuestionFilter(), 3); SavedTest T(string t) => new(t, "Practice", false, null, 1, 0, q, [.. q.Select(_ => new SavedAnswer("a", false, false))]);
        using (u.KeepOpen()) { long id = u.SaveUnfinished(0, T("First")); var f = h.Home.Backup("test"); u.DeleteUnfinished(id); u.SaveUnfinished(0, T("Second")); h.Home.Restore(f); Assert.Equal("First", Assert.Single(u.Unfinished()).Title); } Assert.Empty(h.Home.UserDb.CheckIntegrity());
    }
}

public class PracticePlanTests
{
    static string[] T(string p, int n) => [.. Enumerable.Range(1, n).Select(i => p + i)];
    static int N(List<PracticePart> p, PracticeReason r) => p.Where(x => x.Reason == r).Sum(x => x.Count);
    [Fact] public void Every_need_gets_its_share() { var p = PracticePlan.Make(T("d", 9), 30, T("w", 9), T("n", 9)); Assert.Equal((6, 4, 3, 2), (N(p, PracticeReason.Due), N(p, PracticeReason.Mistake), N(p, PracticeReason.Weak), N(p, PracticeReason.New))); Assert.Equal("d1", p[0].TopicId); Assert.Equal("15 questions chosen for you: 6 from topics due for review, 4 that you missed before, 3 from weak topics, and 2 from new topics.", PracticePlan.Describe(p)); }
    [Fact] public void A_new_learner_gets_new_topics() { var p = PracticePlan.Make([], 0, [], T("n", 40)); Assert.Equal(15, N(p, PracticeReason.New)); Assert.Equal(8, p.Count); Assert.Equal("15 questions chosen for you: 15 from new topics.", PracticePlan.Describe(p)); }
    [Fact] public void Nothing_to_practice_gives_an_empty_plan() { Assert.Empty(PracticePlan.Make([], 0, [], [])); Assert.Equal("", PracticePlan.Describe([])); }
    [Fact] public void Any_mix_stays_within_the_size_and_uses_no_topic_twice()
    {
        var r = new Random(7); for (int i = 0; i < 3000; i++)
        {
            var due = T("t", r.Next(8)); var weak = T("t", r.Next(12)); var fresh = T("t", r.Next(30)); int miss = r.Next(20), size = r.Next(1, 40); var p = PracticePlan.Make(due, miss, weak, fresh, size); int topics = due.Union(weak).Union(fresh).Count();
            Assert.True(p.Sum(x => x.Count) <= size); Assert.All(p, x => Assert.True(x.Count > 0)); Assert.True(N(p, PracticeReason.Mistake) <= miss); var ids = p.Where(x => x.TopicId is not null).Select(x => x.TopicId).ToList(); Assert.Equal(ids.Count, ids.Distinct().Count()); if (miss >= size || topics * 2 >= size) Assert.Equal(size, p.Sum(x => x.Count));
        }
    }
}

public class CardTests
{
    static readonly DateTime Now = new(2026, 5, 1, 8, 0, 0, DateTimeKind.Utc);
    [Fact] public void A_round_starts_with_the_longest_overdue_card_and_adds_a_few_new_ones()
    {
        string[] deck = [.. Enumerable.Range(1, 50).Select(i => "c" + i)]; ReviewState S(string c, int days) => new(c, 2.5, 1, 1, 0, Now.AddDays(days)); Assert.Equal(CardDeck.NewPerRound, CardDeck.Round(deck, new Dictionary<string, ReviewState>(), Now).Count);
        var some = new Dictionary<string, ReviewState> { ["c5"] = S("c5", -1), ["c9"] = S("c9", -4), ["c1"] = S("c1", 2), ["gone"] = S("gone", -9) }; var r = CardDeck.Round(deck, some, Now); Assert.Equal(["c9", "c5", "c2"], r.Take(3)); Assert.Equal(12, r.Count); Assert.DoesNotContain("c1", r); Assert.DoesNotContain("gone", r);
        Assert.Equal(CardDeck.RoundSize, CardDeck.Round(deck, deck.ToDictionary(c => c, c => S(c, -1)), Now).Count); Assert.Empty(CardDeck.Round(deck, deck.ToDictionary(c => c, c => S(c, 1)), Now));
    }
    [Fact] public void Known_cards_come_back_later_and_forgotten_cards_soon()
    {
        using var h = new TempHome(); var u = h.Home.User; var days = new List<int>(); for (int i = 0; i < 5; i++) { var s = u.RateCard("a", CardRating.Easy); days.Add(s.IntervalDays); h.Clock.Advance(TimeSpan.FromDays(s.IntervalDays + 0.1)); }
        Assert.Equal(days.Order(), days); Assert.True(days[^1] > 20, string.Join(",", days)); var f = u.RateCard("a", CardRating.Forgot); Assert.Equal((1, 0, 1), (f.IntervalDays, f.Repetitions, f.Lapses)); Assert.Equal(f, u.RateCard("a", CardRating.Easy)); Assert.Equal(f, u.Cards()["a"]);
        Assert.True(u.RateCard("b", CardRating.Hard).Ease < u.RateCard("c", CardRating.Easy).Ease);
    }
}

public class ConjugatorTests
{
    static string All(string verb, string tense, string subject, bool shortForms = false) { var v = Conjugator.Find(verb)!; var t = Conjugator.Tenses.First(x => x.Name == tense); return string.Join(" | ", "+-?".Select(k => Conjugator.Build(v, t, subject, k, shortForms))); }
    [Theory]
    [InlineData("go", "Present simple", "she", "She goes | She does not go | Does she go?")] [InlineData("went", "Past simple", "they", "They went | They did not go | Did they go?")] [InlineData("be", "Present simple", "I", "I am | I am not | Am I?")] [InlineData("was", "Past simple", "you", "You were | You were not | Were you?")]
    [InlineData("have", "Present simple", "he", "He has | He does not have | Does he have?")] [InlineData("have", "Present perfect", "he", "He has had | He has not had | Has he had?")] [InlineData("do", "Present simple", "it", "It does | It does not do | Does it do?")] [InlineData("write", "Present perfect continuous", "she", "She has been writing | She has not been writing | Has she been writing?")]
    [InlineData("study", "Future perfect continuous", "we", "We will have been studying | We will not have been studying | Will we have been studying?")] [InlineData("stop", "Past continuous", "I", "I was stopping | I was not stopping | Was I stopping?")] [InlineData("give up", "Past perfect", "they", "They had given up | They had not given up | Had they given up?")] [InlineData("be", "Future with will", "it", "It will be | It will not be | Will it be?")] [InlineData("be", "Present continuous", "he", "He is being | He is not being | Is he being?")]
    public void Statement_negative_and_question(string verb, string tense, string subject, string expected) => Assert.Equal(expected, All(verb, tense, subject));
    [Theory]
    [InlineData("go", "Present simple", "she", "She goes | She doesn't go | Does she go?")] [InlineData("work", "Present continuous", "I", "I'm working | I'm not working | Am I working?")] [InlineData("see", "Present perfect", "they", "They've seen | They haven't seen | Have they seen?")] [InlineData("come", "Future with will", "he", "He'll come | He won't come | Will he come?")] [InlineData("leave", "Past perfect", "we", "We'd left | We hadn't left | Had we left?")] [InlineData("be", "Past simple", "they", "They were | They weren't | Were they?")]
    public void Short_forms(string verb, string tense, string subject, string expected) => Assert.Equal(expected, All(verb, tense, subject, true));
    [Theory]
    [InlineData("rewrote", "rewrite rewrites rewrote rewritten rewriting")] [InlineData("misheard", "mishear mishears misheard misheard mishearing")] [InlineData("undergo", "undergo undergoes underwent undergone undergoing")] [InlineData("To Travel", "travel travels traveled traveled traveling")] [InlineData("panicking", "panic panics panicked panicked panicking")] [InlineData("dying", "die dies died died dying")] [InlineData("visited", "visit visits visited visited visiting")] [InlineData("preferred", "prefer prefers preferred preferred preferring")] [InlineData("tries", "try tries tried tried trying")] [InlineData("lying", "lie lies lay lain lying")] [InlineData("agreed", "agree agrees agreed agreed agreeing")] [InlineData("return", "return returns returned returned returning")] [InlineData("relay", "relay relays relayed relayed relaying")] [InlineData("read", "read reads read read reading")] [InlineData("fixes", "fix fixes fixed fixed fixing")] [InlineData("played", "play plays played played playing")]
    public void Any_form_finds_the_principal_parts(string given, string expected) { var p = Conjugator.Find(given)!.Parts; Assert.Equal(expected, $"{p.Base} {p.ThirdPerson} {p.Past} {p.Participle} {p.Ing}"); }
    [Theory] [InlineData("")] [InlineData("   ")] [InlineData("123")] [InlineData("go!")] [InlineData("a b c d e f")] [InlineData("যাওয়া")] [InlineData("<b>go</b>")] [InlineData("x")] [InlineData("to")] public void Text_that_is_no_verb_is_refused(string s) => Assert.True(Conjugator.Find(s) is null or { Known: false });
    [Fact] public void Long_text_is_refused() => Assert.Null(Conjugator.Find(new string('a', 100000)));
    [Fact] public void Unknown_words_are_marked() { var v = Conjugator.Find("blorf")!; Assert.False(v.Known); Assert.Equal("blorfed", v.Parts.Past); Assert.True(Conjugator.Find("walk")!.Known); }
    [Fact] public void A_form_shared_by_two_verbs_names_the_other() { Assert.Contains("lie", Conjugator.Find("lay")!.AlsoFormOf); Assert.Contains("find", Conjugator.Find("found")!.AlsoFormOf); Assert.Empty(Conjugator.Find("go")!.AlsoFormOf); }
    [Fact] public void Modal_verbs_are_recognized() { Assert.True(Conjugator.IsModal("can")); Assert.True(Conjugator.IsModal("must go")); Assert.False(Conjugator.IsModal("cane")); }
    [Fact] public void Every_irregular_verb_is_found_from_its_own_base_and_builds_every_tense()
    {
        foreach (var i in Morphology.Irregular.Values)
        {
            var v = Conjugator.Find(i.Base)!; Assert.Equal((i.Base, i.Past[0], i.Participle[0]), (v.Parts.Base, v.Parts.Past, v.Parts.Participle)); Assert.True(v.Irregular && v.Known);
            foreach (var t in Conjugator.Tenses.Where(t => Conjugator.IsUsual(v, t))) foreach (var s in Conjugator.Subjects) foreach (var k in "+-?") foreach (var c in new[] { true, false }) { var x = Conjugator.Build(v, t, s, k, c); Assert.DoesNotContain("  ", x); Assert.True(char.IsUpper(x[0]), x); Assert.Equal(k == '?', x.EndsWith('?')); if (k == '-') Assert.True(x.Contains(" not") || x.Contains("n't"), x); }
        }
    }
    [Fact] public void Forms_of_common_verbs_lead_back_to_the_verb()
    {
        string[] verbs = ["accept", "add", "admit", "agree", "allow", "answer", "apply", "argue", "arrange", "ask", "believe", "call", "carry", "change", "clean", "close", "continue", "control", "copy", "cry", "dance", "decide", "deliver", "develop", "die", "discuss", "drop", "enjoy", "enter", "explain", "fix", "focus", "follow", "happen", "help", "hope", "hop", "hurry", "improve", "invite", "kiss", "laugh", "learn", "like", "listen", "live", "look", "love", "marry", "miss", "move", "need", "occur", "offer", "open", "order", "permit", "plan", "prefer", "press", "produce", "promise", "pull", "push", "rain", "reach", "receive", "refer", "regret", "remember", "reply", "rob", "save", "serve", "share", "shop", "ship", "smile", "start", "stay", "stop", "submit", "talk", "thank", "tie", "touch", "travel", "try", "turn", "use", "visit", "wait", "walk", "want", "wash", "watch", "wish", "work", "worry"];
        var bad = verbs.SelectMany(b => { var p = Conjugator.Find(b)!.Parts; return new[] { p.ThirdPerson, p.Past, p.Ing }.Select(f => (b, f, got: Conjugator.Find(f)!.Parts.Base)); }).Where(x => x.got != x.b).ToList(); Assert.True(bad.Count == 0, string.Join(", ", bad));
    }
    [Fact] public void Every_tense_has_a_lesson() => Assert.All(Conjugator.Tenses, t => Assert.Contains(Shared.Pack.Topics, x => x.Id == t.TopicId));
    /// <summary>The checker of the app must not find mistakes in the sentences that this tool teaches.</summary>
    [Fact] public void The_checker_accepts_the_sentences()
    {
        var bad = new List<string>(); foreach (var w in new[] { "go", "write", "study", "work", "eat", "sleep", "arrive", "listen" }) { var v = Conjugator.Find(w)!; foreach (var t in Conjugator.Tenses) foreach (var s in Conjugator.Subjects) foreach (var k in "+-?") { var x = Conjugator.Build(v, t, s, k); if (k != '?') x += "."; bad.AddRange(Shared.Corrector.Check(x).Issues.Where(i => i.Kind == IssueKind.Error).Select(i => $"{x} [{i.Code}]")); } }
        Assert.True(bad.Count == 0, string.Join("\n", bad.Take(20)));
    }
}
