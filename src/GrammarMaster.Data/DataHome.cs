using GrammarMaster.Core;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
namespace GrammarMaster.Data;

/// <summary>Owns the learner's data folder: first-run setup, content updates, migration, backup, restore, and recovery.</summary>
/// <param name="learner">Folder of the learner's own file and backups; the data folder itself when null.</param>
public sealed class DataHome(string root, string shippedContent, TimeProvider clock, ILogger log, string? learner = null)
{
    readonly string own = learner ?? root;
    public string Root => root;
    public string BackupFolder => Path.Combine(own, "backups");
    public string PackFolder => Path.Combine(root, "packs");
    string ContentPath => Path.Combine(root, "content.db"); string UserPath => Path.Combine(own, "user.db");
    public const int KeepBackups = 7;
    public Database ContentDb { get; } = new(Path.Combine(root, "content.db"), "content");
    public Database UserDb { get; } = new(Path.Combine(learner ?? root, "user.db"), "user");
    public ContentStore Content { get; private set; } = null!;
    public UserStore User { get; private set; } = null!;

    /// <summary>Prepares both databases. Returns messages the learner should see, such as a recovery from damage.</summary>
    public List<string> Initialize()
    {
        var notices = new List<string>(); Directory.CreateDirectory(root); Directory.CreateDirectory(own); Directory.CreateDirectory(BackupFolder); Directory.CreateDirectory(PackFolder);
        PrepareUser(notices); PrepareContent(notices);
        Content = new(ContentDb); User = new(UserDb, clock); return notices;
    }

    void PrepareUser(List<string> notices)
    {
        if (File.Exists(UserPath))
        {
            var problems = UserDb.CheckIntegrity();
            if (problems.Count > 0)
            {
                log.LogError("User database is damaged: {Problems}", string.Join("; ", problems.Take(5)));
                string aside = Path.Combine(own, $"user-damaged-{Stamp()}.db"); File.Move(UserPath, aside, true); DropSidecars(UserPath);
                var good = Backups().FirstOrDefault(b => new Database(b, "user").CheckIntegrity().Count == 0);
                if (good is not null) { File.Copy(good, UserPath); notices.Add($"Your progress file was damaged. GrammarMaster restored the backup from {File.GetLastWriteTime(good):MMMM d, yyyy h:mm tt}. The damaged file was kept as {Path.GetFileName(aside)}."); }
                else notices.Add($"Your progress file was damaged and no backup was available, so a new one was created. The damaged file was kept as {Path.GetFileName(aside)}.");
            }
            else if (UserDb.CurrentVersion() is var v && v < UserDb.LatestVersion && v > 0) { Backup("before-upgrade"); log.LogInformation("Upgrading user database from format {From} to {To}", v, UserDb.LatestVersion); }
        }
        UserDb.Migrate();
        if (!Backups().Any(b => File.GetLastWriteTimeUtc(b) > clock.GetUtcNow().UtcDateTime.AddDays(-1))) Backup("auto");
    }

    static string? BuildId(string path)
    {
        try { using var c = new Database(path, "content").Open(); return c.Scalar<string?>("SELECT Value FROM ContentMeta WHERE Key='BuildId'"); }
        catch (SqliteException) { return null; }
    }
    void PrepareContent(List<string> notices)
    {
        bool damaged = File.Exists(ContentPath) && ContentDb.CheckIntegrity().Count > 0;
        if (File.Exists(ContentPath) && !damaged && BuildId(ContentPath) == BuildId(shippedContent)) return;
        if (!File.Exists(shippedContent)) throw new FileNotFoundException("The lesson database is missing from this installation. Reinstall GrammarMaster.", shippedContent);
        log.LogInformation("Installing lesson database {Build}", BuildId(shippedContent));
        string tmp = ContentPath + ".new"; File.Copy(shippedContent, tmp, true); File.SetAttributes(tmp, FileAttributes.Normal); DropSidecars(ContentPath); File.Move(tmp, ContentPath, true);
        if (damaged) notices.Add("The lesson database was damaged and has been reinstalled. Your progress was not affected.");
        foreach (var f in Directory.GetFiles(PackFolder, "*.json").Order(StringComparer.Ordinal))
        {
            var r = ContentImporter.ImportFile(ContentDb, f);
            if (!r.Accepted) { log.LogWarning("Pack {Pack} was not re-applied: {Issue}", Path.GetFileName(f), r.Issues.FirstOrDefault(i => i.IsError)); notices.Add($"The imported pack {Path.GetFileName(f)} is not compatible with the updated lessons and was not loaded."); }
        }
    }

