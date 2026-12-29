using System.Globalization;
using GrammarMaster.App.Services;
using GrammarMaster.App.ViewModels;
using GrammarMaster.Data;
using GrammarMaster.Engine;
using GrammarMaster.Engine.Nlp;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
namespace GrammarMaster.Mobile;

/// <summary>Starts the app and rebuilds it when another learner is chosen; the counterpart of App.xaml.cs in the Windows app.</summary>
/// <param name="root">Folder for the learner's data.</param>
/// <param name="content">Gives the path of the lesson database that came with the app.</param>
public sealed class MobileApp(string root, Func<Task<string>> content, Func<IServiceProvider, ISpeech> speech) : IDisposable
{
    readonly NlpPipeline _nlp = new(); string _content = ""; ServiceProvider? _services; ILogger? _log;
    public IServiceProvider Services => _services!; public ShellViewModel? Shell { get; private set; } public string? Problem { get; private set; }
    public T Get<T>() where T : notnull => Services.GetRequiredService<T>();
    /// <summary>Raised when the app is ready, has failed to start, or belongs to another learner.</summary>
    public event Action? Changed;
    /// <summary>Set by the open page when Back should close a part of the page first. Returns false when there was nothing to close.</summary>
    public Func<bool>? CloseDetail { get; set; }
    public bool PanelLarge { get; set; }

    readonly Lock _gate = new(); Task? _start;
    /// <summary>Android can create the screen twice while the app starts, so every caller waits for the same start. After a failure, the next call tries again.</summary>
    public Task StartAsync() { lock (_gate) { if (_start is null || _start.IsCompleted && Shell is null) { Problem = null; _start = OnceAsync(); } return _start; } }
    async Task OnceAsync()
    {
        await Task.Yield();
        try
        {
            var us = CultureInfo.GetCultureInfo("en-US"); CultureInfo.DefaultThreadCurrentCulture = CultureInfo.CurrentCulture = us; CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.CurrentUICulture = us;
            Directory.CreateDirectory(root); _content = await content(); await OpenAsync(); _ = Task.Run(_nlp.Warm); Platform.Device.ThemeChanged += Theme;
        }
        catch (Exception e) { Error(e); Problem = e.Message; Changed?.Invoke(); }
    }
    void Theme() => _services?.GetService<ThemeService>()?.Apply();

    async Task OpenAsync()
    {
        var learners = new LearnerList(root); var sc = new ServiceCollection();
        sc.AddLogging(b => b.SetMinimumLevel(LogLevel.Information).AddProvider(new FileLogProvider(Path.Combine(root, "logs"))));
        sc.AddSingleton(TimeProvider.System); sc.AddSingleton(p => new DataHome(root, _content, p.GetRequiredService<TimeProvider>(), p.GetRequiredService<ILoggerFactory>().CreateLogger("Data"), learners.PathOf(learners.Active.Id)));
        sc.AddSingleton<Preferences>(); sc.AddSingleton<ThemeService>(); sc.AddSingleton<Navigator>(); sc.AddSingleton<TestBuilder>(); sc.AddSingleton<StudyClock>(); sc.AddSingleton<ShellViewModel>(); sc.AddSingleton<AppContextServices>();
        sc.AddSingleton(_nlp); sc.AddSingleton<Corrector>(); sc.AddSingleton<SentenceAnalyzer>(); sc.AddSingleton<Dialogs>(); sc.AddSingleton<IDialogs>(p => p.GetRequiredService<Dialogs>());
        sc.AddSingleton(speech); sc.AddSingleton<IReminder, NoReminder>(); sc.AddSingleton(learners); sc.AddSingleton(new Reopen(ReopenAsync));
        foreach (var t in typeof(Page).Assembly.GetTypes().Where(t => t.IsSubclassOf(typeof(Page)) && !t.IsAbstract)) sc.AddTransient(t);
        var fresh = sc.BuildServiceProvider(); _log = fresh.GetRequiredService<ILoggerFactory>().CreateLogger("App"); var clock = System.Diagnostics.Stopwatch.StartNew(); _log.LogInformation("Starting");
        var notices = await Task.Run(fresh.GetRequiredService<DataHome>().Initialize);
        _services = fresh; CloseDetail = null; var shell = fresh.GetRequiredService<ShellViewModel>(); if (notices.Count > 0) shell.Notice = string.Join(" ", notices);
        shell.Learner = learners.All.Count > 1 ? learners.Active.Name : ""; Get<ThemeService>().Apply(); await shell.StartAsync(); Get<StudyClock>(); Shell = shell;
        _log.LogInformation("Ready after {Ms} ms", clock.ElapsedMilliseconds); Changed?.Invoke();
    }
    async Task ReopenAsync() { var old = _services!; Get<Navigator>().Current?.Leaving(); Get<StudyClock>().Flush(); await OpenAsync(); await old.DisposeAsync(); }

    /// <summary>The Back button of the phone. Returns false when the app should go to the background.</summary>
    public bool Back()
    {
        if (Shell is not { } s) return false;
        if (Get<Dialogs>().Open is { } ask) { ask.Answer.TrySetResult(false); return true; }
        if (s.IsMenuOpen) { s.IsMenuOpen = false; return true; }
        if (PanelLarge && s.ShowBangla) { PanelLarge = false; Changed?.Invoke(); return true; }
        if (CloseDetail?.Invoke() == true) return true;
        if (s.Nav.Current is HomePage or WelcomePage) return false;
        if (s.Nav.CanGoBack) { s.BackCommand.Execute(null); return true; }
        _ = s.StartAsync(); return true;
    }
    /// <summary>Writes unsaved text as soon as another window comes to the front.</summary>
    public void Save() { if (Shell is null) return; try { Get<Navigator>().Current?.Pausing(); } catch (Exception e) { Error(e); } }
    /// <summary>Android can end an app in the background without notice, so everything is written now.</summary>
    public void Pause() { if (Shell is null) return; try { Get<Navigator>().Current?.Pausing(); Get<ISpeech>().Stop(); var c = Get<StudyClock>(); c.Visible = false; c.Flush(); } catch (Exception e) { Error(e); } }
    public void Resume() { if (Shell is null) return; var c = Get<StudyClock>(); c.Visible = true; c.Touched(); Theme(); }
    public void Error(Exception e) => _log?.LogError(e, "Unhandled error");
    public void Dispose() { Platform.Device.ThemeChanged -= Theme; _services?.Dispose(); }
}
