using System.Collections;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
namespace GrammarMaster.App;

public abstract class OneWay : IValueConverter { public abstract object? Convert(object? v, Type t, object? p, CultureInfo c); public object ConvertBack(object? v, Type t, object? p, CultureInfo c) => throw new NotSupportedException(); }
/// <summary>Visible unless the value is true.</summary>
public sealed class HideConverter : OneWay { public override object Convert(object? v, Type t, object? p, CultureInfo c) => v is true ? Visibility.Collapsed : Visibility.Visible; }
/// <summary>Visible when there is something to show: text, a number above zero, or a non-empty list.</summary>
public sealed class HasConverter : OneWay { public override object Convert(object? v, Type t, object? p, CultureInfo c) => v switch { null => false, string s => s.Trim().Length > 0, int n => n > 0, ICollection l => l.Count > 0, _ => true } ? Visibility.Visible : Visibility.Collapsed; }
public sealed class IconConverter : OneWay { public override object? Convert(object? v, Type t, object? p, CultureInfo c) => v is string k ? Application.Current.TryFindResource(k) : null; }
/// <summary>Visible when a count is zero.</summary>
public sealed class EmptyConverter : OneWay { public static readonly EmptyConverter Instance = new(); public override object Convert(object? v, Type t, object? p, CultureInfo c) => v is 0 ? Visibility.Visible : Visibility.Collapsed; }
public sealed class NotConverter : OneWay { public static readonly NotConverter Instance = new(); public override object Convert(object? v, Type t, object? p, CultureInfo c) => v is not true; }

/// <summary>Moves the keyboard focus to an input when it appears, so that a learner can type straight away.</summary>
public static class Focus
{
    public static readonly DependencyProperty OnVisibleProperty = DependencyProperty.RegisterAttached("OnVisible", typeof(bool), typeof(Focus), new PropertyMetadata(false, (d, e) => { if (d is UIElement u && e.NewValue is true) u.IsVisibleChanged += (_, a) => { if (a.NewValue is true) u.Dispatcher.BeginInvoke(() => u.Focus(), System.Windows.Threading.DispatcherPriority.Input); }; }));
    public static void SetOnVisible(DependencyObject o, bool v) => o.SetValue(OnVisibleProperty, v); public static bool GetOnVisible(DependencyObject o) => (bool)o.GetValue(OnVisibleProperty);
}
