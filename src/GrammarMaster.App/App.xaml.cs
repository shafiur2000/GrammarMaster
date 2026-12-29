using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using GrammarMaster.App.Services;
using GrammarMaster.App.ViewModels;
using GrammarMaster.Data;
using GrammarMaster.Engine;
using GrammarMaster.Engine.Nlp;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Page = GrammarMaster.App.ViewModels.Page;
namespace GrammarMaster.App;

public partial class App : Application
{
    Mutex? _single, _running; ServiceProvider? _services; public IServiceProvider Services => _services!;

    /// <summary>Cleared by the UI tests, which start the app with their own data folder and dialogs.</summary>
    public static bool AutoStart { get; set; } = true;
    string _root = ""; Action<IServiceCollection>? _configure; readonly NlpPipeline _nlp = new(); // the language model is large and holds no learner data, so it outlives a change of learner

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e); if (!AutoStart) return;
        if (e.Args.Contains("--remove-reminder")) { await new Reminder().Remove(); Shutdown(); return; } // used by the uninstaller
        string root = Environment.GetEnvironmentVariable("GRAMMARMASTER_DATA") is { Length: > 0 } d ? d : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GrammarMaster");
        _running = new Mutex(false, "GrammarMaster.Running"); // lets the installer see that the app is open
        // Two copies writing to the same progress file would only confuse the learner.
        string id = "GrammarMaster-" + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(Path.GetFullPath(root).ToUpperInvariant())))[..16];
        var show = new EventWaitHandle(false, EventResetMode.AutoReset, id + "-show"); _single = new Mutex(true, id, out bool first); bool remind = e.Args.Contains("--remind"); if (!first) { if (!remind) show.Set(); Shutdown(); return; }
        if (remind && !(Reminder.Message(root, TimeProvider.System) is { } text && ReminderWindow.Ask(text))) { Shutdown(); return; }
        ThreadPool.RegisterWaitForSingleObject(show, (_, _) => Dispatcher.BeginInvoke(() => { if (MainWindow is { } w) { if (w.WindowState == WindowState.Minimized) w.WindowState = WindowState.Normal; w.Activate(); } }), null, -1, false);
        try { await StartAsync(root); }
        catch (Exception ex) { Log(ex); MessageBox.Show($"GrammarMaster could not start.\n\n{ex.Message}\n\nDetails are in the log folder:\n{Path.Combine(root, "logs")}", "GrammarMaster", MessageBoxButton.OK, MessageBoxImage.Error); Shutdown(1); }
    }

    public async Task StartAsync(string root, Action<IServiceCollection>? configure = null)
    {
        _root = root; _configure = configure;
        // The whole interface is in American English, so dates and numbers are too.
        var us = System.Globalization.CultureInfo.GetCultureInfo("en-US"); System.Globalization.CultureInfo.DefaultThreadCurrentCulture = us; System.Globalization.CultureInfo.CurrentCulture = us; System.Globalization.CultureInfo.CurrentUICulture = us;
        if (Environment.GetEnvironmentVariable("GRAMMARMASTER_SOFTWARE_RENDER") == "1") RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;
        DispatcherUnhandledException += (_, a) => { Log(a.Exception); a.Handled = true; if (MainWindow?.DataContext is ShellViewModel s) s.Notice = "Something went wrong with that action. Your saved progress is safe. Details are in the log folder."; };
        TaskScheduler.UnobservedTaskException += (_, a) => { Log(a.Exception); a.SetObserved(); }; AppDomain.CurrentDomain.UnhandledException += (_, a) => { if (a.ExceptionObject is Exception x) Log(x); };
        Microsoft.Win32.SystemEvents.UserPreferenceChanged += (_, _) => Dispatcher.BeginInvoke(() => _services?.GetService<ThemeService>()?.Apply());
        await OpenAsync(); _ = Task.Run(_nlp.Warm);
    }

    /// <summary>Saves the current learner's work and opens the learner who is now active.</summary>
    async Task ReopenAsync() { var old = _services!; old.GetRequiredService<Navigator>().Current?.Leaving(); old.GetRequiredService<StudyClock>().Flush(); await OpenAsync(); await old.DisposeAsync(); }

    async Task OpenAsync()
    {
        string root = _root; var learners = new LearnerList(root); var sc = new ServiceCollection(); sc.AddLogging(b => b.SetMinimumLevel(LogLevel.Information).AddProvider(new FileLogProvider(Path.Combine(root, "logs"))));
        sc.AddSingleton(TimeProvider.System); sc.AddSingleton(p => new DataHome(root, Path.Combine(AppContext.BaseDirectory, "content.db"), p.GetRequiredService<TimeProvider>(), p.GetRequiredService<ILoggerFactory>().CreateLogger("Data"), learners.PathOf(learners.Active.Id)));
        sc.AddSingleton<Preferences>(); sc.AddSingleton<ThemeService>(); sc.AddSingleton<Navigator>(); sc.AddSingleton<TestBuilder>(); sc.AddSingleton<StudyClock>(); sc.AddSingleton<ShellViewModel>(); sc.AddSingleton<AppContextServices>(); sc.AddSingleton(_nlp); sc.AddSingleton<Corrector>(); sc.AddSingleton<SentenceAnalyzer>();
        sc.AddSingleton<IDialogs, Dialogs>(); sc.AddSingleton<ISpeech, Speech>(); sc.AddSingleton<IPrinter, Printer>(); sc.AddSingleton<IReminder, Reminder>(); sc.AddSingleton(learners); sc.AddSingleton(new Reopen(ReopenAsync)); _configure?.Invoke(sc);
        foreach (var t in typeof(Page).Assembly.GetTypes().Where(t => t.IsSubclassOf(typeof(Page)) && !t.IsAbstract)) sc.AddTransient(t);
        // The old window content stays usable until the new learner's data is ready.
        var fresh = sc.BuildServiceProvider(); if (_services is null) _services = fresh; var log = fresh.GetRequiredService<ILoggerFactory>().CreateLogger("App"); var clock = System.Diagnostics.Stopwatch.StartNew(); log.LogInformation("Starting");
        var notices = await Task.Run(fresh.GetRequiredService<DataHome>().Initialize); _services = fresh; Services.GetRequiredService<ThemeService>().Apply();
        var shell = Services.GetRequiredService<ShellViewModel>(); if (notices.Count > 0) shell.Notice = string.Join(" ", notices);
        shell.Learner = learners.All.Count > 1 ? learners.Active.Name : ""; if (MainWindow is null) { MainWindow = new MainWindow { DataContext = shell }; MainWindow.Show(); } else MainWindow.DataContext = shell; await shell.StartAsync(); log.LogInformation("Ready after {Ms} ms", clock.ElapsedMilliseconds);
        Services.GetRequiredService<StudyClock>();
        if (learners.Reminder != "") _ = Services.GetRequiredService<IReminder>().Set(learners.Reminder); // repairs the task after an update or a moved portable folder
    }
    void Log(Exception? e) { try { _services?.GetService<ILoggerFactory>()?.CreateLogger("App").LogError(e, "Unhandled error"); } catch (ObjectDisposedException) { } }
    protected override void OnExit(ExitEventArgs e) { try { if (_services is not null) { Services.GetRequiredService<Navigator>().Current?.Leaving(); Services.GetRequiredService<StudyClock>().Flush(); } } catch (Exception x) { Log(x); } _services?.Dispose(); base.OnExit(e); }
}
