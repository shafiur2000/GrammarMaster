using System.Text.Json;
using GrammarMaster.Content;
using GrammarMaster.Core;
using GrammarMaster.Engine.Nlp;

switch (args.FirstOrDefault())
{
    case "check": return CheckCorrector(args[1], args.Length > 2 && args[2] != "-v" ? args[2] : null, args.Contains("-v"));
    case "gen": foreach (var q in Enumerable.Range(0, GrammarMaster.Engine.QuestionGenerator.TemplateCount).SelectMany(t => new[] { GrammarMaster.Engine.QuestionGenerator.Create(t, 1), GrammarMaster.Engine.QuestionGenerator.Create(t, 2) })) Console.WriteLine($"[{q.Format}] {q.Prompt} {(q.Options.Count > 0 ? "{" + string.Join(" / ", q.Options) + "}" : "")} => {string.Join(" / ", q.Answers)}"); return 0;
    case "dump": foreach (var s in new NlpPipeline().Analyze(args[1])) Console.WriteLine(string.Join(" ", s.Words.Select(w => $"{w.Text}/{w.Tag}:{w.TagMargin:F1}/{w.Label}->{w.Head}:{w.ArcMargin:F1}"))); return 0;
    case "train": NlpTrainer.Train(args[1], args[2]); return 0;
    case "eval": Console.WriteLine(NlpTrainer.Evaluate(args[1], args[2])); return 0;
    case "bands": Console.WriteLine(NlpTrainer.Bands(args[1])); return 0;
    case "build":
        {
            // gmcontent build <repository root>
            string root = args[1]; var nlp = new NlpPipeline(); var pack = Compiler.Compile(Path.Combine(root, "content/source"), nlp);
            var issues = PackValidator.Validate(pack);
            foreach (var i in issues.Take(60)) Console.WriteLine(i);
            if (issues.Any(i => i.IsError)) { Console.WriteLine($"{issues.Count(i => i.IsError)} errors"); return 1; }
            string json = Path.Combine(root, "content/json/grammarmaster-core.json"); Directory.CreateDirectory(Path.GetDirectoryName(json)!);
            File.WriteAllText(json, JsonSerializer.Serialize(pack, PackJson.Options));
            File.WriteAllText(Path.Combine(root, "documentation/COVERAGE.md"), Compiler.CoverageReport(pack));
            string db = Path.Combine(root, "database/content.db"); GrammarMaster.Data.ContentImporter.BuildFresh(db, pack);
            Console.WriteLine($"OK: {pack.Topics.Count} topics, {pack.Topics.Sum(t => t.Rules.Count)} rules, {pack.Topics.Sum(t => t.Questions.Count)} questions; index covered {pack.Index.Count(e => e.Status == CoverageStatus.Covered)}, partial {pack.Index.Count(e => e.Status == CoverageStatus.Partial)}, pending {pack.Index.Count(e => e.Status == CoverageStatus.Pending)} of {pack.Index.Count}; db {new FileInfo(db).Length / 1024} KB");
            return 0;
        }
    default: Console.Error.WriteLine("usage: gmcontent build <root> | train <ud-dir> <out-dir> | eval <conllu> <model-dir>"); return 2;
}

static partial class Program
{
    /// <summary>Scores the corrector on the curriculum: authored correct sentences must stay silent; authored mistakes should be found and fixed.</summary>
    static int CheckCorrector(string root, string? conllu, bool verbose)
    {
        var nlp = new NlpPipeline(); var pack = Compiler.Compile(Path.Combine(root, "content/source"), nlp); var c = new GrammarMaster.Engine.Corrector(nlp);
        var good = GrammarMaster.Content.CorrectorCorpus.Good(pack).ToList(); int fp = 0;
        foreach (var g in good) { var e = c.Check(g).Issues.Where(i => i.Kind == GrammarMaster.Engine.IssueKind.Error).ToList(); if (e.Count > 0) { fp++; if (verbose) Console.WriteLine($"FP {string.Join(",", e.Select(x => $"{x.Code}:{g.Substring(x.Start, x.Length)}->{x.Replacement}"))} | {g}"); } }
        int found = 0, fixedOk = 0, n = 0;
        foreach (var m in GrammarMaster.Content.CorrectorCorpus.Bad(pack))
        {
            n++; var r = c.Check(m.Wrong); bool any = r.Issues.Any(i => i.Kind != GrammarMaster.Engine.IssueKind.Style); if (any) found++;
            bool ok = Compiler.Alts(m.Right).Any(a => Grader.Normalize(a, false) == Grader.Normalize(r.Corrected, false)); if (ok && any) fixedOk++; else if (verbose) Console.WriteLine($"{(any ? "PART" : "MISS")} {m.Wrong} => {r.Corrected} [want {m.Right}]");
        }
        Console.WriteLine($"correct sentences flagged: {fp}/{good.Count}; mistakes found: {found}/{n}; fixed exactly: {fixedOk}/{n}");
        if (conllu is not null)
        {
            var sents = File.ReadLines(conllu).Where(l => l.StartsWith("# text = ")).Select(l => l[9..]).Where(t => t.Length is > 15 and < 250 && char.IsUpper(t[0]) && t[^1] is '.' or '?').ToList(); int f = 0, tot = 0; var by = new Dictionary<string, int>();
            foreach (var t in sents) { var e = c.Check(t).Issues.Where(i => i.Kind == GrammarMaster.Engine.IssueKind.Error).ToList(); tot += e.Count; if (e.Count > 0) f++; foreach (var x in e) { by[x.Code] = by.GetValueOrDefault(x.Code) + 1; if (verbose) Console.WriteLine($"WEB {x.Code}: «{t.Substring(x.Start, x.Length)}»->«{x.Replacement}» | {t}"); } }
            Console.WriteLine($"web sentences: {sents.Count}; with an Error finding: {f} ({100.0 * f / sents.Count:F1}%); {string.Join(" ", by.OrderByDescending(k => k.Value).Select(k => $"{k.Key}:{k.Value}"))}");
        }
        return 0;
    }
}
