using System.Text.Json.Serialization;
namespace GrammarMaster.Core;

/// <summary>How firmly a statement holds. Kept separate so that conventions are never presented as laws of grammar.</summary>
public enum RuleStatus { Strict, Convention, Style, Register, Regional, Debated }
public enum ExampleKind { Positive, Negative, Question }
public enum QuestionFormat
{
    MultipleChoice, FillBlank, ErrorIdentification, SentenceCorrection, Transformation, Rearrangement, Matching, TrueFalse,
    CompleteSentence, PartOfSpeech, ClauseIdentification, VerbForm, Punctuation, Contextual
}

public sealed record SourceInfo(string Id, string Title, string Kind, string License, string Url, string Use);
/// <summary>One of the 81 master-index sections. Part groups sections.</summary>
public sealed record DomainInfo(string Id, int Number, string Title, int PartNumber, string Part);
public enum CoverageStatus { Covered, Partial, Pending }
/// <summary>An entry of the master index. Topics are linked many-to-many, so nothing is duplicated between sections.</summary>
public sealed record IndexEntry(string Id, string DomainId, string Title, CoverageStatus Status, List<string> Topics);
public sealed record Example(string Id, ExampleKind Kind, string Text, string? Note);
/// <summary>Error: ungrammatical. Style: grammatical but often avoided. Misconception: a wrong belief about grammar, not a wrong sentence.</summary>
public enum MistakeKind { Error, Style, Misconception }
public sealed record Mistake(string Id, string Wrong, string Right, string Why, MistakeKind Kind);
public sealed record RuleException(string Id, string Text);
public sealed record SubRule(string Id, string Text);

public sealed record Rule
{
    public required string Id { get; init; }
    public required string Title { get; init; }
    public RuleStatus Status { get; init; }
    public required string Statement { get; init; }
    public string? Pattern { get; init; }
    public List<SubRule> SubRules { get; init; } = [];
    public List<Example> Examples { get; init; } = [];
    public List<Mistake> Mistakes { get; init; } = [];
    public List<RuleException> Exceptions { get; init; } = [];
    public string? Register { get; init; }
    public string? Variation { get; init; }
}

public sealed record Question
{
    public required string Id { get; init; }
    public required string TopicId { get; init; }
    public string? RuleId { get; init; }
    public QuestionFormat Format { get; init; }
    public required string Level { get; init; }
    public int Difficulty { get; init; }
    public required string Prompt { get; init; }
    /// <summary>Choices, or the left-hand items for matching questions.</summary>
    public List<string> Options { get; init; } = [];
    /// <summary>Accepted answers. For matching questions, the right-hand item for each option in order.</summary>
    public required List<string> Answers { get; init; }
    public required string Explanation { get; init; }
    public int Points { get; init; } = 1;
    [JsonIgnore] public bool IsChoice => Options.Count > 0 && Format != QuestionFormat.Matching && Format != QuestionFormat.Rearrangement;
}

public sealed record Topic
{
    public required string Id { get; init; }
    public required string DomainId { get; init; }
    public required string Category { get; init; }
    public required string Title { get; init; }
    public required string Level { get; init; }
    public int Difficulty { get; init; }
    public int Order { get; init; }
    public required string Introduction { get; init; }
    public List<string> Objectives { get; init; } = [];
    public required string Application { get; init; }
    public required string Revision { get; init; }
    public List<string> Prerequisites { get; init; } = [];
    public List<string> Related { get; init; } = [];
    public List<string> Sources { get; init; } = [];
    public string Verification { get; init; } = "author-reviewed";
    public List<Rule> Rules { get; init; } = [];
    public List<Question> Questions { get; init; } = [];
}

public sealed record Term(string Id, string Name, string Definition, string Example, List<string> SeeAlso, string? TopicId);
public sealed record ComparisonSide(string Name, string Meaning, string Structure, List<string> Examples);
public sealed record Comparison(string Id, string Title, string Level, string KeyDifference, List<ComparisonSide> Sides, List<string> Topics);

