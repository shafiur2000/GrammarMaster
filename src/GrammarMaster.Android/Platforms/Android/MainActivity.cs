using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Runtime;
namespace GrammarMaster.Android;

[Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true, LaunchMode = LaunchMode.SingleTop, ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density | ConfigChanges.Keyboard | ConfigChanges.KeyboardHidden | ConfigChanges.FontScale)]
public class MainActivity : MauiAppCompatActivity
{
    const int Request = 7301; static TaskCompletionSource<global::Android.Net.Uri?>? _answer;
    /// <summary>Opens a file picker and waits for the learner's choice; null when it was closed.</summary>
    public static Task<global::Android.Net.Uri?> Ask(Intent i)
    {
        _answer?.TrySetResult(null); _answer = new(); var a = Microsoft.Maui.ApplicationModel.Platform.CurrentActivity ?? throw new InvalidOperationException("The app is not on the screen.");
        try { a.StartActivityForResult(i, Request); } catch (ActivityNotFoundException) { throw new InvalidOperationException("This phone has no file picker."); } return _answer.Task;
    }
    protected override void OnActivityResult(int request, [GeneratedEnum] Result result, Intent? data) { base.OnActivityResult(request, result, data); if (request == Request) _answer?.TrySetResult(result == Result.Ok ? data?.Data : null); }
}

[Application]
public class MainApplication(IntPtr handle, JniHandleOwnership ownership) : MauiApplication(handle, ownership) { protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp(); }
