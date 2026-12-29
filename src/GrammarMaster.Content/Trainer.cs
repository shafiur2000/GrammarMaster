using GrammarMaster.Engine.Nlp;
namespace GrammarMaster.Content;

/// <summary>Trains and evaluates the tagger and parser from CoNLL-U files. Build-time only; never shipped with training data.</summary>
static class NlpTrainer
{
    sealed record Sent(string[] W, string[] T, int[] H, string[] L);

    static List<Sent> Read(string path)
    {
        var res = new List<Sent>(); var rows = new List<string[]>();
        void Flush()
        {
            if (rows.Count > 0) res.Add(new([.. rows.Select(r => r[1])], [.. rows.Select(r => r[4])], [.. rows.Select(r => int.Parse(r[6]))], [.. rows.Select(r => Simplify(r[7]))]));
            rows.Clear();
        }
        foreach (var line in File.ReadLines(path))
        {
            if (line.Length == 0) { Flush(); continue; }
            if (line[0] == '#') continue;
            var c = line.Split('\t'); if (c[0].Contains('-') || c[0].Contains('.')) continue; rows.Add(c);
        }
        Flush(); return res;
    }
    static readonly HashSet<string> Keep = ["nsubj:pass", "aux:pass", "acl:relcl", "obl:agent", "compound:prt", "nmod:poss", "csubj:pass", "nsubj:outer"];
    static string Simplify(string l) => Keep.Contains(l) ? l : l.Split(':')[0];

    static bool Projective(Sent s)
    {
        for (int i = 1; i <= s.W.Length; i++) for (int j = 1; j <= s.W.Length; j++)
            { int a = Math.Min(i, s.H[i - 1]), b = Math.Max(i, s.H[i - 1]), c = Math.Min(j, s.H[j - 1]), d = Math.Max(j, s.H[j - 1]); if (a < c && c < b && b < d) return false; }
        return true;
    }

    public static void Train(string dir, string outDir)
    {
        var train = Read(Path.Combine(dir, "en_ewt-ud-train.conllu"));
        Directory.CreateDirectory(outDir); var sw = System.Diagnostics.Stopwatch.StartNew();
        var (tagger, jack) = TrainTagger(train);
        using (var f = File.Create(Path.Combine(outDir, "tagger.bin"))) tagger.Save(f);
        Console.WriteLine($"tagger done {sw.Elapsed.TotalSeconds:F0}s");
        var parser = TrainParser(train, jack);
        using (var f = File.Create(Path.Combine(outDir, "parser.bin"))) parser.Save(f);
        Console.WriteLine($"parser done {sw.Elapsed.TotalSeconds:F0}s");
    }

    static LinearModel TagModel(List<Sent> data, int iters)
    {
        string[] classes = [.. data.SelectMany(s => s.T).Distinct().Order(StringComparer.Ordinal)];
        var id = classes.Select((c, i) => (c, i)).ToDictionary(x => x.c, x => x.i);
        var tr = new LinearModel.Trainer(classes); var rng = new Random(7); var order = data.ToArray();
        var feats = new ulong[Tagger.FeatureCount]; var scores = new float[classes.Length];
        for (int it = 0; it < iters; it++)
        {
            rng.Shuffle(order);
            foreach (var s in order)
            {
                string p1 = "<s>", p2 = "<s>";
                for (int i = 0; i < s.W.Length; i++)
                {
                    tr.Tick(); Tagger.Features(s.W, i, p1, p2, feats); tr.Score(feats, scores);
                    int g = 0; for (int c = 1; c < scores.Length; c++) if (scores[c] > scores[g]) g = c;
                    tr.Update(id[s.T[i]], g, feats); p2 = p1; p1 = classes[g];
                }
            }
        }
        return tr.Finish(2, 0.02);
    }

    static (LinearModel, List<string[]>) TrainTagger(List<Sent> train)
    {
        // Jackknifed tags: the parser must learn from realistic (imperfect) tags.
        const int k = 4; var jack = new string[train.Count][]; LinearModel? full = null;
        Parallel.For(0, k + 1, new ParallelOptions { MaxDegreeOfParallelism = 4 }, f =>
        {
            if (f == k) { full = TagModel(train, 8); return; }
            var t = new Tagger(TagModel([.. train.Where((_, i) => i % k != f)], 5));
            for (int i = f; i < train.Count; i += k) jack[i] = Tags(t, train[i]);
        });
        return (full!, [.. jack]);
    }
    static string[] Tags(Tagger t, Sent s) => [.. t.Tag([.. s.W.Select(w => new Token(w, 0, w.Length))]).Select(x => x.Tag)];

