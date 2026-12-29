using GrammarMaster.Engine.Nlp;
namespace GrammarMaster.Tests;

public class MorphologyTests
{
    [Theory] [InlineData("stop", "stopped")] [InlineData("visit", "visited")] [InlineData("try", "tried")] [InlineData("play", "played")] [InlineData("prefer", "preferred")] [InlineData("go", "went")] [InlineData("fix", "fixed")] [InlineData("travel", "traveled")]
    public void Past(string v, string e) => Assert.Equal(e, Morphology.Past(v));
    [Theory] [InlineData("make", "making")] [InlineData("run", "running")] [InlineData("lie", "lying")] [InlineData("see", "seeing")] [InlineData("open", "opening")] [InlineData("begin", "beginning")]
    public void Ing(string v, string e) => Assert.Equal(e, Morphology.Ing(v));
    [Theory] [InlineData("watch", "watches")] [InlineData("carry", "carries")] [InlineData("say", "says")] [InlineData("have", "has")] public void Third(string v, string e) => Assert.Equal(e, Morphology.ThirdPerson(v));
    [Theory] [InlineData("box", "boxes")] [InlineData("child", "children")] [InlineData("city", "cities")] [InlineData("knife", "knives")] [InlineData("day", "days")] [InlineData("photo", "photos")] public void Plural(string n, string e) => Assert.Equal(e, Morphology.Plural(n));
    [Theory] [InlineData("hour", true)] [InlineData("university", false)] [InlineData("apple", true)] [InlineData("one", false)] [InlineData("honest", true)] [InlineData("European", false)] [InlineData("house", false)] public void Vowel_sound(string w, bool e) => Assert.Equal(e, Morphology.StartsWithVowelSound(w));
    [Fact] public void Irregular_lemmas_round_trip() => Assert.All(Morphology.Irregular.Values.Where(v => v.Base is not ("lie" or "find" or "found" or "see" or "saw" or "fall" or "fell" or "bind" or "grind" or "leave" or "wind" or "lay" or "bear" or "wake" or "tread" or "cost")), v => Assert.True(Morphology.VerbLemma(v.Past[0]) == v.Base || Morphology.VerbLemma(v.Past[0]) == v.Past[0] && Morphology.IsVerbBase(v.Past[0]), $"{v.Past[0]} -> {Morphology.VerbLemma(v.Past[0])}"));
}

public class GeneratorTests
{
    [Fact] public void Every_template_over_many_seeds_is_valid_and_answerable()
    {
        var topics = Shared.Pack.Topics.ToDictionary(t => t.Id); var bad = new List<string>();
        for (int t = 0; t < QuestionGenerator.TemplateCount; t++) for (int s = 0; s < 200; s++)
        {
            var q = QuestionGenerator.Create(t, s); void B(string m) => bad.Add($"template {t} seed {s}: {m} [{q.Prompt}]");
            foreach (var i in PackValidator.ValidateQuestion(q).Where(i => i.IsError)) B(i.Message); if (!topics.TryGetValue(q.TopicId, out var tp)) B("unknown topic " + q.TopicId); else { if (tp.Level != q.Level) B("level"); if (!tp.Rules.Any(r => r.Id == q.RuleId)) B("rule " + q.RuleId); }
            if (!Grader.Grade(q, Answers.Right(q)).Correct) B("key rejected"); if (q.IsChoice) foreach (var o in q.Options.Where(o => o != q.Answers[0])) if (Grader.Grade(q, o).Correct) B("two keys"); if (q.Options.Distinct().Count() != q.Options.Count) B("repeated option");
        }
        Assert.True(bad.Count == 0, string.Join("\n", bad.Take(10)));
    }
    [Fact] public void Same_seed_gives_the_same_question() => Assert.Equal(System.Text.Json.JsonSerializer.Serialize(QuestionGenerator.Generate(20, 5)), System.Text.Json.JsonSerializer.Serialize(QuestionGenerator.Generate(20, 5)));
    [Fact] public void Generated_sets_do_not_repeat_and_respect_the_filter() { var q = QuestionGenerator.Generate(60, 9, x => x.Level == "A2"); Assert.All(q, x => Assert.Equal("A2", x.Level)); Assert.Equal(q.Count, q.Select(x => x.Prompt + string.Join("|", x.Options)).Distinct().Count()); }
}

