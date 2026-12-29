using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using GrammarMaster.Data;
namespace GrammarMaster.App.Services;

public sealed class ThemeService(Preferences prefs)
{
    public bool IsDark { get; private set; }
    public void Apply()
    {
        var res = Application.Current.Resources;
        // High-contrast users keep the colors they chose in Windows.
        string name = SystemParameters.HighContrast ? "HighContrast" : (IsDark = prefs.Theme == "Dark" || prefs.Theme == "System" && SystemIsDark()) ? "Dark" : "Light";
        var dict = new ResourceDictionary { Source = new Uri($"/GrammarMaster;component/Themes/{name}.xaml", UriKind.Relative) };
        res.MergedDictionaries.RemoveAt(0); res.MergedDictionaries.Insert(0, dict);
    }
    static bool SystemIsDark()
    {
        try { return Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) is 0; }
        catch (Exception e) when (e is System.Security.SecurityException or System.IO.IOException) { return false; }
    }
}

/// <summary>Counts time only while the window is active and the learner has used the keyboard, mouse, or touch in the past two minutes.</summary>
public sealed class StudyClock : IDisposable
{
    readonly DataHome _home; readonly DispatcherTimer _timer; readonly PreProcessInputEventHandler _input; DateTime _lastInput = DateTime.UtcNow; int _pending;
    public StudyClock(DataHome home) { _home = home; _timer = new DispatcherTimer(TimeSpan.FromSeconds(5), DispatcherPriority.Background, (_, _) => Tick(), Application.Current.Dispatcher); InputManager.Current.PreProcessInput += _input = (_, e) => { if (e.StagingItem.Input is KeyEventArgs or MouseEventArgs or TouchEventArgs) _lastInput = DateTime.UtcNow; }; }
    public void Dispose() { _timer.Stop(); InputManager.Current.PreProcessInput -= _input; }
    void Tick() { if (Application.Current.MainWindow is { IsActive: true } && DateTime.UtcNow - _lastInput < TimeSpan.FromMinutes(2)) _pending += 5; if (_pending >= 30) Flush(); }
    public void Flush() { if (_pending == 0) return; _home.User.AddStudyTime(_pending); _pending = 0; }
}

public sealed class Dialogs : IDialogs
{
    public Task<string?> Open(string title, string filter) { var d = new Microsoft.Win32.OpenFileDialog { Title = title, Filter = filter, CheckFileExists = true }; return Task.FromResult(d.ShowDialog(Application.Current.MainWindow) == true ? d.FileName : null); }
    public Task<string?> Save(string title, string filter, string name) { var d = new Microsoft.Win32.SaveFileDialog { Title = title, Filter = filter, FileName = name, OverwritePrompt = true }; return Task.FromResult(d.ShowDialog(Application.Current.MainWindow) == true ? d.FileName : null); }
    public Task<bool> Confirm(string message, string action) => Task.FromResult(MessageBox.Show(message, action, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes);
    public Task<string?> Saved(string path) => Task.FromResult<string?>(path);
}

