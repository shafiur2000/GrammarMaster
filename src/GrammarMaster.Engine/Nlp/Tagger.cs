namespace GrammarMaster.Engine.Nlp;

/// <summary>Greedy averaged-perceptron part-of-speech tagger producing Penn Treebank tags.</summary>
public sealed class Tagger(LinearModel model)
{
    public (string Tag, float Margin)[] Tag(IReadOnlyList<Token> toks)
    {
        var words = toks.Select(t => t.Text.Replace('’', '\'')).ToArray();
        var result = new (string, float)[words.Length];
        Span<float> scores = stackalloc float[model.Classes.Length];
        var feats = new ulong[FeatureCount]; string p1 = "<s>", p2 = "<s>";
        for (int i = 0; i < words.Length; i++)
        {
            Features(words, i, p1, p2, feats); model.Score(feats, scores);
            int best = 0; float second = float.MinValue;
            for (int c = 1; c < scores.Length; c++) if (scores[c] > scores[best]) best = c;
            for (int c = 0; c < scores.Length; c++) if (c != best && scores[c] > second) second = scores[c];
            result[i] = (model.Classes[best], (scores[best] - second) / 100f);
            p2 = p1; p1 = model.Classes[best];
        }
        return result;
    }

    public const int FeatureCount = 22;
    static string Norm(string[] w, int i) => i < 0 ? "<s>" : i >= w.Length ? "</s>" : char.IsDigit(w[i][0]) ? "#" + w[i].Length : w[i].ToLowerInvariant();
    static string Suf(string s, int n) => s.Length <= n ? s : s[^n..];
    static string Shape(string w, int i)
    {
        bool up = char.IsUpper(w[0]), all = w.Length > 1 && w.All(c => !char.IsLower(c)), dig = w.Any(char.IsDigit), hy = w.Contains('-');
        return $"{(up ? 'U' : 'l')}{(all ? 'A' : 'a')}{(dig ? 'D' : 'd')}{(hy ? 'H' : 'h')}{(i == 0 ? '0' : '1')}";
    }

    public static void Features(string[] w, int i, string p1, string p2, ulong[] f)
    {
        string c = Norm(w, i), l1 = Norm(w, i - 1), l2 = Norm(w, i - 2), r1 = Norm(w, i + 1), r2 = Norm(w, i + 2), sh = Shape(w[i], i);
        int k = 0;
        f[k++] = LinearModel.Hash(0, "bias"); f[k++] = LinearModel.Hash(1, c); f[k++] = LinearModel.Hash(2, Suf(c, 3)); f[k++] = LinearModel.Hash(3, Suf(c, 2));
        f[k++] = LinearModel.Hash(4, c[..1], sh); f[k++] = LinearModel.Hash(5, sh); f[k++] = LinearModel.Hash(6, p1); f[k++] = LinearModel.Hash(7, p2);
        f[k++] = LinearModel.Hash(8, p1, p2); f[k++] = LinearModel.Hash(9, p1, c); f[k++] = LinearModel.Hash(10, l1); f[k++] = LinearModel.Hash(11, Suf(l1, 3));
        f[k++] = LinearModel.Hash(12, l2); f[k++] = LinearModel.Hash(13, r1); f[k++] = LinearModel.Hash(14, Suf(r1, 3)); f[k++] = LinearModel.Hash(15, r2);
        f[k++] = LinearModel.Hash(16, c, r1); f[k++] = LinearModel.Hash(17, l1, c); f[k++] = LinearModel.Hash(18, p1, Suf(c, 3)); f[k++] = LinearModel.Hash(19, Suf(c, 4), sh);
        f[k++] = LinearModel.Hash(20, p1, r1); f[k++] = LinearModel.Hash(21, p1, p2, c);
    }
}