public class NlpTests
{
    [Theory] [InlineData("Dogs bark.", "Simple", "Declarative")] [InlineData("I called, but nobody answered.", "Compound", "Declarative")] [InlineData("Because it was late, we went home.", "Complex", "Declarative")] [InlineData("Where do you live?", "Simple", "Interrogative")] [InlineData("Close the door.", "Simple", "Imperative")]
    public void Structure_and_purpose(string s, string structure, string purpose) { var a = Assert.Single(new SentenceAnalyzer(Shared.Nlp).Analyze(s)); Assert.StartsWith(structure, a.Structure); Assert.StartsWith(purpose, a.Purpose); }
    [Fact] public void Passive_and_relative_clause_are_found() { var a = new SentenceAnalyzer(Shared.Nlp).Analyze("The book that you lent me was written by a friend of mine.")[0]; Assert.Contains(a.Clauses, c => c.Voice == "Passive" && c.Subject!.StartsWith("The book")); Assert.Contains(a.Clauses, c => c.Kind.Contains("relative")); }
    [Theory] [InlineData("")] [InlineData("   ")] [InlineData("???")] [InlineData("🙂🙂")] [InlineData("你好，世界")] [InlineData("\0\0")] [InlineData("a")] [InlineData("(((((")] public void Odd_input_does_not_crash(string s) { new SentenceAnalyzer(Shared.Nlp).Analyze(s); Shared.Corrector.Check(s); }
    [Fact] public void Random_input_does_not_crash() { var r = new Random(4); const string cs = "abcdefg hij 'k.,;:!?\"()-—’0123\n\té🙂"; for (int i = 0; i < 300; i++) { var s = string.Concat(Enumerable.Range(0, r.Next(1, 120)).Select(_ => cs[r.Next(cs.Length)])); new SentenceAnalyzer(Shared.Nlp).Analyze(s); var c = Shared.Corrector.Check(s); Assert.All(c.Issues, x => Assert.InRange(x.Start + x.Length, 0, s.Length)); } }
    [Fact] public void Word_offsets_match_the_text() { const string t = "“Well,” she said, “I can’t go.” We left at 5 p.m. on Friday."; Assert.All(Shared.Nlp.Analyze(t).SelectMany(s => s.Words), w => Assert.Equal(w.Text, t.Substring(w.Token.Start, w.Token.Length))); }
    [Fact] public void Very_long_text_finishes() { var t = string.Join(' ', Enumerable.Repeat("The committee that met on Tuesday has decided to postpone the vote.", 400)); var sw = System.Diagnostics.Stopwatch.StartNew(); Shared.Corrector.Check(t); Assert.True(sw.Elapsed < TimeSpan.FromSeconds(20), sw.Elapsed.ToString()); }
}

public class CorrectorTests
{
    [Theory]
    [InlineData("The car costs twenty thousands dollars.", "The car costs twenty thousand dollars.")] [InlineData("I slept during eight hours.", "I slept for eight hours.")] [InlineData("I must finish this until Friday.", "I must finish this by Friday.")] [InlineData("When I arrived, she can to swim.", "When I arrived, she can swim.")]
    [InlineData("I would appreciate if you could help.", "I would appreciate it if you could help.")] [InlineData("I'll call you when I will get home.", "I'll call you when I get home.")] [InlineData("One of my friends live in Paris.", "One of my friends lives in Paris.")] [InlineData("We apologize the delay.", "We apologize for the delay.")]
    [InlineData("I am living here since 2012.", "I have been living here since 2012.")] [InlineData("What means this word?", "What does this word mean?")] [InlineData("Would you like go with us?", "Would you like to go with us?")] [InlineData("The problem was dealt quickly.", "The problem was dealt with quickly.")]
    public void Common_patterns_are_fixed(string bad, string good) => Assert.Equal(good, Shared.Corrector.Check(bad).Corrected);
    [Theory]
    [InlineData("We offer a 5% discount.")] [InlineData("It being a cold day, we lit the fire.")] [InlineData("We are doing everything we can to help.")] [InlineData("Do you know when he will arrive?")] [InlineData("This is what we believe is the best plan.")] [InlineData("I was told that the shop was closed.")] [InlineData("It is a two-day course.")]
    [InlineData("He is afraid that it may rain.")] [InlineData("Which of these two songs is better?")] [InlineData("She has a red car and a small house.")] [InlineData("I don't have some of the books that you need.")] [InlineData("They are looking forward, not back.")] [InlineData("I didn't go because he was too busy.")]
    public void Similar_correct_sentences_stay_untouched(string good) => Assert.DoesNotContain(Shared.Corrector.Check(good).Issues, i => i.Kind == IssueKind.Error);
    [Fact] public void Pattern_table_links_to_real_lessons() { var ids = Shared.Pack.Topics.Select(t => t.Id).ToHashSet(); Assert.All(Patterns.Topics, t => Assert.Contains(t, ids)); }
    [Fact] public void Most_curriculum_mistakes_are_found() { var bad = GrammarMaster.Content.CorrectorCorpus.Bad(Shared.Pack).ToList(); int found = bad.Count(b => Shared.Corrector.Check(b.Wrong).Issues.Any(i => i.Kind != IssueKind.Style)); Assert.True(found >= 0.7 * bad.Count, $"{found} of {bad.Count}"); }
    [Theory]
    [InlineData("She don't like coffee.", "She doesn't like coffee.")] [InlineData("He go to school every day.", "He goes to school every day.")] [InlineData("I am agree with you.", "I agree with you.")] [InlineData("She is a honest person.", "She is an honest person.")] [InlineData("Many informations is wrong.", "Much information is wrong.")] [InlineData("I have seen him yesterday.", "I saw him yesterday.")]
    public void Fixes(string bad, string good) => Assert.Equal(good, Shared.Corrector.Check(bad).Corrected);
    [Fact] public void Correct_curriculum_sentences_are_left_alone() { var good = GrammarMaster.Content.CorrectorCorpus.Good(Shared.Pack).ToList(); var hit = good.Where(g => Shared.Corrector.Check(g).Issues.Any(i => i.Kind == IssueKind.Error)).ToList(); Assert.True(good.Count > 1500); Assert.True(hit.Count <= 3, string.Join("\n", hit)); }
    [Fact] public void Corrections_are_stable_when_repeated() => Assert.All(new[] { "She don't know nothing about it.", "He go to school every days.", "Its a informations problem, i think." }, s => { var once = Shared.Corrector.Check(s).Corrected; Assert.Equal(once, Shared.Corrector.Check(once).Corrected); });
    [Fact] public void Style_advice_never_changes_the_text() { var r = Shared.Corrector.Check("There are less cars today."); Assert.Contains(r.Issues, i => i.Kind == IssueKind.Style); Assert.Equal(r.Original, r.Corrected); }
    [Fact] public void Every_rule_links_to_a_real_lesson() { var ids = Shared.Pack.Topics.Select(t => t.Id).ToHashSet(); var used = GrammarMaster.Content.CorrectorCorpus.Bad(Shared.Pack).SelectMany(b => Shared.Corrector.Check(b.Wrong).Issues).Select(i => i.TopicId).Distinct().ToList(); Assert.True(used.Count > 40); Assert.All(used, u => Assert.Contains(u, ids)); }
}

