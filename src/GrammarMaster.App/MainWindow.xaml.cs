using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using GrammarMaster.App.ViewModels;
namespace GrammarMaster.App;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        // Fit small or scaled displays.
        Width = Math.Min(Width, SystemParameters.WorkArea.Width); Height = Math.Min(Height, SystemParameters.WorkArea.Height);
        SizeChanged += (_, _) => Fit(); DataContextChanged += (_, _) => { if (DataContext is ShellViewModel s) s.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(s.Scale)) Fit(); }; Fit(); };
    }
    void Fit() { if (DataContext is ShellViewModel s) s.IsNarrow = (ActualWidth > 0 ? ActualWidth : Width) / s.Scale < 760; }
    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.F && DataContext is ShellViewModel { MenuVisible: true } m) { m.IsMenuOpen = true; UpdateLayout(); }
        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.F && DataContext is ShellViewModel { ShowNavigation: true }) { QuickSearch.Focus(); QuickSearch.SelectAll(); e.Handled = true; }
        base.OnPreviewKeyDown(e);
    }
    protected override void OnClosing(CancelEventArgs e) { if (DataContext is ShellViewModel { Nav.Current: { } p } && !p.CanLeave()) e.Cancel = true; base.OnClosing(e); }
}
