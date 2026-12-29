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
    }
    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.F && DataContext is ShellViewModel { ShowNavigation: true }) { QuickSearch.Focus(); QuickSearch.SelectAll(); e.Handled = true; }
        base.OnPreviewKeyDown(e);
    }
    protected override void OnClosing(CancelEventArgs e) { if (DataContext is ShellViewModel { Nav.Current: { } p } && !p.CanLeave()) e.Cancel = true; base.OnClosing(e); }
}