public class OfflineTests
{
    [Theory] [InlineData("http://example.com")] [InlineData("http://192.168.1.4:11434")] [InlineData("https://127.0.0.1")] [InlineData("http://127.0.0.1@example.com")] [InlineData("file:///etc/passwd")] [InlineData("nonsense")] [InlineData("http://127.0.0.1.example.com")]
    public void Local_model_refuses_everything_but_this_computer(string a) => Assert.Throws<ArgumentException>(() => new LocalModel(a));
    [Theory] [InlineData("http://127.0.0.1:11434")] [InlineData("http://[::1]:11434")] public void Local_model_accepts_loopback(string a) { using var m = new LocalModel(a); }
    [Fact] public async Task Absent_model_is_reported_as_absent() { using var m = new LocalModel("http://127.0.0.1:9"); var s = await m.CheckAsync(); Assert.False(s.Available); Assert.Contains("not running", s.Message); }
    [Fact] public async Task Present_model_is_used_only_through_its_api()
    {
        using var l = new System.Net.HttpListener(); int port = Random.Shared.Next(20000, 60000); l.Prefixes.Add($"http://127.0.0.1:{port}/"); l.Start();
        var serve = Task.Run(async () => { foreach (var body in new[] { "{\"models\":[{\"name\":\"tiny\"}]}", "{\"response\":\"Fine.\"}" }) { var c = await l.GetContextAsync(); c.Response.ContentType = "application/json"; await c.Response.OutputStream.WriteAsync(System.Text.Encoding.UTF8.GetBytes(body)); c.Response.Close(); } });
        using var m = new LocalModel($"http://127.0.0.1:{port}"); Assert.True((await m.CheckAsync()).Available); Assert.Equal("Fine.", await m.ExplainAsync("tiny", "Hi.")); await serve;
    }
    /// <summary>The local model bridge must be the only code that can open a connection.</summary>
    [Fact] public void No_other_source_file_uses_the_network() { var bad = Directory.GetFiles(Path.Combine(Shared.Root, "src"), "*.cs", SearchOption.AllDirectories).Where(f => !f.Contains("obj") && !f.EndsWith("LocalModel.cs")).Where(f => System.Text.RegularExpressions.Regex.IsMatch(File.ReadAllText(f), @"HttpClient|WebRequest|Sockets|WebClient|\bDns\b|TcpClient")).ToList(); Assert.Empty(bad); }
}