    static LinearModel TrainParser(List<Sent> train, List<string[]> tags)
    {
        var labels = train.SelectMany(s => s.L).Distinct().Where(l => l != "root").Order(StringComparer.Ordinal).ToArray();
        string[] classes = ["S", .. labels.Select(l => "L:" + l), .. labels.Select(l => "R:" + l)];
        var id = classes.Select((c, i) => (c, i)).ToDictionary(x => x.c, x => x.i); int rAny = id["R:" + labels[0]];
        var tr = new LinearModel.Trainer(classes); var rng = new Random(11);
        var data = train.Select((s, i) => (s, t: tags[i])).Where(x => Projective(x.s)).ToArray();
        var feats = new ulong[DependencyParser.FeatureCount]; var scores = new float[classes.Length];
        for (int it = 0; it < 9; it++)
        {
            rng.Shuffle(data); long ok = 0, tot = 0;
            foreach (var (s, t) in data)
            {
                var st = new DependencyParser.State(s.W, t);
                while (!st.Done)
                {
                    tr.Tick(); DependencyParser.Features(st, feats); tr.Score(feats, scores);
                    int cs = st.Valid('S') ? CostShift(st, s.H) : int.MaxValue, cl = st.Valid('L') ? CostLeft(st, s.H) : int.MaxValue, cr = st.Valid('R') ? CostRight(st, s.H) : int.MaxValue;
                    int min = Math.Min(cs, Math.Min(cl, cr)), g = -1, best = -1;
                    for (int c = 0; c < classes.Length; c++)
                    {
                        char kd = classes[c][0]; if (!st.Valid(kd)) continue;
                        if (g < 0 || scores[c] > scores[g]) g = c;
                        bool good;
                        if (kd == 'S') good = cs == min;
                        else
                        {
                            int top = st.Stack[^1], gold = s.H[top - 1], h = kd == 'L' ? st.B : st.Stack.Count > 1 ? st.Stack[^2] : 0;
                            good = (kd == 'L' ? cl : cr) == min && (gold != h || h == 0 || classes[c].AsSpan(2).SequenceEqual(s.L[top - 1]));
                        }
                        if (good && (best < 0 || scores[c] > scores[best])) best = c;
                    }
                    tot++; if (g == best) ok++;
                    tr.Update(best, g, feats);
                    st.Apply(classes[it > 1 && rng.NextDouble() < 0.9 ? g : best]);
                }
            }
            Console.WriteLine($"  parser iteration {it + 1}: {100.0 * ok / tot:F2}%");
        }
        return tr.Finish(4, 0.03);
    }
    static int CostShift(DependencyParser.State st, int[] h)
    {   // buffer front loses arcs with everything on the stack below the top, and stack top as head stays possible
        int c = 0, b = st.B;
        foreach (var x in st.Stack) { if (h[x - 1] == b) c++; }
        for (int i = 0; i + 1 < st.Stack.Count; i++) if (h[b - 1] == st.Stack[i]) c++;
        if (h[b - 1] == 0 && st.Stack.Count > 0) c++;
        return c;
    }
    static int CostLeft(DependencyParser.State st, int[] h)
    {
        int s0 = st.Stack[^1], c = 0; if (h[s0 - 1] == st.B) return CountDeps(st, h, s0);
        int s1 = st.Stack.Count > 1 ? st.Stack[^2] : 0; if (h[s0 - 1] == s1 || h[s0 - 1] > st.B) c++;
        return c + CountDeps(st, h, s0);
    }
    static int CostRight(DependencyParser.State st, int[] h)
    {
        int s0 = st.Stack[^1]; return (h[s0 - 1] >= st.B ? 1 : 0) + CountDeps(st, h, s0);
    }
    static int CountDeps(DependencyParser.State st, int[] h, int s0) { int c = 0; for (int b = st.B; b <= st.N; b++) if (h[b - 1] == s0) c++; return c; }

