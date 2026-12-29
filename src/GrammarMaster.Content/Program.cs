using System.Text.Json;
using GrammarMaster.Content;
using GrammarMaster.Core;
using GrammarMaster.Engine.Nlp;

switch (args.FirstOrDefault())
{
    case "train": NlpTrainer.Train(args[1], args[2]); return 0;
    case "eval": Console.WriteLine(NlpTrainer.Evaluate(args[1], args[2])); return 0;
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
