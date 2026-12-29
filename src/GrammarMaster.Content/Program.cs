using GrammarMaster.Content;
switch (args.FirstOrDefault())
{
    case "train": NlpTrainer.Train(args[1], args[2]); return 0;
    case "eval": Console.WriteLine(NlpTrainer.Evaluate(args[1], args[2])); return 0;
    default: Console.Error.WriteLine("usage: gmcontent train|eval"); return 2;
}
