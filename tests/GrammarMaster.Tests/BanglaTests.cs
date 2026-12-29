using System.Text.RegularExpressions;
using GrammarMaster.Core;
using GrammarMaster.Engine;
namespace GrammarMaster.Tests;

/// <summary>Completeness and form of the Bangla explanations. Whether the wording is good Bangla needs a fluent reader.</summary>
public class BanglaTests
{
    static readonly Dictionary<string, string> Bn = Shared.Pack.Explanations.Where(x => x.Language == "bn").ToDictionary(x => x.ItemId, x => x.Text);
    static bool IsBangla(string s) => s.Any(c => c is >= '\u0980' and <= '\u09FF');

    [Fact] public void Everything_in_the_course_has_a_Bangla_explanation() => Assert.DoesNotContain(ExplanationKeys.All(Shared.Pack), k => !Bn.ContainsKey(k));
    [Fact] public void Every_lesson_title_introduction_and_section_uses_Bangla_script() { Assert.DoesNotContain(Shared.Pack.Topics.SelectMany(t => new[] { t.Id, ExplanationKeys.Introduction(t.Id) }).Concat(Shared.Pack.Domains.Select(d => "section:" + d.Id)), k => !IsBangla(Bn[k])); Assert.True(Bn.Values.Count(IsBangla) >= 0.97 * Bn.Count); }
    [Fact] public void Every_stored_question_has_its_own_Bangla_explanation_or_that_of_its_rule() => Assert.DoesNotContain(Shared.Pack.Topics.SelectMany(t => t.Questions).Concat(Shared.Pack.Passages.SelectMany(p => p.Questions)), q => !Bn.ContainsKey(q.Id) && !(ExplanationKeys.IsFromRule(q) && Bn.ContainsKey(q.RuleId!)));
    [Fact] public void Every_kind_of_correction_message_has_a_Bangla_explanation()
    {
        string dir = Path.Combine(Shared.Root, "src/GrammarMaster.Engine");
        var codes = Regex.Matches(File.ReadAllText(Path.Combine(dir, "Patterns.cs")), "\\bP\\(\"([a-z0-9-]+)\"").Concat(Regex.Matches(File.ReadAllText(Path.Combine(dir, "Corrector.cs")), "\\b(?:Err|Add|new|Poss\\w*)\\(\"([a-z][a-z0-9-]+)\"")).Select(m => m.Groups[1].Value).ToHashSet();
        Assert.True(codes.Count > 200, $"only {codes.Count} codes found"); Assert.DoesNotContain(codes, c => !Bn.TryGetValue("issue:" + c, out var t) || !IsBangla(t)); Assert.DoesNotContain(Bn.Keys, k => k.StartsWith("issue:") && !codes.Contains(k[6..]));
    }
    [Fact] public void Corrections_found_in_the_lessons_own_mistakes_are_all_explained()
    {
        var c = new Corrector(Shared.Nlp); var seen = Shared.Pack.Topics.SelectMany(t => t.Rules).SelectMany(r => r.Mistakes).Where(m => m.Kind == MistakeKind.Error).SelectMany(m => c.Check(m.Wrong).Issues).Select(i => i.Code).Distinct().ToList();
        Assert.True(seen.Count > 100, $"only {seen.Count} codes seen"); Assert.DoesNotContain(seen, s => !Bn.ContainsKey("issue:" + s));
    }
    [Fact] public void The_database_returns_the_same_explanations() { using var h = new TempHome(); var d = h.Home.Content.Explanations("bn"); Assert.Equal(Bn.Count, d.Count); Assert.All(Bn, x => Assert.Equal(x.Value, d[x.Key])); Assert.Empty(h.Home.Content.Explanations("xx")); }
}
