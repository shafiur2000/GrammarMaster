using System.Text.Json;
using GrammarMaster.Core;
using Microsoft.Data.Sqlite;
namespace GrammarMaster.Data;

public sealed record ImportResult(bool Accepted, List<ValidationIssue> Issues, int Topics, int Questions);

/// <summary>Writes validated content packs. A pack is applied completely or not at all, and the user database is never touched.</summary>
public static class ContentImporter
{
    public const long MaxFileBytes = 64 * 1024 * 1024;

    public static void BuildFresh(string path, ContentPack pack)
    {
        if (File.Exists(path)) File.Delete(path);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var db = new Database(path, "content"); db.Migrate(); Import(db, pack);
        using var c = db.Open();
        var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(pack, PackJson.Options)))[..16];
        c.Exec("INSERT INTO ContentMeta VALUES('BuildId',$h)", ("$h", $"{pack.Version}-{hash}"));
        c.Exec("INSERT INTO SearchIndex(SearchIndex) VALUES('optimize')"); c.Exec("ANALYZE"); c.Exec("VACUUM");
    }

    public static ImportResult ImportFile(Database db, string file)
    {
        ImportResult Reject(string m) => new(false, [new(true, Path.GetFileName(file), m)], 0, 0);
        var info = new FileInfo(file);
        if (!info.Exists) return Reject("File not found"); if (info.Length > MaxFileBytes) return Reject("File is larger than 64 MB");
        ContentPack? pack;
        try { using var s = info.OpenRead(); pack = JsonSerializer.Deserialize<ContentPack>(s, PackJson.Options); }
        catch (JsonException e) { return Reject($"Not a valid content pack: {e.Message}"); }
        if (pack is null) return Reject("The file is empty");
        try { return Import(db, pack); } catch (NullReferenceException) { return Reject("A required list or value is null"); }
    }

    public static ImportResult Import(Database db, ContentPack p)
    {
        using var c = db.Open();
        HashSet<string> Ids(string sql) => [.. c.Query(sql, r => r.GetString(0), ("$p", p.PackId))];
        var issues = PackValidator.Validate(p, Ids("SELECT Id FROM GrammarTopics WHERE PackId<>$p"), Ids("SELECT Id FROM GrammarDomains"), Ids("SELECT Id FROM GrammarSources"));
        var foreign = Ids("SELECT Id FROM GrammarTopics WHERE PackId<>$p");
        foreach (var t in p.Topics.Where(t => foreign.Contains(t.Id))) issues.Add(new(true, t.Id, "This topic ID belongs to another pack"));
        if (issues.Any(i => i.IsError)) return new(false, issues, 0, 0);
        try
        {
            using var tx = c.BeginTransaction(); c.Exec("PRAGMA defer_foreign_keys=ON");
            Write(c, p); tx.Commit();
        }
        catch (SqliteException e) { issues.Add(new(true, p.PackId, "The database rejected the pack: " + e.Message)); return new(false, issues, 0, 0); }
        return new(true, issues, p.Topics.Count, p.Topics.Sum(t => t.Questions.Count));
    }

    static void Write(SqliteConnection c, ContentPack p)
    {
        c.Exec("INSERT INTO ContentPacks VALUES($i,$v,$t,$d) ON CONFLICT(PackId) DO UPDATE SET Version=excluded.Version,Title=excluded.Title,ImportedUtc=excluded.ImportedUtc", ("$i", p.PackId), ("$v", p.Version), ("$t", p.Title), ("$d", DateTime.UtcNow.ToString("O")));
        var keep = p.Topics.Select(t => t.Id).ToHashSet();
        foreach (var old in c.Query("SELECT Id FROM GrammarTopics WHERE PackId=$p", r => r.GetString(0), ("$p", p.PackId)))
        {
            c.Exec("DELETE FROM SearchIndex WHERE TopicId=$t", ("$t", old));
            foreach (var tab in (string[])["GrammarRules", "Exercises", "Lessons", "TopicPrerequisites", "TopicRelations", "TopicSources"]) c.Exec($"DELETE FROM {tab} WHERE TopicId=$t", ("$t", old));
            if (!keep.Contains(old)) c.Exec("DELETE FROM GrammarTopics WHERE Id=$t", ("$t", old));
        }
        foreach (var s in p.Sources) c.Exec("INSERT INTO GrammarSources VALUES($i,$t,$k,$l,$u,$n) ON CONFLICT(Id) DO UPDATE SET Title=excluded.Title,Kind=excluded.Kind,License=excluded.License,Url=excluded.Url,UsageNote=excluded.UsageNote", ("$i", s.Id), ("$t", s.Title), ("$k", s.Kind), ("$l", s.License), ("$u", s.Url), ("$n", s.Use));
        foreach (var d in p.Domains) c.Exec("INSERT INTO GrammarDomains VALUES($i,$n,$t,$pn,$p) ON CONFLICT(Id) DO UPDATE SET Number=excluded.Number,Title=excluded.Title,PartNumber=excluded.PartNumber,Part=excluded.Part", ("$i", d.Id), ("$n", d.Number), ("$t", d.Title), ("$pn", d.PartNumber), ("$p", d.Part));
        int ord = 0;
        foreach (var t in p.Topics)
        {
            c.Exec("INSERT OR IGNORE INTO GrammarCategories(DomainId,Title) VALUES($d,$t)", ("$d", t.DomainId), ("$t", t.Category));
            long cat = c.Scalar<long>("SELECT Id FROM GrammarCategories WHERE DomainId=$d AND Title=$t", ("$d", t.DomainId), ("$t", t.Category));
            c.Exec("INSERT INTO GrammarTopics VALUES($i,$c,$p,$t,$l,$d,$o,$v) ON CONFLICT(Id) DO UPDATE SET CategoryId=excluded.CategoryId,Title=excluded.Title,Level=excluded.Level,Difficulty=excluded.Difficulty,SortOrder=excluded.SortOrder,Verification=excluded.Verification", ("$i", t.Id), ("$c", cat), ("$p", p.PackId), ("$t", t.Title), ("$l", t.Level), ("$d", t.Difficulty), ("$o", t.Order), ("$v", t.Verification));
            c.Exec("INSERT INTO Lessons VALUES($t,$i,$o,$a,$r)", ("$t", t.Id), ("$i", t.Introduction), ("$o", string.Join('\n', t.Objectives)), ("$a", t.Application), ("$r", t.Revision));
            foreach (var x in t.Prerequisites) c.Exec("INSERT INTO TopicPrerequisites VALUES($a,$b)", ("$a", t.Id), ("$b", x));
            ord = 0; foreach (var x in t.Related.Distinct()) c.Exec("INSERT INTO TopicRelations VALUES($a,$b,$o)", ("$a", t.Id), ("$b", x), ("$o", ord++));
            foreach (var x in t.Sources.Distinct()) c.Exec("INSERT INTO TopicSources VALUES($a,$b)", ("$a", t.Id), ("$b", x));
            Index(c, "topic", t.Id, t, t.Title, string.Join('\n', t.Objectives.Prepend(t.Introduction).Append(t.Category)));
            int ro = 0;
            foreach (var r in t.Rules)
            {
                c.Exec("INSERT INTO GrammarRules VALUES($i,$t,$o,$n,$s,$x,$p,$g,$v)", ("$i", r.Id), ("$t", t.Id), ("$o", ro++), ("$n", r.Title), ("$s", r.Status.ToString()), ("$x", r.Statement), ("$p", r.Pattern), ("$g", r.Register), ("$v", r.Variation));
                int o = 0; foreach (var x in r.SubRules) c.Exec("INSERT INTO GrammarSubRules VALUES($i,$r,$o,$t)", ("$i", x.Id), ("$r", r.Id), ("$o", o++), ("$t", x.Text));
                o = 0; foreach (var x in r.Exceptions) c.Exec("INSERT INTO GrammarExceptions VALUES($i,$r,$o,$t)", ("$i", x.Id), ("$r", r.Id), ("$o", o++), ("$t", x.Text));
                o = 0; foreach (var x in r.Examples) c.Exec("INSERT INTO GrammarExamples VALUES($i,$r,$o,$k,$t,$n)", ("$i", x.Id), ("$r", r.Id), ("$o", o++), ("$k", x.Kind.ToString()), ("$t", x.Text), ("$n", x.Note));
                o = 0; foreach (var x in r.Mistakes) c.Exec("INSERT INTO GrammarMistakes VALUES($i,$r,$o,$w,$c,$y,$s)", ("$i", x.Id), ("$r", r.Id), ("$o", o++), ("$w", x.Wrong), ("$c", x.Right), ("$y", x.Why), ("$s", (int)x.Kind));
                Index(c, "rule", r.Id, t, r.Title, string.Join('\n', new[] { r.Statement, r.Pattern, r.Register, r.Variation }.Concat(r.SubRules.Select(x => x.Text)).Concat(r.Exceptions.Select(x => x.Text)).OfType<string>()));
                Index(c, "example", r.Id, t, r.Title, string.Join('\n', r.Examples.Select(x => x.Text).Concat(r.Mistakes.Select(m => m.Right))));
            }
            string ex = t.Id + "-practice"; c.Exec("INSERT INTO Exercises VALUES($i,$t,$n)", ("$i", ex), ("$t", t.Id), ("$n", "Practice: " + t.Title));
            foreach (var q in t.Questions)
            {
                c.Exec("INSERT INTO Questions VALUES($i,$e,$t,$r,$f,$l,$d,$p,$s)", ("$i", q.Id), ("$e", ex), ("$t", t.Id), ("$r", q.RuleId), ("$f", q.Format.ToString()), ("$l", q.Level), ("$d", q.Difficulty), ("$p", q.Prompt), ("$s", q.Points));
                int o = 0; foreach (var x in q.Options) c.Exec("INSERT INTO AnswerOptions VALUES($q,'option',$o,$t)", ("$q", q.Id), ("$o", o++), ("$t", x));
                o = 0; foreach (var x in q.Answers) c.Exec("INSERT INTO AnswerOptions VALUES($q,'answer',$o,$t)", ("$q", q.Id), ("$o", o++), ("$t", x));
                c.Exec("INSERT INTO AnswerExplanations VALUES($q,$t)", ("$q", q.Id), ("$t", q.Explanation));
            }
        }
        ord = 0;
        foreach (var e in p.Index)
        {
            c.Exec("INSERT INTO IndexEntries VALUES($i,$d,$t,$s,$o) ON CONFLICT(Id) DO UPDATE SET Title=excluded.Title,Status=excluded.Status,SortOrder=excluded.SortOrder", ("$i", e.Id), ("$d", e.DomainId), ("$t", e.Title), ("$s", e.Status.ToString()), ("$o", ord++));
            c.Exec("DELETE FROM IndexEntryTopics WHERE EntryId=$e", ("$e", e.Id));
            foreach (var t in e.Topics) c.Exec("INSERT INTO IndexEntryTopics VALUES($e,$t)", ("$e", e.Id), ("$t", t));
        }
        foreach (var t in p.Terms)
        {
            c.Exec("DELETE FROM SearchIndex WHERE Kind='term' AND RefId=$i", ("$i", t.Id));
            c.Exec("INSERT INTO Terms VALUES($i,$n,$d,$e,$s,$t) ON CONFLICT(Id) DO UPDATE SET Name=excluded.Name,Definition=excluded.Definition,Example=excluded.Example,SeeAlso=excluded.SeeAlso,TopicId=excluded.TopicId", ("$i", t.Id), ("$n", t.Name), ("$d", t.Definition), ("$e", t.Example), ("$s", string.Join('\n', t.SeeAlso)), ("$t", t.TopicId));
            c.Exec("INSERT INTO SearchIndex VALUES('term',$i,$t,'','',$n,$b)", ("$i", t.Id), ("$t", t.TopicId), ("$n", t.Name), ("$b", t.Definition));
        }
        foreach (var x in p.Comparisons)
            c.Exec("INSERT INTO Comparisons VALUES($i,$t,$l,$k,$b) ON CONFLICT(Id) DO UPDATE SET Title=excluded.Title,Level=excluded.Level,KeyDifference=excluded.KeyDifference,Body=excluded.Body", ("$i", x.Id), ("$t", x.Title), ("$l", x.Level), ("$k", x.KeyDifference), ("$b", JsonSerializer.Serialize(x, PackJson.Options)));
        ord = 0;
        foreach (var x in p.Passages) c.Exec("INSERT INTO Passages VALUES($i,$k,$l,$o,$b) ON CONFLICT(Id) DO UPDATE SET Kind=excluded.Kind,Level=excluded.Level,SortOrder=excluded.SortOrder,Body=excluded.Body", ("$i", x.Id), ("$k", x.Kind), ("$l", x.Level), ("$o", ord++), ("$b", JsonSerializer.Serialize(x, PackJson.Options)));
        foreach (var x in p.WritingTasks) c.Exec("INSERT INTO WritingTasks VALUES($i,$l,$o,$b) ON CONFLICT(Id) DO UPDATE SET Level=excluded.Level,SortOrder=excluded.SortOrder,Body=excluded.Body", ("$i", x.Id), ("$l", x.Level), ("$o", ord++), ("$b", JsonSerializer.Serialize(x, PackJson.Options)));
        foreach (var x in p.Translations) c.Exec("INSERT INTO TermTranslations VALUES($t,$l,$n,$d) ON CONFLICT(TermId,Language) DO UPDATE SET Name=excluded.Name,Note=excluded.Note", ("$t", x.TermId), ("$l", x.Language), ("$n", x.Name), ("$d", x.Note));
        foreach (var x in p.Explanations) c.Exec("INSERT INTO Explanations VALUES($i,$l,$t) ON CONFLICT(ItemId,Language) DO UPDATE SET Text=excluded.Text", ("$i", x.ItemId), ("$l", x.Language), ("$t", x.Text));
    }
    static void Index(SqliteConnection c, string kind, string id, Topic t, string title, string body) =>
        c.Exec("INSERT INTO SearchIndex VALUES($k,$i,$t,$l,$d,$n,$b)", ("$k", kind), ("$i", id), ("$t", t.Id), ("$l", t.Level), ("$d", t.DomainId), ("$n", title), ("$b", body));
}
