namespace GrammarMaster.Core;

/// <summary>One answer of a test that was left. The order holds the chosen tiles of a word-order question.</summary>
public sealed record SavedAnswer(string? Response, bool Checked, bool Overridden, List<int>? Order = null);
/// <summary>The part of a saved test that changes with every answer. It is stored apart from the questions, so that saving is quick.</summary>
public sealed record SavedState(int Index, double ElapsedSeconds, List<SavedAnswer> Answers);
/// <summary>A test that was left before its end. It holds full copies of its questions, so a content update cannot damage it.</summary>
public sealed record SavedTest(string Title, string Kind, bool Exam, double? LimitSeconds, double ElapsedSeconds, int Index, List<Question> Questions, List<SavedAnswer> Answers)
{
    public bool IsUsable => Questions is { Count: > 0 } && Answers?.Count == Questions.Count && Questions.All(q => q is { Answers.Count: > 0 }) && Answers.All(a => a is not null);
}

public enum PracticeReason { Due, Mistake, Weak, New }
/// <summary>A part of a practice set. Mistakes have no topic, because the questions themselves are repeated.</summary>
public sealed record PracticePart(PracticeReason Reason, string? TopicId, int Count);

/// <summary>Divides a practice set among what the learner needs most: due reviews, open mistakes, weak topics, and new topics.</summary>
public static class PracticePlan
{
    public const int Size = 15, PerDueTopic = 3; public const double WeakBelow = 0.6; public const int WeakAttempts = 3;
    /// <param name="due">Topics whose review date has passed, the oldest first.</param>
    /// <param name="mistakes">Number of questions whose last answer was wrong.</param>
    /// <param name="weak">Topics with low mastery, the lowest first.</param>
    /// <param name="fresh">Topics that were never practiced, in the order of the course.</param>
    public static List<PracticePart> Make(IReadOnlyList<string> due, int mistakes, IReadOnlyList<string> weak, IReadOnlyList<string> fresh, int size = Size)
    {
        var parts = new List<PracticePart>(); var used = new HashSet<string>(); int left = size;
        void Topics(PracticeReason why, IReadOnlyList<string> from, int most, int each) { foreach (var t in from) { if (most <= 0 || left <= 0) return; if (!used.Add(t)) continue; int n = Math.Min(each, Math.Min(most, left)); parts.Add(new(why, t, n)); most -= n; left -= n; } }
        void Wrong(int most) { int had = parts.Where(p => p.Reason == PracticeReason.Mistake).Sum(p => p.Count), n = Math.Min(Math.Min(most, left), mistakes - had); if (n <= 0) return; parts.RemoveAll(p => p.Reason == PracticeReason.Mistake); parts.Add(new(PracticeReason.Mistake, null, had + n)); left -= n; }
        // Shares first, so that no kind of work crowds out the others. What one kind does not need goes to the next.
        Topics(PracticeReason.Due, due, size * 2 / 5, PerDueTopic); Wrong(size * 4 / 15); Topics(PracticeReason.Weak, weak, size / 5, PerDueTopic); Topics(PracticeReason.New, fresh, size / 5, 2);
        Topics(PracticeReason.Due, due, size, PerDueTopic); Wrong(size); Topics(PracticeReason.Weak, weak, size, PerDueTopic); Topics(PracticeReason.New, fresh, size, 2);
        return parts;
    }
    /// <summary>Tells the learner why these questions were chosen.</summary>
    public static string Describe(IReadOnlyList<PracticePart> parts)
    {
        int N(PracticeReason r) => parts.Where(p => p.Reason == r).Sum(p => p.Count); var says = new List<string>();
        if (N(PracticeReason.Due) is > 0 and var d) says.Add($"{d} from topics due for review"); if (N(PracticeReason.Mistake) is > 0 and var m) says.Add($"{m} that you missed before"); if (N(PracticeReason.Weak) is > 0 and var w) says.Add($"{w} from weak topics"); if (N(PracticeReason.New) is > 0 and var f) says.Add($"{f} from new topics");
        int all = parts.Sum(p => p.Count); return says.Count == 0 ? "" : $"{all} question{(all == 1 ? "" : "s")} chosen for you: {(says.Count == 1 ? says[0] : string.Join(", ", says[..^1]) + (says.Count > 2 ? "," : "") + " and " + says[^1])}.";
    }
}

/// <summary>Cards that the learner turns over and rates.</summary>
public enum CardRating { Forgot, Hard, Easy }
public static class CardDeck
{
    public const int NewPerRound = 10, RoundSize = 20;
    public static double Accuracy(CardRating r) => r switch { CardRating.Easy => 1, CardRating.Hard => 0.7, _ => 0 };
    /// <summary>The next round: due cards first, the longest overdue ahead, then a few new ones in the order of the deck.</summary>
    public static List<string> Round(IReadOnlyList<string> deck, IReadOnlyDictionary<string, ReviewState> known, DateTime nowUtc)
    {
        var due = deck.Where(c => known.TryGetValue(c, out var s) && s.DueUtc <= nowUtc).OrderBy(c => known[c].DueUtc).Take(RoundSize).ToList();
        return [.. due, .. deck.Where(c => !known.ContainsKey(c)).Take(Math.Min(NewPerRound, RoundSize - due.Count))];
    }
}
