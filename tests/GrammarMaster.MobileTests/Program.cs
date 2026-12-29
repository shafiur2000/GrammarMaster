using GrammarMaster.App.Services;
using GrammarMaster.Mobile;
using GrammarMaster.MobileTests;
using Microsoft.AspNetCore.Components;

// Usage: GrammarMaster.MobileTests <repository> <data folder> [port]. Every "?data=name" address is a phone of its own.
string repo = Path.GetFullPath(args[0]), data = Path.GetFullPath(args[1]); Directory.CreateDirectory(data);
var b = WebApplication.CreateBuilder(new WebApplicationOptions { ContentRootPath = AppContext.BaseDirectory, EnvironmentName = "Development" }); b.WebHost.UseUrls($"http://127.0.0.1:{(args.Length > 2 ? args[2] : "5077")}"); b.WebHost.UseStaticWebAssets(); b.Logging.SetMinimumLevel(LogLevel.Warning);
var device = new FakeDevice(repo, data); var speech = new FakeSpeech(); Platform.Device = device; b.Services.AddRazorComponents().AddInteractiveServerComponents();
b.Services.AddScoped(p => new MobileApp(Path.Combine(data, System.Web.HttpUtility.ParseQueryString(new Uri(p.GetRequiredService<NavigationManager>().Uri).Query)["data"] ?? "default"), () => Task.FromResult(Path.Combine(repo, "database", "content.db")), _ => speech));
b.Services.AddScoped<Buttons>();
var app = b.Build(); app.UseAntiforgery(); app.MapStaticAssets(); app.MapRazorComponents<Root>().AddInteractiveServerRenderMode();
app.MapGet("/said", () => string.Join('\n', speech.Said)); app.MapGet("/kept", () => device.Kept); app.MapGet("/copied", () => device.Copied); app.MapGet("/dark/{on}", (bool on) => { device.SetDark(on); return "ok"; }); app.MapGet("/voice/{on}", (bool on) => { speech.HasVoice = on; return "ok"; });
// Android can create the screen twice while the app starts for the first time.
app.MapGet("/twice", async () => { using var phone = new MobileApp(Path.Combine(data, "twice" + Guid.NewGuid()), () => Task.FromResult(Path.Combine(repo, "database", "content.db")), _ => speech); await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Task.Run(phone.StartAsync))); return phone.Problem ?? (phone.Shell is null ? "not started" : "ok"); });
app.Run();

namespace GrammarMaster.MobileTests
{
    sealed class FakeDevice(string repo, string data) : IDevice
    {
        public string Kept = "", Copied = ""; public bool IsDark { get; private set; } public event Action? ThemeChanged; public void SetDark(bool on) { IsDark = on; ThemeChanged?.Invoke(); }
        public Task<string?> PickFile() => Task.FromResult<string?>(Kept == "" ? null : Kept);
        public Task<string?> KeepFile(string path) { Kept = Path.Combine(data, Path.GetFileName(path)); File.Copy(path, Kept, true); return Task.FromResult<string?>("Downloads"); }
        public Task Copy(string text) { Copied = text; return Task.CompletedTask; }
        public string? Shipped(string name) => File.ReadAllText(Path.Combine(repo, name.Replace("LICENSE.txt", "LICENSE"))); public void ThemeApplied(bool dark) { }
    }
    sealed class FakeSpeech : ISpeech
    {
        public List<string> Said = []; public bool HasVoice = true; public IReadOnlyList<string> Voices => HasVoice ? ["Test Voice"] : []; public string? ListenProblem => "Not on the phone.";
        public void Speak(string text, string voice, int rate) { if (!HasVoice) throw new InvalidOperationException(Platform.NoVoice); Said.Add($"{rate} {text}"); } public void Stop() { } public Task<string> ListenAsync(CancellationToken ct) => throw new NotSupportedException();
    }
    /// <summary>Lets the test script press the phone's own Back button and leave the app.</summary>
    public sealed class Buttons(MobileApp app) { [Microsoft.JSInterop.JSInvokable] public bool Back() => app.Back(); [Microsoft.JSInterop.JSInvokable] public void Pause() => app.Pause(); [Microsoft.JSInterop.JSInvokable] public void Resume() => app.Resume(); }
}
