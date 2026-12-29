using System.Speech.Recognition;
using System.Speech.Synthesis;
using Microsoft.Extensions.Logging;
namespace GrammarMaster.App.Services;

/// <summary>Windows voices and Windows speech recognition. Both work on this computer without a connection.</summary>
public interface ISpeech
{
    /// <summary>Names of the installed English voices. Empty when there is none.</summary>
    IReadOnlyList<string> Voices { get; }
    /// <summary>Why listening to the learner is not possible, or null when it is.</summary>
    string? ListenProblem { get; }
    /// <param name="rate">−10 (slowest) to 10 (fastest); 0 is normal.</param>
    void Speak(string text, string voice, int rate); void Stop();
    /// <summary>Records one sentence and returns the words that Windows recognized, or an empty string for silence.</summary>
    Task<string> ListenAsync(CancellationToken ct);
}

public sealed class Speech(ILoggerFactory logs) : ISpeech, IDisposable
{
    readonly Lock _gate = new(); SpeechSynthesizer? _voice; bool _tried; IReadOnlyList<string> _names = []; RecognizerInfo? _ear; bool _earTried; string? _earProblem;
    public const string NoVoice = "Windows has no English voice installed. Add one in Windows Settings: Time & language, Speech, Manage voices, Add voices. Choose English (United States), and then restart GrammarMaster.";
    // Windows raises many different exception types when a speech part is missing or broken, and none of them may stop the app.
    void Start()
    {
        lock (_gate)
        {
            if (_tried) return; _tried = true;
            try { var s = new SpeechSynthesizer(); s.SetOutputToDefaultAudioDevice(); _names = [.. s.GetInstalledVoices().Where(v => v.Enabled && v.VoiceInfo.Culture.TwoLetterISOLanguageName == "en").OrderByDescending(v => v.VoiceInfo.Culture.Name == "en-US").Select(v => v.VoiceInfo.Name)]; _voice = s; }
            catch (Exception e) { logs.CreateLogger("Speech").LogWarning("Voices are not available: {Reason}", e.Message); }
        }
    }
    public IReadOnlyList<string> Voices { get { Start(); return _names; } }
    public void Speak(string text, string voice, int rate)
    {
        Start(); if (_voice is null || _names.Count == 0) throw new InvalidOperationException(NoVoice);
        lock (_gate) { _voice.SpeakAsyncCancelAll(); _voice.SelectVoice(_names.Contains(voice) ? voice : _names[0]); _voice.Rate = Math.Clamp(rate, -10, 10); _voice.SpeakAsync(text); }
    }
    public void Stop() { try { _voice?.SpeakAsyncCancelAll(); } catch (Exception e) { logs.CreateLogger("Speech").LogWarning("Stopping failed: {Reason}", e.Message); } }
    public string? ListenProblem
    {
        get
        {
            lock (_gate)
            {
                if (_earTried) return _earProblem; _earTried = true;
                try { _ear = SpeechRecognitionEngine.InstalledRecognizers().Where(r => r.Culture.TwoLetterISOLanguageName == "en").OrderByDescending(r => r.Culture.Name == "en-US").FirstOrDefault(); }
                catch (Exception e) { logs.CreateLogger("Speech").LogWarning("Recognition is not available: {Reason}", e.Message); }
                return _earProblem = _ear is null ? "Windows speech recognition for English is not installed on this computer. You can still listen to each sentence and repeat it. To add recognition, open Windows Settings: Time & language, Language & region, English (United States), Language options, and install the speech features." : null;
            }
        }
    }
    public async Task<string> ListenAsync(CancellationToken ct)
    {
        if (ListenProblem is { } p) throw new InvalidOperationException(p); Stop();
        using var e = new SpeechRecognitionEngine(_ear!); e.LoadGrammar(new DictationGrammar());
        try { e.SetInputToDefaultAudioDevice(); } catch (Exception x) when (x is InvalidOperationException or System.Runtime.InteropServices.COMException) { throw new InvalidOperationException("No microphone was found. Connect one, and allow apps to use it in Windows Settings: Privacy & security, Microphone."); }
        return await Hear(e, ct);
    }
    /// <summary>Also used by the tests, which give the engine a recorded sentence in place of a microphone.</summary>
    /// <returns>The words as they were spoken. Result.Text would turn "nine in the morning" into "9:00 AM."</returns>
    public static async Task<string> Hear(SpeechRecognitionEngine e, CancellationToken ct)
    {
        e.InitialSilenceTimeout = TimeSpan.FromSeconds(6); e.EndSilenceTimeout = TimeSpan.FromSeconds(1.2); e.EndSilenceTimeoutAmbiguous = TimeSpan.FromSeconds(1.5); e.BabbleTimeout = TimeSpan.FromSeconds(20);
        var done = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        e.RecognizeCompleted += (_, a) => { if (a.Error is not null) done.TrySetException(a.Error); else if (a.Cancelled) done.TrySetCanceled(); else done.TrySetResult(a.Result is { } r ? string.Join(' ', r.Words.Select(w => w.LexicalForm)) : ""); };
        using var stop = ct.Register(e.RecognizeAsyncCancel); e.RecognizeAsync(RecognizeMode.Single); return await done.Task;
    }
    public void Dispose() { Stop(); try { _voice?.Dispose(); } catch (Exception) { } }
}
