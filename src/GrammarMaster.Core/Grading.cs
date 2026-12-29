using System.Text;
using System.Text.RegularExpressions;
namespace GrammarMaster.Core;

public sealed record GradeResult(bool Correct, double Credit, string ExpectedAnswer);

/// <summary>Deterministic answer checking. Spacing, letter case, curly quotes and equivalent contractions are tolerated; words and (where tested) punctuation are not.</summary>
public static partial class Grader
{
    public const char MatchSeparator = '\u001f';
    static readonly (string, string)[] Expansions =
    [
        ("won't", "will not"), ("can't", "cannot"), ("can not", "cannot"), ("shan't", "shall not"), ("ain't", "ain't"),
        ("i'm", "i am"), ("let's", "let us")
    ];
    [GeneratedRegex(@"\b(do|does|did|is|are|was|were|has|have|had|would|could|should|might|must|need)n't\b")] private static partial Regex Not();
    [GeneratedRegex(@"\b(\w+)'(re|ve|ll)\b")] private static partial Regex Clitic();
    [GeneratedRegex(@"\s+")] private static partial Regex Spaces();
    [GeneratedRegex(@"[.,;:!?""()\u2014\u2013]")] private static partial Regex Punct();

    public static string Normalize(string s, bool keepPunctuation)
    {
        s = s.Replace('’', '\'').Replace('‘', '\'').Replace('“', '"').Replace('”', '"').Replace("--", "—").Trim();
        s = Spaces().Replace(s, " ");
        if (keepPunctuation) return Regex.Replace(s, @"\s*—\s*", "—");
        s = Punct().Replace(s.ToLowerInvariant(), " ");
        foreach (var (a, b) in Expansions) s = Regex.Replace(s, $@"\b{Regex.Escape(a)}\b", b);
        s = Not().Replace(s, "$1 not");
        s = Clitic().Replace(s, m => m.Groups[1].Value + m.Groups[2].Value switch { "re" => " are", "ve" => " have", _ => " will" });
        return Spaces().Replace(s, " ").Trim();
    }

    public static GradeResult Grade(Question q, string? response)
    {
        var expected = q.Format == QuestionFormat.Matching
            ? string.Join("\n", q.Options.Zip(q.Answers, (a, b) => $"{a} → {b}")) : q.Answers[0];
        if (string.IsNullOrWhiteSpace(response)) return new(false, 0, expected);
        if (q.Format == QuestionFormat.Matching)
        {
            var given = response.Split(MatchSeparator); int ok = 0;
            for (int i = 0; i < q.Answers.Count && i < given.Length; i++) if (given[i] == q.Answers[i]) ok++;
            return new(ok == q.Answers.Count, (double)ok / q.Answers.Count, expected);
        }
        if (q.IsChoice) { bool c = response == q.Answers[0]; return new(c, c ? 1 : 0, expected); }
        bool strict = q.Format == QuestionFormat.Punctuation; var r = Normalize(response, strict);
        bool hit = q.Answers.Any(a => Normalize(a, strict) == r);
        return new(hit, hit ? 1 : 0, expected);
    }
}
