using System.Diagnostics;
using GrammarMaster.Data;
namespace GrammarMaster.App.Services;

/// <summary>The optional daily reminder. Windows Task Scheduler starts the app with --remind, so nothing runs in the background.</summary>
public interface IReminder { /// <returns>A problem in plain words, or null.</returns>
    Task<string?> Set(string time); Task Remove(); }
public sealed class Reminder : IReminder
{
    // Task names are shared by all accounts on a computer.
    static string Name => $"GrammarMaster reminder ({string.Concat(Environment.UserName.Where(char.IsLetterOrDigit))})";
    static async Task<(int Code, string Error)> Run(params string[] args)
    {
        var i = new ProcessStartInfo(System.IO.Path.Combine(Environment.SystemDirectory, "schtasks.exe")) { CreateNoWindow = true, UseShellExecute = false, RedirectStandardError = true, RedirectStandardOutput = true }; foreach (var a in args) i.ArgumentList.Add(a);
        using var p = Process.Start(i)!; var o = p.StandardOutput.ReadToEndAsync(); var e = await p.StandardError.ReadToEndAsync(); await o; await p.WaitForExitAsync(); return (p.ExitCode, e.Trim());
    }
    public async Task<string?> Set(string time)
    {
        try { var (c, e) = await Run("/Create", "/F", "/SC", "DAILY", "/ST", time, "/TN", Name, "/TR", $"\"{Environment.ProcessPath}\" --remind"); return c == 0 ? null : $"Windows did not accept the reminder. {e}"; }
        catch (System.ComponentModel.Win32Exception) { return "The Windows Task Scheduler is not available on this computer."; }
    }
    public async Task Remove() { try { await Run("/Delete", "/F", "/TN", Name); } catch (System.ComponentModel.Win32Exception) { } }

    /// <summary>The text to show, or null when today's goal is already met.</summary>
    public static string? Message(string root, TimeProvider clock)
    {
        try
        {
            var l = new LearnerList(root); string file = System.IO.Path.Combine(l.PathOf(l.Active.Id), "user.db"); if (!System.IO.File.Exists(file)) return "It is time for a little English.";
            var u = new UserStore(new Database(file, "user"), clock); int goal = int.TryParse(u.Setting("DailyGoal"), out var g) ? g : 15, done = u.Stats().SecondsByDay.GetValueOrDefault(DateOnly.FromDateTime(clock.GetLocalNow().DateTime)) / 60;
            if (done >= goal) return null; int due = u.Reviews(true).Count;
            return (done == 0 ? $"Your goal for today is {goal} minutes of English." : $"You have studied {done} of {goal} minutes today.") + (due > 0 ? $" {due} topic{(due == 1 ? " is" : "s are")} ready for review." : "");
        }
        catch (Microsoft.Data.Sqlite.SqliteException) { return "It is time for a little English."; }
    }
}
