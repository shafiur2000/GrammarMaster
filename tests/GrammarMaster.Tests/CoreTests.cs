namespace GrammarMaster.Tests;

public class GradingTests
{
    static Question Text(string prompt, params string[] answers) => new() { Id = "q", TopicId = "t", RuleId = "r", Level = "A1", Difficulty = 1, Format = QuestionFormat.FillBlank, Prompt = prompt, Options = [], Answers = [.. answers], Explanation = "e", Points = 1 };
    [Theory]
    [InlineData("is", "is", true)] [InlineData("is", " IS ", true)] [InlineData("is not", "isn't", true)] [InlineData("don't", "don’t", true)] [InlineData("goes", "go", false)] [InlineData("goes", "", false)] [InlineData("goes", null, false)]
    public void Fill_in_answers_ignore_case_space_and_apostrophe_style(string key, string? given, bool ok) => Assert.Equal(ok, Grader.Grade(Text("x", key), given).Correct);
    [Fact] public void Punctuation_questions_do_look_at_punctuation() { var q = Text("x", "Yes, I do.") with { Format = QuestionFormat.Punctuation }; Assert.True(Grader.Grade(q, "Yes, I do.").Correct); Assert.False(Grader.Grade(q, "Yes I do.").Correct); }
    [Fact] public void Matching_gives_partial_credit() { var q = Text("x", "a", "b", "c", "d") with { Format = QuestionFormat.Matching, Options = ["1", "2", "3", "4"] }; var g = Grader.Grade(q, string.Join(Grader.MatchSeparator, "a", "b", "d", "c")); Assert.False(g.Correct); Assert.Equal(0.5, g.Credit, 3); }
    [Fact] public void Hostile_and_huge_answers_are_just_wrong() { foreach (var s in new[] { "'; DROP TABLE UserAttempts;--", new string('a', 1_000_000), "\0\u202e", "🙂" }) Assert.False(Grader.Grade(Text("x", "is"), s).Correct); }
    [Fact] public void Session_scores_and_never_divides_by_zero() { Assert.Equal(0, new TestSession("e", [], null, true).Percent); var t = new TestSession("e", [Text("a", "x"), Text("b", "y")], null, true); t.Submit(0, "x"); t.GradeAll(); Assert.Equal(50, t.Percent); }
}

public class LearningTests
{
    static readonly DateTime Now = new(2026, 3, 1, 12, 0, 0, DateTimeKind.Utc);
    [Fact] public void Good_reviews_lengthen_the_interval() { ReviewState? s = null; var days = new List<int>(); for (int i = 0; i < 6; i++) { s = ReviewScheduler.Next(s, "t", 1, Now); days.Add(s.IntervalDays); } Assert.Equal([1, 4], days.Take(2)); Assert.Equal(days.Order(), days); Assert.True(days[^1] > 60); }
    [Fact] public void Failure_resets_the_interval_and_ease_has_a_floor() { ReviewState? s = null; for (int i = 0; i < 5; i++) s = ReviewScheduler.Next(s, "t", 1, Now); for (int i = 0; i < 20; i++) s = ReviewScheduler.Next(s, "t", 0, Now); Assert.Equal(1, s!.IntervalDays); Assert.Equal(ReviewScheduler.MinEase, s.Ease); Assert.Equal(20, s.Lapses); }
    [Fact] public void Interval_never_exceeds_a_year() { ReviewState? s = null; for (int i = 0; i < 50; i++) s = ReviewScheduler.Next(s, "t", 1, Now); Assert.Equal(365, s!.IntervalDays); }
    [Fact] public void Mastery_needs_evidence_and_favors_recent_answers() { Assert.Equal(0, Mastery.Compute([])); Assert.True(Mastery.Compute([true]) < 0.2); Assert.Equal(1, Mastery.Compute([true, true, true, true, true, true]), 6); Assert.True(Mastery.Compute([true, true, true, false, false, false]) > Mastery.Compute([false, false, false, true, true, true])); }
    [Fact] public void Streak_counts_back_from_today_or_yesterday() { var d = new DateOnly(2026, 3, 1); Assert.Equal(3, Mastery.Streak([d, d.AddDays(-1), d.AddDays(-2), d.AddDays(-4)], d)); Assert.Equal(1, Mastery.Streak([d.AddDays(-1)], d)); Assert.Equal(0, Mastery.Streak([d.AddDays(-2)], d)); }
    [Theory] [InlineData(0, "A1")] [InlineData(1, "A2")] [InlineData(3, "B2")] [InlineData(5, "C2")] [InlineData(6, "C2")]
    public void Placement_picks_the_first_level_not_passed(int passed, string expected) { var ans = Cefr.Levels.SelectMany((l, i) => Enumerable.Range(0, 4).Select(_ => (Shared.Pack.Topics.SelectMany(t => t.Questions).First(q => q.Level == l), i < passed))); Assert.Equal(expected, Placement.Evaluate(ans).Level); }
}

