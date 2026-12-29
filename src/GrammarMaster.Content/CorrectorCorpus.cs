using System.Text.RegularExpressions;
using GrammarMaster.Core;
namespace GrammarMaster.Content;

public static class CorrectorCorpus
{
    static bool Full(string s) => Regex.IsMatch(s, @"^[A-Z“""][^|→\[\]_/]*[.!?]$") && s.Count(c => c == ' ') >= 2;
    /// <summary>Authored sentences in standard English. Regional, register, and contested examples are left out.</summary>
    public static IEnumerable<string> Good(ContentPack p) => p.Topics.Where(t => !t.Id.StartsWith("var-") && !t.Id.StartsWith("ling-") && !t.Id.StartsWith("hist-") && !t.Id.StartsWith("spoken") && t.Id != "ellipsis" && t.Id != "sent-minor" && !t.Id.StartsWith("semantics") && !t.Id.StartsWith("errors-myths")).SelectMany(t => t.Rules).Where(r => r.Status is RuleStatus.Strict or RuleStatus.Convention)
        .SelectMany(r => r.Examples.Select(e => e.Text).Concat(r.Mistakes.Where(m => m.Kind != MistakeKind.Misconception).SelectMany(m => Regex.Split(m.Right, " / ")))).Where(Full).Distinct();
    public static IEnumerable<Mistake> Bad(ContentPack p) => p.Topics.SelectMany(t => t.Rules).SelectMany(r => r.Mistakes).Where(m => m.Kind == MistakeKind.Error);
}
