using System.Text.Json;
using Microsoft.Extensions.Logging;
namespace GrammarMaster.Data;

/// <summary>Structured local log: one JSON object per line, one file per day, kept for 14 days. Nothing leaves the computer.</summary>
public sealed class FileLogProvider : ILoggerProvider
{
    readonly string _dir; readonly Lock _gate = new(); public LogLevel Minimum { get; set; } = LogLevel.Information; public string Folder => _dir;
    public FileLogProvider(string dir)
    {
        _dir = dir; Directory.CreateDirectory(dir);
        foreach (var f in Directory.GetFiles(dir, "grammarmaster-*.log")) if (File.GetLastWriteTimeUtc(f) < DateTime.UtcNow.AddDays(-14)) try { File.Delete(f); } catch (IOException) { }
    }
    public ILogger CreateLogger(string category) => new Logger(this, category);
    public void Dispose() { }
    void Write(object line) { try { lock (_gate) File.AppendAllText(Path.Combine(_dir, $"grammarmaster-{DateTime.Now:yyyyMMdd}.log"), JsonSerializer.Serialize(line) + "\n"); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } }
    sealed class Logger(FileLogProvider p, string cat) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel l) => l >= p.Minimum && l != LogLevel.None;
        public void Log<TState>(LogLevel l, EventId id, TState state, Exception? ex, Func<TState, Exception?, string> f) { if (IsEnabled(l)) p.Write(new { time = DateTime.UtcNow, level = l.ToString(), source = cat, message = f(state, ex), error = ex?.ToString() }); }
    }
}