    /// <summary>Accuracy of the analyzer's confidence labels: a word counts as right when its tag, head, and function are all right.</summary>
    public static string Bands(string file)
    {
        var nlp = new GrammarMaster.Engine.Nlp.NlpPipeline(); LinearModel L(string n) { using var f = typeof(LinearModel).Assembly.GetManifestResourceStream(typeof(LinearModel).Assembly.GetManifestResourceNames().First(x => x.EndsWith(n)))!; return LinearModel.Load(f); }
        var tg = new Tagger(L("tagger.bin")); var ps = new DependencyParser(L("parser.bin")); var rows = new List<(float a, float t, bool ok)>();
        foreach (var s in Read(file)) { var (tags, a) = NlpPipeline.Parse(tg, ps, [.. s.W.Select(w => new Token(w, 0, w.Length))]); for (int i = 0; i < s.W.Length; i++) if (s.L[i] != "punct") rows.Add((a[i].Margin, tags[i].Margin, tags[i].Tag == s.T[i] && a[i].Head == s.H[i] && a[i].Label == s.L[i])); }
        string R(string n, Func<(float a, float t, bool ok), bool> f) { var x = rows.Where(f).ToList(); return $"{n}: {100.0 * x.Count / rows.Count:F1}% of words, {100.0 * x.Count(r => r.ok) / Math.Max(1, x.Count):F1}% right"; }
        var o = new List<string>(); foreach (var (a, t) in new (float, float)[] { (14, 8), (20, 8), (25, 10), (30, 10), (40, 12), (60, 15) }) foreach (var (b, u) in new (float, float)[] { (5, 2), (8, 4) }) o.Add($"{a}/{t} {b}/{u}  " + R("high", r => r.a >= a && r.t >= t) + "  " + R("medium", r => !(r.a >= a && r.t >= t) && r.a >= b && r.t >= u) + "  " + R("low", r => !(r.a >= b && r.t >= u)));
        return string.Join("\n", o);
    }

    public static string Evaluate(string file, string modelDir)
    {
        LinearModel L(string n) { using var f = File.OpenRead(Path.Combine(modelDir, n)); return LinearModel.Load(f); }
        var tg = new Tagger(L("tagger.bin")); var ps = new DependencyParser(L("parser.bin"));
        long n = 0, tagOk = 0, uas = 0, las = 0, m = 0, hi = 0, hiOk = 0, lo = 0, loOk = 0; var core = new Dictionary<string, (int tp, int fp, int fn)>();
        foreach (var s in Read(file))
        {
            var (tm, a) = NlpPipeline.Parse(tg, ps, [.. s.W.Select(w => new Token(w, 0, w.Length))]); var t = tm.Select(x => x.Tag).ToArray();
            for (int i = 0; i < s.W.Length; i++)
            {
                n++; if (t[i] == s.T[i]) tagOk++;
                if (s.L[i] == "punct") continue;
                m++; bool u = a[i].Head == s.H[i], l = u && a[i].Label == s.L[i]; if (u) uas++; if (l) las++;
                if (a[i].Margin >= 8) { hi++; if (l) hiOk++; } else if (a[i].Margin < 2.5) { lo++; if (l) loOk++; }
                foreach (var lab in (string[])["nsubj", "obj", "root"])
                {
                    var c = core.GetValueOrDefault(lab); bool p = a[i].Label == lab, g = s.L[i] == lab;
                    if (p && g && u) c.tp++; else { if (p) c.fp++; if (g) c.fn++; }
                    core[lab] = c;
                }
            }
        }
        return $"tokens={n} tagging={100.0 * tagOk / n:F2}% UAS={100.0 * uas / m:F2}% LAS={100.0 * las / m:F2}% (punctuation excluded)\n" +
               $"high-margin arcs: {100.0 * hi / m:F1}% of arcs, {100.0 * hiOk / hi:F2}% correct; low-margin arcs: {100.0 * lo / m:F1}% of arcs, {100.0 * loOk / lo:F2}% correct\n" +
               string.Join("\n", core.Select(c => $"{c.Key}: P={100.0 * c.Value.tp / (c.Value.tp + c.Value.fp):F1} R={100.0 * c.Value.tp / (c.Value.tp + c.Value.fn):F1}"));
    }
}