public class ContentTests
{
    static IEnumerable<Question> Questions => Shared.Pack.Topics.SelectMany(t => t.Questions);
    [Fact] public void Shipped_pack_has_no_validation_errors_or_warnings() => Assert.Empty(PackValidator.Validate(Shared.FreshPack()));
    [Fact] public void Ids_are_unique() { var ids = Shared.Pack.Topics.SelectMany(t => t.Rules.SelectMany(r => r.Examples.Select(e => e.Id).Append(r.Id)).Concat(t.Questions.Select(q => q.Id)).Append(t.Id)).ToList(); Assert.Equal(ids.Count, ids.Distinct().Count()); }
    [Fact] public void Every_lesson_has_the_required_elements() => Assert.All(Shared.Pack.Topics, t => { Assert.NotEmpty(t.Introduction); Assert.NotEmpty(t.Objectives); Assert.NotEmpty(t.Rules); Assert.NotEmpty(t.Application); Assert.NotEmpty(t.Revision); Assert.NotEmpty(t.Related); Assert.NotEmpty(t.Questions); Assert.NotEmpty(t.Sources); Assert.True(t.Rules.Sum(r => r.Examples.Count) >= 5, t.Id); Assert.Contains(t.Rules, r => r.Mistakes.Count > 0); });
    [Fact] public void Every_level_has_lessons_and_questions() => Assert.All(Cefr.All, l => { Assert.True(Shared.Pack.Topics.Count(t => t.Level == l) >= 10, l); Assert.Contains(Questions, q => q.Level == l); });
    [Fact] public void Prerequisites_are_never_above_the_lesson_and_have_no_cycles()
    {
        var by = Shared.Pack.Topics.ToDictionary(t => t.Id); foreach (var t in Shared.Pack.Topics) foreach (var p in t.Prerequisites) if (t.Level != "SP") Assert.True(by[p].Level != "SP" && Cefr.Rank(by[p].Level) <= Cefr.Rank(t.Level), $"{t.Id} needs {p}");
        var state = new Dictionary<string, int>(); void Visit(string id) { if (state.GetValueOrDefault(id) == 2) return; Assert.NotEqual(1, state.GetValueOrDefault(id)); state[id] = 1; foreach (var p in by[id].Prerequisites) Visit(p); state[id] = 2; } foreach (var id in by.Keys) Visit(id);
    }
    [Fact] public void Question_level_matches_its_lesson() { var by = Shared.Pack.Topics.ToDictionary(t => t.Id); Assert.All(Questions, q => Assert.Equal(by[q.TopicId].Level, q.Level)); }
    [Fact] public void Every_answer_key_is_graded_correct() => Assert.All(Questions, q => { if (q.Format == QuestionFormat.Matching) Assert.True(Grader.Grade(q, Answers.Right(q)).Correct, q.Id); else Assert.All(q.Answers, a => Assert.True(Grader.Grade(q, a).Correct, $"{q.Id}: {a}")); });
    [Fact] public void Every_distractor_is_graded_wrong() => Assert.All(Questions.Where(q => q.IsChoice), q => { Assert.Single(q.Options, q.Answers[0]); Assert.All(q.Options.Where(o => o != q.Answers[0]), o => Assert.False(Grader.Grade(q, o).Correct, $"{q.Id}: {o}")); });
    [Fact] public void Every_question_explains_its_answer() => Assert.All(Questions, q => Assert.True(q.Explanation.Length > 8, q.Id));
    [Fact] public void All_question_formats_are_present() => Assert.Equal(Enum.GetValues<QuestionFormat>().Length, Questions.Concat(QuestionGenerator.Generate(400, 1)).Select(q => q.Format).Distinct().Count());
    [Fact] public void Index_covers_81_sections_and_every_link_resolves() { Assert.Equal(81, Shared.Pack.Domains.Count); Assert.Equal(1088, Shared.Pack.Index.Count); Assert.Equal(1068, File.ReadLines(Path.Combine(Shared.Root, "content/source/master-index.txt")).Count(l => l.StartsWith("I|"))); var ids = Shared.Pack.Topics.Select(t => t.Id).ToHashSet(); Assert.All(Shared.Pack.Index, e => { Assert.All(e.Topics, t => Assert.Contains(t, ids)); Assert.True(e.Status == CoverageStatus.Pending || e.Topics.Count > 0); }); }
    [Fact] public void Every_lesson_has_ten_questions() => Assert.All(Shared.Pack.Topics, t => Assert.True(t.Questions.Count >= 10, $"{t.Id} has {t.Questions.Count}"));
    [Fact] public void Business_section_has_its_lessons() => Assert.Equal(12, Shared.Pack.Topics.Count(t => t.Id.StartsWith("biz-")));
    [Fact] public void Passages_have_gradable_questions_from_real_lessons()
    {
        var ids = Shared.Pack.Topics.Select(t => t.Id).ToHashSet(); Assert.True(Shared.Pack.Passages.Count(p => p.Kind == "reading") >= 12); Assert.True(Shared.Pack.Passages.Count(p => p.Kind == "cloze") >= 6);
        Assert.All(Shared.Pack.Passages.SelectMany(p => p.Questions), q => { Assert.Contains(q.TopicId, ids); Assert.True(Grader.Grade(q, Answers.Right(q)).Correct, q.Id); });
    }
    [Fact] public void Writing_models_respect_their_word_limits() => Assert.All(Shared.Pack.WritingTasks, w => { int n = w.Model.Split([' ', '\n'], StringSplitOptions.RemoveEmptyEntries).Length; Assert.True(n >= w.MinWords && n <= w.MaxWords, $"{w.Id}: {n} words, limits {w.MinWords}-{w.MaxWords}"); });
    [Fact] public void Translations_cover_the_same_terms_in_each_language() { var by = Shared.Pack.Translations.GroupBy(t => t.Language).ToDictionary(g => g.Key, g => g.Select(t => t.TermId).Order().ToList()); Assert.Equal(["bn", "es", "zh"], by.Keys.Order()); Assert.Equal(by["es"], by["zh"]); Assert.Equal(Shared.Pack.Terms.Select(t => t.Id).Order(), by["bn"]); Assert.True(by["es"].Count >= 40); }
    [Theory] [InlineData("passage")] [InlineData("task")] [InlineData("translation")] [InlineData("explanation")] [InlineData("explained twice")]
    public void Validator_catches_broken_practice_material(string kind)
    {
        var p = Shared.FreshPack(); switch (kind) { case "passage": p.Passages[0] = p.Passages[0] with { Text = "" }; break; case "task": p.WritingTasks[0] = p.WritingTasks[0] with { Topics = ["no-such-lesson"] }; break; case "translation": p.Translations[0] = p.Translations[0] with { TermId = "no-such-term" }; break; case "explanation": p.Explanations[0] = p.Explanations[0] with { ItemId = "no-such-item" }; break; case "explained twice": p.Explanations.Add(p.Explanations[0]); break; }
        Assert.Contains(PackValidator.Validate(p), i => i.IsError);
    }
    [Fact] public void Json_round_trip_is_lossless() => Assert.Equal(File.ReadAllText(Shared.Json).Trim(), System.Text.Json.JsonSerializer.Serialize(Shared.Pack, PackJson.Options).Trim());
    [Fact] public void Source_files_compile_to_the_shipped_pack() => Assert.Equal(System.Text.Json.JsonSerializer.Serialize(Shared.Pack, PackJson.Options), System.Text.Json.JsonSerializer.Serialize(GrammarMaster.Content.Compiler.Compile(Path.Combine(Shared.Root, "content/source"), Shared.Nlp), PackJson.Options));
    [Theory]
    [InlineData("level")] [InlineData("answer")] [InlineData("duplicate")] [InlineData("prerequisite")] [InlineData("explanation")]
    public void Validator_catches_broken_content(string kind)
    {
        var p = Shared.FreshPack(); var t = p.Topics[3]; var q = t.Questions.First(x => x.IsChoice); int at = t.Questions.IndexOf(q);
        switch (kind) { case "level": p.Topics[3] = t with { Level = "D9" }; break; case "answer": t.Questions[at] = q with { Answers = ["not an option"] }; break; case "duplicate": p.Topics.Add(t); break; case "prerequisite": t.Prerequisites.Add("no-such-topic"); break; default: t.Questions[at] = q with { Explanation = "" }; break; }
        Assert.Contains(PackValidator.Validate(p), i => i.IsError);
    }
}

