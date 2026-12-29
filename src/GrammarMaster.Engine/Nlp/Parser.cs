namespace GrammarMaster.Engine.Nlp;

public sealed record Arc(int Head, string Label, float Margin);

/// <summary>Arc-hybrid transition parser trained with a dynamic oracle (after Goldberg and Nivre). Token indexes are 1-based; 0 is the root.</summary>
public sealed class DependencyParser(LinearModel model)
{
    public const int FeatureCount = 46;

    public Arc[] Parse(string[] words, string[] tags)
    {
        var st = new State(words, tags); var feats = new ulong[FeatureCount]; Span<float> scores = stackalloc float[model.Classes.Length];
        while (!st.Done)
        {
            Features(st, feats); model.Score(feats, scores);
            // "me", "him", "us", and "them" are never the subject of a finite verb that follows directly ("the book you lent me was ...").
            int top = st.Stack.Count > 0 ? st.Stack[^1] : 0; bool objective = top > 0 && top < st.N && st.W[top] is "me" or "him" or "us" or "them" && st.T[Math.Min(top + 1, st.N)] is "VBD" or "VBZ" or "VBP" or "MD";
            int best = -1; float second = float.MinValue;
            for (int c = 0; c < scores.Length; c++)
            {
                if (!st.Valid(Kind(model.Classes[c])) || objective && model.Classes[c].StartsWith("L:nsubj", StringComparison.Ordinal)) continue;
                if (best < 0 || scores[c] > scores[best]) { if (best >= 0) second = scores[best]; best = c; }
                else if (scores[c] > second) second = scores[c];
            }
            st.Apply(model.Classes[best], second == float.MinValue ? 99 : (scores[best] - second) / 100f);
        }
        return st.Result();
    }

    public static char Kind(string cls) => cls[0];

    public sealed class State
    {
        public readonly string[] W, T; public readonly int N;
        public readonly List<int> Stack = []; public int B = 1;
        public readonly int[] Head, L1, L2, R1, R2, LN, RN; public readonly string[] Label; readonly float[] _m;
        public State(string[] words, string[] tags)
        {
            N = words.Length; W = new string[N + 1]; T = new string[N + 1]; W[0] = "<root>"; T[0] = "ROOT";
            for (int i = 0; i < N; i++) { W[i + 1] = words[i].ToLowerInvariant().Replace('’', '\''); T[i + 1] = tags[i]; }
            Head = new int[N + 1]; Array.Fill(Head, -1); L1 = new int[N + 1]; L2 = new int[N + 1]; R1 = new int[N + 1]; R2 = new int[N + 1]; LN = new int[N + 1]; RN = new int[N + 1]; Label = new string[N + 1]; Array.Fill(Label, ""); _m = new float[N + 1];
        }
        // S = shift, L = left arc (buffer front governs stack top), R = right arc (second on stack governs top)
        public bool Done => B > N && Stack.Count == 0;
        public bool Valid(char k) => k switch { 'S' => B <= N, 'L' => Stack.Count > 0 && B <= N, _ => Stack.Count > 1 || (Stack.Count == 1 && B > N) };
        public void Apply(string cls, float margin = 0)
        {
            if (cls[0] == 'S') { Stack.Add(B++); return; }
            int s = Stack[^1]; Stack.RemoveAt(Stack.Count - 1);
            int h = cls[0] == 'L' ? B : Stack.Count > 0 ? Stack[^1] : 0;
            Head[s] = h; Label[s] = h == 0 ? "root" : cls[2..]; _m[s] = margin;
            if (s < h) { L2[h] = L1[h]; L1[h] = s; LN[h]++; } else { R2[h] = R1[h]; R1[h] = s; RN[h]++; }
        }
        public Arc[] Result()
        {
            var r = new Arc[N];
            for (int i = 1; i <= N; i++) r[i - 1] = new(Head[i], Label[i] == "root" && Head[i] != 0 ? "dep" : Label[i], _m[i]);
            return r;
        }
    }

    public static void Features(State s, ulong[] f)
    {
        int n = s.Stack.Count, s0 = n > 0 ? s.Stack[^1] : -1, s1 = n > 1 ? s.Stack[^2] : -1, s2 = n > 2 ? s.Stack[^3] : -1, b0 = s.B <= s.N ? s.B : -1, b1 = s.B + 1 <= s.N ? s.B + 1 : -1, b2 = s.B + 2 <= s.N ? s.B + 2 : -1;
        string W(int i) => i < 0 ? "-" : s.W[i]; string T(int i) => i < 0 ? "-" : s.T[i]; string D(int i) => i <= 0 ? "-" : s.Label[i];
        int LC(int i) => i < 0 ? -1 : s.L1[i] is 0 ? -1 : s.L1[i]; int RC(int i) => i < 0 ? -1 : s.R1[i] is 0 ? -1 : s.R1[i];
        int LC2(int i) => i < 0 ? -1 : s.L2[i] is 0 ? -1 : s.L2[i]; int RC2(int i) => i < 0 ? -1 : s.R2[i] is 0 ? -1 : s.R2[i];
        string dist = s0 < 0 || b0 < 0 ? "-" : Math.Min(5, b0 - s0).ToString(), ds = s1 < 0 ? "-" : Math.Min(5, s0 - s1).ToString();
        string vl0 = s0 < 0 ? "-" : Math.Min(3, s.LN[s0]).ToString(), vr0 = s0 < 0 ? "-" : Math.Min(3, s.RN[s0]).ToString(), vlb = b0 < 0 ? "-" : Math.Min(3, s.LN[b0]).ToString(), vr1 = s1 < 0 ? "-" : Math.Min(3, s.RN[s1]).ToString();
        int k = 0;
        void A(string a, string b = "", string c = "") { f[k] = LinearModel.Hash(100 + k, a, b, c); k++; }
        A("bias"); A(W(s0)); A(T(s0)); A(W(s0), T(s0)); A(W(s1)); A(T(s1)); A(W(s1), T(s1)); A(W(b0)); A(T(b0)); A(W(b0), T(b0)); A(W(b1)); A(T(b1)); A(T(b2)); A(W(b2)); A(T(s2));
        A(W(s0), W(b0)); A(T(s0), T(b0)); A(W(s0), T(b0)); A(T(s0), W(b0)); A(T(s1), T(s0)); A(W(s1), T(s0)); A(T(s1), W(s0)); A(W(s1), W(s0));
        A(T(s0), T(b0), T(b1)); A(T(s1), T(s0), T(b0)); A(T(s2), T(s1), T(s0)); A(T(b0), T(b1), T(b2));
        A(T(s0), T(LC(s0)), T(RC(s0))); A(T(s1), T(RC(s1)), T(s0)); A(T(s0), T(LC(b0)), T(b0)); A(D(LC(s0)), D(RC(s0)), T(s0)); A(D(LC(s1)), D(RC(s1)), T(s1)); A(D(LC(b0)), T(b0)); A(D(LC2(s0)), D(LC(s0)), T(s0)); A(D(RC2(s0)), D(RC(s0)), T(s0));
        A(T(s0), T(b0), dist); A(T(s1), T(s0), ds); A(W(s0), vl0, vr0); A(T(s0), vl0, vr0); A(T(b0), vlb); A(T(s1), vr1); A(W(RC(s0)), T(s0)); A(W(LC(s0)), T(s0)); A(W(LC(b0)), T(b0)); A(W(s1), vr1, T(s0)); A(D(RC(s1)), T(s1), T(s0));
        if (k != FeatureCount) throw new InvalidOperationException($"Feature count {k}");
    }
}
