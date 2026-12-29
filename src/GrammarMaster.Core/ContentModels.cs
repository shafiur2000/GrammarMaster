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
public sealed record DomainInfo(string Id, string Code, string Title, string Summary, int Order);
public sealed record Example(string Id, ExampleKind Kind, string Text, string? Note);
public sealed record Mistake(string Id, string Wrong, string Right, string Why, bool IsStyle);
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

public sealed record ContentPack
{
    public const int CurrentFormat = 1;
    public int FormatVersion { get; init; } = CurrentFormat;
    public required string PackId { get; init; }
    public required string Version { get; init; }
    public required string Title { get; init; }
    public List<SourceInfo> Sources { get; init; } = [];
    public List<DomainInfo> Domains { get; init; } = [];
    public List<Topic> Topics { get; init; } = [];
    public List<Term> Terms { get; init; } = [];
    public List<Comparison> Comparisons { get; init; } = [];
}

public static class Cefr
{
    public static readonly string[] Levels = ["A1", "A2", "B1", "B2", "C1", "C2"];
    public static int Rank(string level) => Array.IndexOf(Levels, level);
    public static string Describe(string level) => level switch
    {
        "A1" => "Foundational grammar and basic sentences",
        "A2" => "Elementary structures and everyday communication",
        "B1" => "Intermediate grammar and sentence expansion",
        "B2" => "Upper-intermediate structures and complex sentences",
        "C1" => "Advanced grammar, nuance, register, and style",
        "C2" => "Sophisticated structures and highly precise usage",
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
