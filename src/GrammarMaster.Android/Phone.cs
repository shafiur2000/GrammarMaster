using Android.App;
using Android.Content;
using AndroidX.Core.View;
using GrammarMaster.App.Services;
using Page = Microsoft.Maui.Controls.Page;
namespace GrammarMaster.Android;

/// <summary>What the shared interface needs from Android.</summary>
public sealed class Phone : IDevice
{
    public bool IsDark => Microsoft.Maui.Controls.Application.Current?.RequestedTheme == AppTheme.Dark; public event Action? ThemeChanged; public void ThemeHasChanged() => ThemeChanged?.Invoke();
    internal static bool? LastDark;
    public void ThemeApplied(bool dark) { LastDark = dark; MainThread.BeginInvokeOnMainThread(() => { if (Microsoft.Maui.Controls.Application.Current?.Windows.FirstOrDefault()?.Page is { } p) Paint(p, dark); }); }
    /// <summary>Gives the strips behind the status bar and the navigation bar the color of the app's own bars.</summary>
    internal static void Paint(Page page, bool dark)
    {
        string bar = dark ? "#0D1210" : "#E7EDEA"; page.BackgroundColor = Color.FromArgb(bar); if (Microsoft.Maui.ApplicationModel.Platform.CurrentActivity?.Window is not { } w) return;
        // From Android 15 on, the page itself shows behind the bars.
        if (!OperatingSystem.IsAndroidVersionAtLeast(35)) { var color = global::Android.Graphics.Color.ParseColor(bar); w.SetStatusBarColor(color); w.SetNavigationBarColor(color); }
        if (WindowCompat.GetInsetsController(w, w.DecorView) is { } c) c.AppearanceLightStatusBars = c.AppearanceLightNavigationBars = !dark;
    }

    /// <summary>The database code needs a real file, so the lessons are unpacked once after each installation or update.</summary>
    public static async Task<string> Lessons()
    {
        var c = global::Android.App.Application.Context; var info = c.PackageManager!.GetPackageInfo(c.PackageName!, 0)!; string folder = Path.Combine(FileSystem.AppDataDirectory, "shipped"), file = Path.Combine(folder, $"content-{info.LastUpdateTime}.db");
        if (File.Exists(file)) return file; Directory.CreateDirectory(folder); foreach (var old in Directory.GetFiles(folder)) File.Delete(old);
        await using (var from = await FileSystem.OpenAppPackageFileAsync("content.db")) await using (var to = File.Create(file + ".part")) await from.CopyToAsync(to);
        File.Move(file + ".part", file); return file;
    }
    public string? Shipped(string name) { try { using var r = new StreamReader(FileSystem.OpenAppPackageFileAsync(name).GetAwaiter().GetResult()); return r.ReadToEnd(); } catch (IOException) { return null; } }
    public Task Copy(string text) => Clipboard.Default.SetTextAsync(text);

    // Android's own file picker needs no permission: the app sees only the file that the learner chooses.
    static ContentResolver Files => global::Android.App.Application.Context.ContentResolver!;
    public async Task<string?> PickFile()
    {
        var i = new Intent(Intent.ActionOpenDocument); i.AddCategory(Intent.CategoryOpenable); i.SetType("*/*"); if (await MainActivity.Ask(i) is not { } uri) return null;
        string copy = Path.Combine(FileSystem.CacheDirectory, "picked"); await using (var from = Files.OpenInputStream(uri) ?? throw new IOException("The file could not be opened.")) await using (var to = File.Create(copy)) await from.CopyToAsync(to); return copy;
    }
    public async Task<string?> KeepFile(string path)
    {
        var i = new Intent(Intent.ActionCreateDocument); i.AddCategory(Intent.CategoryOpenable); i.SetType("application/octet-stream"); i.PutExtra(Intent.ExtraTitle, Path.GetFileName(path)); if (await MainActivity.Ask(i) is not { } uri) return null;
        await using (var from = File.OpenRead(path)) await using (var to = Files.OpenOutputStream(uri, "wt") ?? throw new IOException("The file could not be written.")) await from.CopyToAsync(to); return "the place that you chose";
    }
}
