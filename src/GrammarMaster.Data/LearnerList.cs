using System.Text.Json;
namespace GrammarMaster.Data;

public sealed record Learner(string Id, string Name);

/// <summary>The people who use this copy of the app, and settings that they share. Each learner has a separate progress file; the first one uses the main data folder, as in version 1.0.</summary>
public sealed class LearnerList
{
    sealed record State(string Active, List<Learner> Learners, int Next, string Reminder);
    readonly string _root, _file; State _s;
    public LearnerList(string root)
    {
        _root = root; _file = Path.Combine(root, "learners.json"); _s = new("", [new("", "Main learner")], 1, "");
        try { if (File.Exists(_file) && JsonSerializer.Deserialize<State>(File.ReadAllText(_file)) is { Learners: not null } s) _s = s with { Learners = [.. s.Learners.Where(l => l is { Id: not null, Name: not null } && Valid(l.Id))], Active = s.Active ?? "", Reminder = s.Reminder ?? "" }; }
        catch (Exception e) when (e is JsonException or IOException) { }
        // Folders are the truth: a damaged list must never hide someone's progress.
        if (_s.Learners.All(l => l.Id != "")) _s.Learners.Insert(0, new("", "Main learner"));
        if (Directory.Exists(Folder)) foreach (var d in Directory.GetDirectories(Folder).Select(p => Path.GetFileName(p)!).Where(d => Valid(d) && _s.Learners.All(l => l.Id != d)).Order(StringComparer.Ordinal)) _s.Learners.Add(new(d, "Learner " + d[1..]));
        int top = _s.Learners.Where(l => l.Id != "").Select(l => int.Parse(l.Id[1..])).DefaultIfEmpty().Max(); if (_s.Next <= top) _s = _s with { Next = top + 1 };
        if (_s.Learners.All(l => l.Id != _s.Active)) _s = _s with { Active = "" };
    }
    static bool Valid(string id) => id == "" || id.Length is > 1 and < 8 && id[0] == 'p' && id[1..].All(char.IsAsciiDigit);
    string Folder => Path.Combine(_root, "learners");
    public IReadOnlyList<Learner> All => _s.Learners; public Learner Active => _s.Learners.First(l => l.Id == _s.Active);
    /// <summary>Time of the daily reminder as HH:mm, or empty.</summary>
    public string Reminder { get => _s.Reminder; set => Save(_s with { Reminder = value }); }
    public string PathOf(string id) => id == "" ? _root : Path.Combine(Folder, id);
    void Save(State s) { Directory.CreateDirectory(_root); string tmp = _file + ".tmp"; File.WriteAllText(tmp, JsonSerializer.Serialize(s)); File.Move(tmp, _file, true); _s = s; }
    static string Clean(string name) { name = string.Concat(name.Where(c => !char.IsControl(c))).Trim(); return name.Length > 40 ? name[..40] : name; }
    string Check(string name, string? self) { name = Clean(name); if (name == "") throw new ArgumentException("Type a name first."); if (_s.Learners.Any(l => l.Id != self && l.Name.Equals(name, StringComparison.CurrentCultureIgnoreCase))) throw new ArgumentException("Another learner already has this name."); return name; }
    public Learner Add(string name) { var l = new Learner("p" + _s.Next, Check(name, null)); Directory.CreateDirectory(PathOf(l.Id)); Save(_s with { Learners = [.. _s.Learners, l], Next = _s.Next + 1 }); return l; }
    public void Rename(string id, string name) { name = Check(name, id); Save(_s with { Learners = [.. _s.Learners.Select(l => l.Id == id ? l with { Name = name } : l)] }); }
    public void Activate(string id) { if (_s.Learners.All(l => l.Id != id)) throw new ArgumentException("This learner no longer exists."); Save(_s with { Active = id }); }
    /// <summary>Takes a learner off the list. The progress folder is moved to "removed" and not deleted.</summary>
    public string Remove(string id)
    {
        if (id == "" || id == _s.Active) throw new ArgumentException("The first learner and the current learner cannot be removed.");
        string to = Path.Combine(_root, "removed", $"{id}-{DateTime.Now:yyyyMMdd-HHmmss}"); Directory.CreateDirectory(Path.GetDirectoryName(to)!); Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (Directory.Exists(PathOf(id))) Directory.Move(PathOf(id), to); Save(_s with { Learners = [.. _s.Learners.Where(l => l.Id != id)] }); return to;
    }
}