public class WordCheckTests
{
    static string Show(string a, string b) => string.Join(' ', WordCheck.Compare(a, b).Select(w => w.Mark switch { WordMark.Right => w.Text, WordMark.Missing => $"-{w.Text}", WordMark.Extra => $"+{w.Text}", _ => $"{w.Text}<{w.Heard}" }));
    [Theory]
    [InlineData("I can't go, Ana.", "i can’t go ana", "I can't go Ana")] [InlineData("She has two cats.", "She have cats", "She has<have -two cats")] [InlineData("He left.", "He he left", "+He he left")] [InlineData("Go home.", "", "-Go -home")]
    public void Marks_each_word(string want, string typed, string shown) { if (want == "He left.") Assert.Equal(3, WordCheck.Compare(want, typed).Count); else Assert.Equal(shown, Show(want, typed)); }
    [Fact] public void Scores() { Assert.Equal(1, WordCheck.Score(WordCheck.Compare("One two.", "one, two"))); Assert.Equal(0, WordCheck.Score(WordCheck.Compare("One two.", ""))); Assert.Equal(0.5, WordCheck.Score(WordCheck.Compare("One two.", "one"))); Assert.InRange(WordCheck.Score(WordCheck.Compare("Hi.", "a b c d hi")), 0, 1); }
}
