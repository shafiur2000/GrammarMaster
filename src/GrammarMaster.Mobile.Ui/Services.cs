using GrammarMaster.Data;
namespace GrammarMaster.App.Services;

/// <summary>What the phone provides. The tests use a stand-in.</summary>
public interface IDevice
{
    bool IsDark { get; } event Action? ThemeChanged;
    /// <summary>Lets the learner pick a file and returns the path of a readable copy.</summary>
    Task<string?> PickFile();
    /// <summary>Lets the learner choose where to keep the file. Returns a description of the place, or null.</summary>
    Task<string?> KeepFile(string path);
    Task Copy(string text);
    string? Shipped(string name);
    /// <summary>Tells the system which colors surround the page.</summary>
    void ThemeApplied(bool dark);
}

/// <summary>What the shared view models need from the system. The Windows app has its own version.</summary>
public static class Platform
{
    public static IDevice Device { get; set; } = null!;
    public const string NoVoice = "This phone has no English voice that works offline. Open the phone's Settings, search for “text-to-speech,” and install the voice data for English (United States). Then restart GrammarMaster.";
    public const string SystemTheme = "Use the phone setting", Listener = "The phone";
    public static IDisposable Every(TimeSpan time, Action action)
    {
        var ui = SynchronizationContext.Current; bool stopped = false;
        var t = new Timer(_ => { if (ui is null) action(); else ui.Post(_ => { if (!stopped) action(); }, null); }, null, time, time);
        return new Stopper(() => { stopped = true; t.Dispose(); });
    }
    public static void Later(Action action) { if (SynchronizationContext.Current is { } ui) ui.Post(_ => action(), null); else action(); }
    public static async Task<bool> Copy(string text) { await Device.Copy(text); return true; }
    public static string? Shipped(string name) => Device.Shipped(name);
    sealed class Stopper(Action stop) : IDisposable { public void Dispose() => stop(); }
}

public sealed class ThemeService(Preferences prefs)
{
    public bool IsDark { get; private set; } public event Action? Changed;
    public void Apply() { IsDark = prefs.Theme == "Dark" || prefs.Theme == "System" && Platform.Device.IsDark; Platform.Device.ThemeApplied(IsDark); Changed?.Invoke(); }
}

/// <summary>Counts time only while the app is on the screen and the learner has touched it in the past two minutes.</summary>
public sealed class StudyClock : IDisposable
{
    readonly DataHome _home; readonly IDisposable _timer; DateTime _last = DateTime.UtcNow; int _pending; public bool Visible { get; set; } = true;
    public StudyClock(DataHome home) { _home = home; _timer = Platform.Every(TimeSpan.FromSeconds(5), Tick); }
    public void Touched() => _last = DateTime.UtcNow;
    void Tick() { if (Visible && DateTime.UtcNow - _last < TimeSpan.FromMinutes(2)) _pending += 5; if (_pending >= 30) Flush(); }
    public void Flush() { if (_pending == 0) return; _home.User.AddStudyTime(_pending); _pending = 0; }
    public void Dispose() => _timer.Dispose();
}

/// <summary>The daily reminder is not part of the phone app yet, and Settings does not offer it.</summary>
public sealed class NoReminder : IReminder { public Task<string?> Set(string time) => Task.FromResult<string?>("Reminders are not available on the phone."); public Task Remove() => Task.CompletedTask; }

/// <summary>A question that covers the page until it is answered.</summary>
public sealed record Ask(string Message, string Action, TaskCompletionSource<bool> Answer);
public sealed class Dialogs : IDialogs
{
    public Ask? Open { get; private set; } public event Action? Changed;
    public async Task<bool> Confirm(string message, string action)
    {
        Open?.Answer.TrySetResult(false); var a = Open = new(message, action, new()); Changed?.Invoke();
        try { return await a.Answer.Task; } finally { if (Open == a) { Open = null; Changed?.Invoke(); } }
    }
    Task<string?> IDialogs.Open(string title, string filter) => Platform.Device.PickFile();
    // The view models write to a private file first; the learner then chooses where to keep it.
    public Task<string?> Save(string title, string filter, string name) => Task.FromResult<string?>(Path.Combine(Path.GetTempPath(), name));
    public async Task<string?> Saved(string path) { try { return await Platform.Device.KeepFile(path); } finally { File.Delete(path); } }
}
