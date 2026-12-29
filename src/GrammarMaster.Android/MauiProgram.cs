using GrammarMaster.App.Services;
using GrammarMaster.Mobile;
using Microsoft.AspNetCore.Components.WebView.Maui;
using Microsoft.Extensions.Logging;
using Platform = GrammarMaster.App.Services.Platform;
namespace GrammarMaster.Android;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var phone = new Phone(); Platform.Device = phone; var b = MauiApp.CreateBuilder(); b.UseMauiApp<PhoneApp>(); b.Services.AddMauiBlazorWebView();
#if UITEST
        b.Services.AddBlazorWebViewDeveloperTools(); // lets the test script operate the app on an emulator; never in a release
#endif
        b.Services.AddSingleton(phone); b.Services.AddSingleton(new MobileApp(Path.Combine(FileSystem.AppDataDirectory, "GrammarMaster"), Phone.Lessons, p => new PhoneSpeech(p.GetRequiredService<ILoggerFactory>())));
        return b.Build();
    }
}

public sealed class PhoneApp(MobileApp host, Phone phone) : Application
{
    protected override Window CreateWindow(IActivationState? state)
    {
        var w = new Window(new MainPage(host)) { Title = "GrammarMaster" }; w.Deactivated += (_, _) => host.Save(); w.Stopped += (_, _) => host.Pause(); w.Resumed += (_, _) => host.Resume();
        RequestedThemeChanged -= Theme; RequestedThemeChanged += Theme; return w;
    }
    void Theme(object? s, AppThemeChangedEventArgs e) => phone.ThemeHasChanged();
}

public sealed class MainPage : ContentPage
{
    readonly MobileApp _host;
    public MainPage(MobileApp host)
    {
        _host = host; SafeAreaEdges = SafeAreaEdges.All; Phone.Paint(this, Phone.LastDark ?? Application.Current?.RequestedTheme == AppTheme.Dark);
        var web = new BlazorWebView { HostPage = "wwwroot/index.html" }; web.RootComponents.Add(new RootComponent { Selector = "#app", ComponentType = typeof(GrammarMaster.Mobile.App) }); Content = web;
        // The window takes the colors of its theme again while it opens, so they are set once more afterwards.
        Loaded += (_, _) => Dispatcher.Dispatch(() => Phone.Paint(this, Phone.LastDark ?? Application.Current?.RequestedTheme == AppTheme.Dark));
    }
    protected override bool OnBackButtonPressed()
    {
        // The app stays in memory, so that a half-finished test is still there afterwards.
        if (!_host.Back()) Microsoft.Maui.ApplicationModel.Platform.CurrentActivity?.MoveTaskToBack(true); return true;
    }
}
