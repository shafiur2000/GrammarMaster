using System.Windows;
using System.Windows.Controls;
namespace GrammarMaster.App;

/// <summary>A small note in the corner of the screen. It does not take the keyboard away from other work.</summary>
static class ReminderWindow
{
    public static bool Ask(string text)
    {
        var go = new Button { Content = "_Open GrammarMaster", Margin = new(0, 0, 10, 0) }; go.SetResourceReference(FrameworkElement.StyleProperty, "Primary"); var no = new Button { Content = "_Not today", IsCancel = true };
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new(0, 16, 0, 0) }; row.Children.Add(go); row.Children.Add(no);
        var t = new TextBlock { Text = text, FontSize = 15, TextWrapping = TextWrapping.Wrap }; var p = new StackPanel { Margin = new(22) }; p.Children.Add(t); p.Children.Add(row);
        var w = new Window { Title = "GrammarMaster reminder", Content = p, Width = 360, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize, Topmost = true, ShowActivated = false }; w.SetResourceReference(Control.BackgroundProperty, "Back"); w.SetResourceReference(Control.ForegroundProperty, "Ink");
        w.Loaded += (_, _) => { w.Left = SystemParameters.WorkArea.Right - w.ActualWidth - 16; w.Top = SystemParameters.WorkArea.Bottom - w.ActualHeight - 16; };
        // Closing this window must not end the app before the main window opens.
        var mode = Application.Current.ShutdownMode; Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown; bool yes = false; go.Click += (_, _) => { yes = true; w.Close(); }; w.ShowDialog(); Application.Current.MainWindow = null; Application.Current.ShutdownMode = mode; return yes;
    }
}