/// <summary>A text with questions. Kind is "reading" or "cloze" (numbered gaps). Each question belongs to the lesson it practices.</summary>
public sealed record Passage(string Id, string Kind, string Title, string Level, string Text, List<Question> Questions);
public sealed record WritingTask(string Id, string Title, string Level, string Category, string Prompt, int MinWords, int MaxWords, List<string> Checklist, List<string> Phrases, List<string> Topics, string Model);
/// <summary>A grammar term in the learner's language. Language is a two-letter code.</summary>
public sealed record TermTranslation(string TermId, string Language, string Name, string Note);
/// <summary>An explanation of one item in the learner's language. ItemId is a lesson id, a rule id, or a prefixed key such as "section:S01"; see <see cref="ExplanationKeys"/>.</summary>
public sealed record Explanation(string ItemId, string Language, string Text);

public sealed record ContentPack
{
    public const int CurrentFormat = 1;
    public int FormatVersion { get; init; } = CurrentFormat;
    public required string PackId { get; init; }
    public required string Version { get; init; }
    public required string Title { get; init; }
    public List<SourceInfo> Sources { get; init; } = [];
    public List<DomainInfo> Domains { get; init; } = [];
    public List<IndexEntry> Index { get; init; } = [];
    public List<Topic> Topics { get; init; } = [];
    public List<Term> Terms { get; init; } = [];
    public List<Comparison> Comparisons { get; init; } = [];
    public List<Passage> Passages { get; init; } = [];
    public List<WritingTask> WritingTasks { get; init; } = [];
    public List<TermTranslation> Translations { get; init; } = [];
    public List<Explanation> Explanations { get; init; } = [];
}

/// <summary>Keys under which explanations are stored.</summary>
public static class ExplanationKeys
{
    public static string Introduction(string topicId) => topicId + "-intro";
    /// <summary>Everything in a lesson that can be explained: its title, introduction, rules, sub-rules, exceptions, and mistakes.</summary>
    public static IEnumerable<string> Lesson(Topic t) => [t.Id, Introduction(t.Id), .. t.Rules.SelectMany(r => (IEnumerable<string>)[r.Id, .. r.SubRules.Select(x => x.Id), .. r.Exceptions.Select(x => x.Id), .. r.Mistakes.Select(x => x.Id)])];
    /// <summary>Questions made from a rule's mistakes and examples ("…-R1-M2-TF") are explained by that rule and mistake. All others need an explanation of their own.</summary>
    public static bool IsFromRule(Question q) => q.RuleId is { } r && q.Id.StartsWith(r + "-", StringComparison.Ordinal);
    static IEnumerable<string> Questions(ContentPack p) => p.Topics.SelectMany(t => t.Questions).Concat(p.Passages.SelectMany(x => x.Questions)).Where(q => !IsFromRule(q)).Select(q => q.Id);
    /// <summary>All keys that the content of a pack needs. The program adds its own "page:" and "issue:" keys.</summary>
    public static IEnumerable<string> All(ContentPack p) => [.. p.Topics.SelectMany(Lesson), .. p.Domains.Select(d => "section:" + d.Id), .. Enum.GetNames<RuleStatus>().Select(s => "status:" + s), .. p.Comparisons.SelectMany(c => c.Sides.Select((_, i) => $"compare:{c.Id}/{i + 1}").Prepend("compare:" + c.Id)), .. p.WritingTasks.SelectMany(w => w.Checklist.Select((_, i) => $"writing:{w.Id}/{i + 1}").Prepend("writing:" + w.Id)), .. p.Passages.Select(x => "passage:" + x.Id), .. Questions(p)];
}

public static class Cefr
{
    public static readonly string[] Levels = ["A1", "A2", "B1", "B2", "C1", "C2"];
    /// <summary>"SP" marks specialized linguistics, which sits outside the CEFR scale.</summary>
    public const string Specialized = "SP";
    public static readonly string[] All = [.. Levels, Specialized];
    public static int Rank(string level) => Array.IndexOf(All, level);
    public static string Label(string level) => level == Specialized ? "Specialized" : level;
    public static string Describe(string level) => level switch
    {
        "A1" => "Foundational grammar and basic sentences",
        "A2" => "Elementary structures and everyday communication",
        "B1" => "Intermediate grammar and sentence expansion",
        "B2" => "Upper-intermediate structures and complex sentences",
        "C1" => "Advanced grammar, nuance, register, and style",
        "C2" => "Sophisticated structures and highly precise usage",
        "SP" => "Specialized linguistics beyond the CEFR scale",
        _ => ""
    };
}

public static class PackJson
{
    public static readonly System.Text.Json.JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase, WriteIndented = true, MaxDepth = 32,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter(System.Text.Json.JsonNamingPolicy.CamelCase, false) }
    };
}
