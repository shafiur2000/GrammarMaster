using System.Windows;
using System.Windows.Controls;
namespace GrammarMaster.App;

/// <summary>Places two children side by side, or one above the other when there is not enough room (small windows, large text).</summary>
public sealed class SplitPanel : Panel
{
    /// <summary>Share of the width for the first child, from 0 to 1.</summary>
    public double Share { get; set; } = 0.5; public double Gap { get; set; } = 24; public double Narrow { get; set; } = 560; public double MaxFirst { get; set; } = double.PositiveInfinity;
    /// <summary>True when the children scroll by themselves and must fill the height.</summary>
    public bool Fill { get; set; }
    (Rect, Rect, Size) Plan(Size s, bool measure)
    {
        UIElement a = InternalChildren[0], b = InternalChildren[1]; bool narrow = s.Width < Narrow; double w = s.Width, h = s.Height;
        if (Fill) { if (!narrow) { double f = Math.Min(MaxFirst, (w - Gap) * Share); return (new(0, 0, f, h), new(f + Gap, 0, Math.Max(0, w - f - Gap), h), s); } double t = Math.Max(0, (h - Gap / 2) * 0.4); return (new(0, 0, w, t), new(0, t + Gap / 2, w, Math.Max(0, h - t - Gap / 2)), s); }
        double first = narrow ? w : Math.Min(MaxFirst, (w - Gap) * Share), second = narrow ? w : Math.Max(0, w - first - Gap);
        if (measure) { a.Measure(new(first, double.PositiveInfinity)); b.Measure(new(second, double.PositiveInfinity)); }
        double ha = a.DesiredSize.Height, hb = b.DesiredSize.Height; return narrow ? (new(0, 0, w, ha), new(0, ha, w, hb), new(w, ha + hb)) : (new(0, 0, first, Math.Max(ha, hb)), new(first + Gap, 0, second, Math.Max(ha, hb)), new(w, Math.Max(ha, hb)));
    }
    protected override Size MeasureOverride(Size s) { if (InternalChildren.Count != 2) throw new InvalidOperationException("SplitPanel needs two children."); if (Fill && double.IsInfinity(s.Height)) s.Height = 600; var (a, b, z) = Plan(s, true); if (Fill) { InternalChildren[0].Measure(a.Size); InternalChildren[1].Measure(b.Size); } return z; }
    protected override Size ArrangeOverride(Size s) { var (a, b, _) = Plan(s, false); InternalChildren[0].Arrange(a); InternalChildren[1].Arrange(b); return s; }
}
