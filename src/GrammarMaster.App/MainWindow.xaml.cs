using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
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
        SizeChanged += (_, _) => Fit(); DataContextChanged += (_, _) => { if (DataContext is ShellViewModel s) s.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(s.Scale)) Fit(); if (e.PropertyName == nameof(s.BanglaItems)) BanglaScroll.ScrollToTop(); }; Fit(); };
    }
    void Fit()
    {
        if (DataContext is not ShellViewModel s) return; double w = (ActualWidth > 0 ? ActualWidth : Width) / s.Scale, h = (ActualHeight > 0 ? ActualHeight : Height) / s.Scale; s.IsNarrow = w < 760; bool beside = w >= 1200;
        // Beside the page when there is room, below it otherwise, and over it when the window is too low for both.
        bool over = !beside && h < 420; Grid.SetRow(BanglaPanel, beside ? 0 : over ? 1 : 2); Grid.SetRowSpan(BanglaPanel, beside ? 3 : over ? 2 : 1); Grid.SetColumn(BanglaPanel, beside ? 2 : 1);
        BanglaPanel.Width = beside ? Math.Min(420, w * 0.28) : double.NaN; BanglaPanel.Height = beside || over ? double.NaN : h * 0.42; BanglaPanel.Margin = new(0, over ? 20 : 0, 0, 0); BanglaPanel.BorderThickness = beside ? new(1, 0, 0, 0) : new(0, 1, 0, 0);
    }
    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.F && DataContext is ShellViewModel { MenuVisible: true } m) { m.IsMenuOpen = true; UpdateLayout(); }
        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.F && DataContext is ShellViewModel { ShowNavigation: true }) { QuickSearch.Focus(); QuickSearch.SelectAll(); e.Handled = true; }
        base.OnPreviewKeyDown(e);
    }
    protected override void OnClosing(CancelEventArgs e) { if (DataContext is ShellViewModel { Nav.Current: { } p } && p.CanLeave() is { IsCompletedSuccessfully: true, Result: false } /* the Windows dialogs answer before they return */) e.Cancel = true; base.OnClosing(e); }
}
