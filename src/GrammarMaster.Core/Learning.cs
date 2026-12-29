namespace GrammarMaster.Core;

/// <summary>State of one spaced-repetition card.</summary>
public sealed record ReviewState(string TopicId, double Ease, int IntervalDays, int Repetitions, int Lapses, DateTime DueUtc);

/// <summary>SM-2 style scheduler. Quality is derived from test accuracy, so learners never have to rate themselves.</summary>
public static class ReviewScheduler
{
    public const double StartEase = 2.5, MinEase = 1.3; public const int MaxInterval = 365;
    public static int QualityFromAccuracy(double accuracy) => accuracy switch { >= 0.95 => 5, >= 0.8 => 4, >= 0.6 => 3, >= 0.4 => 2, >= 0.2 => 1, _ => 0 };
    public static ReviewState Next(ReviewState? s, string topicId, double accuracy, DateTime nowUtc)
    {
        s ??= new(topicId, StartEase, 0, 0, 0, nowUtc); int q = QualityFromAccuracy(accuracy);
        double ease = Math.Max(MinEase, s.Ease + 0.1 - (5 - q) * (0.08 + (5 - q) * 0.02));
        if (q < 3) return s with { Ease = ease, Repetitions = 0, IntervalDays = 1, Lapses = s.Lapses + 1, DueUtc = nowUtc.AddDays(1) };
        int days = s.Repetitions switch { 0 => 1, 1 => 4, _ => (int)Math.Round(Math.Max(1, s.IntervalDays) * ease) };
        days = Math.Min(MaxInterval, days);
        return s with { Ease = ease, Repetitions = s.Repetitions + 1, IntervalDays = days, DueUtc = nowUtc.AddDays(days) };
    }
}

public static class Mastery
{
    /// <summary>Recency-weighted accuracy, discounted until enough evidence exists. Attempts are newest first.</summary>
    public static double Compute(IReadOnlyList<bool> newestFirst)
    {
        if (newestFirst.Count == 0) return 0; double w = 1, sum = 0, tot = 0;
        foreach (var ok in newestFirst.Take(20)) { if (ok) sum += w; tot += w; w *= 0.9; }
        return sum / tot * Math.Min(1, newestFirst.Count / 6.0);
    }

    public static int Streak(IEnumerable<DateOnly> activeDays, DateOnly today)
    {
        var set = activeDays.ToHashSet(); var d = set.Contains(today) ? today : today.AddDays(-1); int n = 0;
        while (set.Contains(d)) { n++; d = d.AddDays(-1); }
        return n;
    }
}

public sealed record PlacementResult(string Level, IReadOnlyDictionary<string, double> AccuracyByLevel, IReadOnlyList<string> WeakTopics);

public static class Placement
{
    public const double PassMark = 0.7;
    /// <summary>The learner's level is the first level not yet passed; passing every level yields C2.</summary>
    public static PlacementResult Evaluate(IEnumerable<(Question Q, bool Correct)> answers)
    {
        var list = answers.ToList();
        var acc = Cefr.Levels.Where(l => list.Any(a => a.Q.Level == l)).ToDictionary(l => l, l => list.Where(a => a.Q.Level == l).Average(a => a.Correct ? 1.0 : 0.0));
        string level = "A1";
        foreach (var l in Cefr.Levels) { level = l; if (acc.GetValueOrDefault(l) < PassMark) break; }
        return new(level, acc, [.. list.Where(a => !a.Correct).Select(a => a.Q.TopicId).Distinct()]);
    }
}

/// <summary>An ordered set of questions plus the learner's responses.</summary>
public sealed class TestSession(string title, IReadOnlyList<Question> questions, TimeSpan? limit, bool exam)
{
    public string Title => title; public IReadOnlyList<Question> Questions => questions; public TimeSpan? Limit => limit; public bool IsExam => exam;
    public string?[] Responses { get; } = new string?[questions.Count];
    public GradeResult?[] Grades { get; } = new GradeResult?[questions.Count];
    public bool[] Overridden { get; } = new bool[questions.Count];
    public GradeResult Submit(int i, string? response) { Responses[i] = response; return (Grades[i] = Grader.Grade(questions[i], response))!; }
    public void GradeAll() { for (int i = 0; i < questions.Count; i++) if (Grades[i] is null) Submit(i, Responses[i]); }
    public double Score => questions.Select((q, i) => (Grades[i]?.Credit ?? 0) * q.Points).Sum();
    public int MaxScore => questions.Sum(q => q.Points);
    public double Percent => MaxScore == 0 ? 0 : 100 * Score / MaxScore;
}
