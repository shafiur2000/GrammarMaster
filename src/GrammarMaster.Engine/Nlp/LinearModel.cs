using System.Runtime.InteropServices;
namespace GrammarMaster.Engine.Nlp;

/// <summary>Sparse multi-class averaged perceptron. Dense while training; pruned, quantized and sparse when shipped.</summary>
public sealed class LinearModel
{
    public string[] Classes { get; }
    readonly Dictionary<ulong, int> _index;
    readonly int[] _starts; readonly byte[] _cls; readonly short[] _w;

    LinearModel(string[] classes, Dictionary<ulong, int> index, int[] starts, byte[] cls, short[] w)
    { Classes = classes; _index = index; _starts = starts; _cls = cls; _w = w; }

    public static ulong Hash(int template, string a, string b = "", string c = "")
    {
        ulong h = 14695981039346656037UL ^ (ulong)template; h *= 1099511628211UL;
        foreach (char ch in a) { h ^= ch; h *= 1099511628211UL; }
        h ^= 0xFFFF; h *= 1099511628211UL;
        foreach (char ch in b) { h ^= ch; h *= 1099511628211UL; }
        h ^= 0xFFFF; h *= 1099511628211UL;
        foreach (char ch in c) { h ^= ch; h *= 1099511628211UL; }
        return h;
    }

    public void Score(ReadOnlySpan<ulong> feats, Span<float> scores)
    {
        scores.Clear();
        foreach (var f in feats)
            if (_index.TryGetValue(f, out int k))
                for (int i = _starts[k]; i < _starts[k + 1]; i++) scores[_cls[i]] += _w[i];
    }

    public void Save(Stream s)
    {
        using var gz = new System.IO.Compression.BrotliStream(s, System.IO.Compression.CompressionLevel.SmallestSize, true);
        using var w = new BinaryWriter(gz);
        w.Write(Classes.Length); foreach (var c in Classes) w.Write(c);
        w.Write(_index.Count); w.Write(_w.Length);
        foreach (var (k, i) in _index.OrderBy(p => p.Value)) { w.Write(k); w.Write((byte)(_starts[i + 1] - _starts[i])); }
        w.Write(_cls); foreach (var v in _w) w.Write(v);
    }

    public static LinearModel Load(Stream s)
    {
        using var gz = new System.IO.Compression.BrotliStream(s, System.IO.Compression.CompressionMode.Decompress);
        using var r = new BinaryReader(new BufferedStream(gz, 1 << 16));
        var classes = new string[r.ReadInt32()]; for (int i = 0; i < classes.Length; i++) classes[i] = r.ReadString();
        int n = r.ReadInt32(), m = r.ReadInt32();
        var index = new Dictionary<ulong, int>(n); var starts = new int[n + 1];
        for (int i = 0; i < n; i++) { index[r.ReadUInt64()] = i; starts[i + 1] = starts[i] + r.ReadByte(); }
        var cls = r.ReadBytes(m); var w = new short[m]; var raw = r.ReadBytes(m * 2);
        raw.AsSpan().CopyTo(MemoryMarshal.AsBytes(w.AsSpan()));
        return new(classes, index, starts, cls, w);
    }

    /// <summary>Training-time weights.</summary>
    public sealed class Trainer(string[] classes)
    {
        sealed class Row(int n) { public float[] W = new float[n]; public double[] Total = new double[n]; public int[] Stamp = new int[n]; public int Updates; }
        readonly Dictionary<ulong, Row> _rows = new(1 << 20);
        int _t;
        public string[] Classes => classes;
        public void Score(ReadOnlySpan<ulong> feats, Span<float> scores)
        {
            scores.Clear();
            foreach (var f in feats)
                if (_rows.TryGetValue(f, out var r))
                    Add(r.W, scores);
        }
        static void Add(float[] w, Span<float> scores)
        {
            int i = 0, n = System.Numerics.Vector<float>.Count;
            for (; i <= w.Length - n; i += n)
                (new System.Numerics.Vector<float>(w, i) + new System.Numerics.Vector<float>(scores[i..])).CopyTo(scores[i..]);
            for (; i < w.Length; i++) scores[i] += w[i];
        }
        public void Tick() => _t++;
        public void Update(int truth, int guess, ReadOnlySpan<ulong> feats)
        {
            if (truth == guess) return;
            foreach (var f in feats)
            {
                if (!_rows.TryGetValue(f, out var r)) _rows[f] = r = new Row(classes.Length);
                r.Updates++; Bump(r, truth, 1); Bump(r, guess, -1);
            }
        }
        void Bump(Row r, int c, float v) { r.Total[c] += (double)(_t - r.Stamp[c]) * r.W[c]; r.Stamp[c] = _t; r.W[c] += v; }
        public LinearModel Finish(int minUpdates, double prune)
        {
            var index = new Dictionary<ulong, int>(); var starts = new List<int> { 0 }; var cls = new List<byte>(); var w = new List<short>();
            foreach (var (k, r) in _rows)
            {
                if (r.Updates < minUpdates) continue;
                int before = w.Count;
                for (int c = 0; c < classes.Length; c++)
                {
                    double avg = (r.Total[c] + (double)(_t - r.Stamp[c]) * r.W[c]) / Math.Max(1, _t);
                    if (Math.Abs(avg) < prune) continue;
                    cls.Add((byte)c); w.Add((short)Math.Clamp(Math.Round(avg * 100), -32000, 32000));
                }
                if (w.Count == before) continue;
                index[k] = starts.Count - 1; starts.Add(w.Count);
            }
            return new(classes, index, [.. starts], [.. cls], [.. w]);
        }
    }
}