    public ImportResult ImportPack(string file)
    {
        var r = ContentImporter.ImportFile(ContentDb, file);
        if (r.Accepted)
        {
            var id = System.Text.Json.JsonSerializer.Deserialize<ContentPack>(File.ReadAllText(file), PackJson.Options)!.PackId;
            string name = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(id)))[..16] + ".json"; // never trust the ID as a file name
            File.Copy(file, Path.Combine(PackFolder, name), true); Content.Invalidate();
        }
        log.LogInformation("Import: accepted={Ok}, topics={Topics}, questions={Questions}, issues={Issues}", r.Accepted, r.Topics, r.Questions, r.Issues.Count); return r;
    }

    /// <summary>Lessons written in the editor. They live in a content pack of their own, so an app update keeps them.</summary>
    public List<Topic> OwnLessons() { using var c = ContentDb.Open(); return [.. c.Query("SELECT Id FROM GrammarTopics WHERE PackId=$p ORDER BY Title", r => r.GetString(0), ("$p", Core.OwnLessons.PackId)).Select(Content.Topic).OfType<Topic>()]; }
    /// <summary>Checks and saves the complete list of own lessons.</summary>
    public ImportResult SaveOwnLessons(IEnumerable<Topic> lessons)
    {
        string tmp = Path.Combine(root, "own-lessons.tmp");
        try { File.WriteAllText(tmp, System.Text.Json.JsonSerializer.Serialize(Core.OwnLessons.Pack(lessons), PackJson.Options)); return ImportPack(tmp); } finally { File.Delete(tmp); }
    }

    string Stamp() => clock.GetLocalNow().ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture);
    static void DropSidecars(string p) { foreach (var x in (string[])["-wal", "-shm", "-journal"]) File.Delete(p + x); }
    public List<string> Backups() => Directory.Exists(BackupFolder) ? [.. Directory.GetFiles(BackupFolder, "*.gmbackup").OrderByDescending(File.GetLastWriteTimeUtc).ThenByDescending(x => x, StringComparer.Ordinal)] : [];

    public string Backup(string reason)
    {
        string path = Path.Combine(BackupFolder, $"grammarmaster-{Stamp()}-{reason}.gmbackup"); BackupTo(path);
        foreach (var old in Backups().Where(b => b.EndsWith("-auto.gmbackup")).Skip(KeepBackups)) File.Delete(old);
        return path;
    }
    public void BackupTo(string path)
    {
        if (Path.GetFullPath(path) == Path.GetFullPath(UserPath)) throw new IOException("Choose a different file name; this is the live progress file.");
        // SQLite writes to the data folder first: the chosen place may be a network or USB drive, and a failed copy must not damage an older backup there.
        string tmp = Path.Combine(root, $"backup-{Guid.NewGuid():N}.tmp"), part = path + ".part";
        try
        {
            using (var a = UserDb.Open()) using (var b = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = tmp, Pooling = false }.ToString())) { b.Open(); a.BackupDatabase(b); b.Exec("PRAGMA journal_mode=DELETE"); }
            File.Copy(tmp, part, true); File.Move(part, path, true); log.LogInformation("Backup written to {File}", Path.GetFileName(path));
        }
        finally { File.Delete(tmp); }
    }

    /// <summary>Replaces the current progress with a backup. The backup is fully checked first, and the current state is saved beforehand.</summary>
    public string Restore(string file)
    {
        string tmp = Path.Combine(root, "restore.tmp"); File.Copy(file, tmp, true); File.SetAttributes(tmp, FileAttributes.Normal);
        try
        {
            var d = new Database(tmp, "user"); var bad = d.CheckIntegrity();
            if (bad.Count > 0) throw new InvalidDataException("This backup is damaged and cannot be restored.");
            using (var c = d.Open()) if (c.Scalar<int>("SELECT count(*) FROM sqlite_master WHERE type='table' AND name IN ('UserProgress','UserAttempts','ApplicationSettings')") != 3) throw new InvalidDataException("This file is not a GrammarMaster backup.");
            d.Migrate(); string safety = Backup("before-restore");
            using (var c = d.Open()) { c.Exec("PRAGMA wal_checkpoint(TRUNCATE)"); c.Exec("PRAGMA journal_mode=DELETE"); }
            using (var a = d.Open()) using (var b = UserDb.Open()) a.BackupDatabase(b);
            log.LogInformation("Progress restored from {File}", Path.GetFileName(file)); return safety;
        }
        finally { File.Delete(tmp); DropSidecars(tmp); }
    }
}
