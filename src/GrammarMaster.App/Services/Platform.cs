using System.IO;
using System.Windows.Threading;
namespace GrammarMaster.App.Services;

/// <summary>What the shared view models need from the system. The Android app has its own version.</summary>
public static class Platform
{
    public const string NoVoice = "Windows has no English voice installed. Add one in Windows Settings: Time & language, Speech, Manage voices, Add voices. Choose English (United States), and then restart GrammarMaster.";
    public const string SystemTheme = "Use the Windows setting", Device = "computer", Listener = "Windows";
    /// <summary>Runs the action on the interface thread, again and again, until the result is disposed.</summary>
    public static IDisposable Every(TimeSpan time, Action action) { var t = new DispatcherTimer { Interval = time }; t.Tick += (_, _) => action(); t.Start(); return new Stopper(t.Stop); }
    /// <summary>Runs the action on the interface thread when it has nothing more urgent to do.</summary>
    public static void Later(Action action) => Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, action);
    /// <returns>False when another program is using the clipboard.</returns>
    public static Task<bool> Copy(string text) { try { System.Windows.Clipboard.SetText(text); return Task.FromResult(true); } catch (System.Runtime.InteropServices.ExternalException) { return Task.FromResult(false); } }
    /// <summary>Reads a text file that came with the app, or null.</summary>
    public static string? Shipped(string name) { var f = Path.Combine(AppContext.BaseDirectory, name); return File.Exists(f) ? File.ReadAllText(f) : null; }
    sealed class Stopper(Action stop) : IDisposable { public void Dispose() => stop(); }
}
