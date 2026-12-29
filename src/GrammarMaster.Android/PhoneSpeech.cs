using Android.Speech.Tts;
using GrammarMaster.App.Services;
using Microsoft.Extensions.Logging;
using Tts = Android.Speech.Tts.TextToSpeech;
using Platform = GrammarMaster.App.Services.Platform;
namespace GrammarMaster.Android;

/// <summary>The voices of the phone. Only voices that work without a connection are offered.</summary>
public sealed class PhoneSpeech(ILoggerFactory logs) : ISpeech, IDisposable
{
    readonly Lock _gate = new(); Tts? _tts; Task<bool>? _ready; Dictionary<string, Voice> _voices = [];
    sealed class Ready : Java.Lang.Object, Tts.IOnInitListener { public readonly TaskCompletionSource<bool> Done = new(TaskCreationOptions.RunContinuationsAsynchronously); public void OnInit(OperationResult status) => Done.TrySetResult(status == OperationResult.Success); }
    Task<bool> Start() { lock (_gate) { if (_ready is not null) return _ready; var r = new Ready(); try { _tts = new Tts(global::Android.App.Application.Context, r); } catch (Java.Lang.Exception e) { Warn(e); r.Done.TrySetResult(false); } return _ready = r.Done.Task; } }
    void Warn(Exception e) => logs.CreateLogger("Speech").LogWarning("Voices are not available: {Reason}", e.Message);
    /// <summary>Waits for the speech service, so it must not be called on the interface thread.</summary>
    public IReadOnlyList<string> Voices
    {
        get
        {
            if (_voices.Count > 0) return [.. _voices.Keys]; var ready = Start(); if (!ready.Wait(TimeSpan.FromSeconds(6)) || !ready.Result) return [];
            try
            {
                var all = (_tts!.Voices ?? []).Where(v => v.Locale?.Language == "en" && !v.IsNetworkConnectionRequired && v.Features?.Contains(Tts.Engine.KeyFeatureNotInstalled) != true).OrderByDescending(v => v.Locale!.Country == "US").ThenBy(v => v.Locale!.Country, StringComparer.Ordinal).ThenByDescending(v => (int)v.Quality).ThenBy(v => v.Name, StringComparer.Ordinal).ToList();
                // Android's own names look like "en-us-x-iol-local".
                var named = new Dictionary<string, Voice>(); foreach (var g in all.GroupBy(v => v.Locale!.GetDisplayCountry(Java.Util.Locale.Us!) is { Length: > 0 } c ? $"English ({c})" : "English")) { int n = 0; foreach (var v in g) named[g.Count() == 1 ? g.Key : $"{g.Key}, voice {++n}"] = v; }
                _voices = named;
            }
            catch (Java.Lang.Exception e) { Warn(e); }
            return [.. _voices.Keys];
        }
    }
    public string? ListenProblem => "Speaking practice is not part of the phone app yet.";
    public void Speak(string text, string voice, int rate)
    {
        if (_voices.Count == 0 || _tts is null) throw new InvalidOperationException(Platform.NoVoice);
        _tts.SetVoice(_voices.GetValueOrDefault(voice) ?? _voices.Values.First()); _tts.SetSpeechRate((float)Math.Pow(2, Math.Clamp(rate, -10, 10) / 6.0));
        // The service refuses text that is longer than its limit, so long texts are read paragraph by paragraph.
        var parts = text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries); for (int i = 0; i < parts.Length; i++) _tts.Speak(parts[i], i == 0 ? QueueMode.Flush : QueueMode.Add, null, $"s{i}");
    }
    public void Stop() { try { _tts?.Stop(); } catch (Java.Lang.Exception e) { Warn(e); } }
    public Task<string> ListenAsync(CancellationToken ct) => throw new InvalidOperationException(ListenProblem);
    public void Dispose() { Stop(); _tts?.Shutdown(); _tts?.Dispose(); }
}
