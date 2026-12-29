using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GrammarMaster.Core;
using GrammarMaster.Data;
using GrammarMaster.Engine;
namespace GrammarMaster.App.ViewModels;

/// <param name="Back">The answer, shown large.</param>
/// <param name="Note">An example or another form below it.</param>
public sealed record StudyCard(string Id, string Front, string Back, string Note, string Spoken, string? TopicId);
/// <summary>Flashcards with spaced repetition. A rating is stored at once, so closing the app in the middle of a round loses nothing.</summary>
public sealed partial class FlashcardsPage(AppContextServices app) : Page(app)
{
    public override string Title => "Flashcards"; public List<Choice> Decks { get; } = [new("terms", "Grammar terms"), new("verbs", "Irregular verbs")]; [ObservableProperty] private Choice? _deck;
    [ObservableProperty] private string _status = ""; [ObservableProperty] private bool _canStart; [ObservableProperty] private string _startText = "Start"; [ObservableProperty] private string _roundResult = ""; [ObservableProperty, NotifyPropertyChangedFor(nameof(IsSetup))] private bool _isRunning; public bool IsSetup => !IsRunning;
    [ObservableProperty] private StudyCard? _current; [ObservableProperty] private bool _isShown; [ObservableProperty] private string _position = ""; [ObservableProperty] private double _progress; [ObservableProperty] private string _translation = ""; [ObservableProperty] private Row? _lesson;
    Dictionary<string, List<StudyCard>> _cards = []; Dictionary<string, TermTranslation> _bangla = [], _own = []; readonly List<StudyCard> _queue = []; readonly HashSet<string> _forgotten = []; int _total, _done;
    protected override async Task OnLoad()
    {
        if (_cards.Count == 0)
        {
            string lang = App.Prefs.HelpLanguage; (_cards, _bangla, _own) = await Bg(() => (Build(Content.Terms(), Content.Topics.ToDictionary(t => t.Id, t => Cefr.Rank(t.Level))), Content.Translations("bn").ToDictionary(t => t.TermId), lang == "" ? [] : Content.Translations(lang).ToDictionary(t => t.TermId)));
            Deck = Decks[0];
        }
        if (!IsRunning) await Count();
    }
    static Dictionary<string, List<StudyCard>> Build(List<Term> terms, Dictionary<string, int> levels) => new()
    {
        // New cards appear in this order, so the words of the first lessons come first.
        ["terms"] = [.. terms.OrderBy(t => t.TopicId is { } id ? levels.GetValueOrDefault(id, 99) : 99).Select(t => new StudyCard(t.Id, t.Name, t.Definition, "Example: " + t.Example, t.Name, t.TopicId))],
        ["verbs"] = [.. Morphology.Irregular.Values.OrderBy(v => v.Base, StringComparer.Ordinal).Select(v => new StudyCard("verb-" + v.Base, v.Base, $"{v.Base} – {string.Join("/", v.Past)} – {string.Join("/", v.Participle)}", v.Base == "be" ? "Past: I was, you were. With “have”: have been." : $"Past: {string.Join(" or ", v.Past)}. With “have”: have {string.Join(" or ", v.Participle)}.", $"{v.Base}. {string.Join(", ", v.Past)}. {v.Participle[0]}.", "verbs-irregular"))]
    };
    partial void OnDeckChanged(Choice? value) { RoundResult = ""; Message = null; _ = Count(); }
    async Task Count()
    {
        if (Deck is not { } d) return;
        try
        {
            var known = await Bg(User.Cards); if (Deck != d) return; var ids = _cards[d.Value].Select(c => c.Id).ToList(); var now = DateTime.UtcNow; int seen = ids.Count(known.ContainsKey), due = ids.Count(i => known.TryGetValue(i, out var s) && s.DueUtc <= now), fresh = ids.Count - seen; int next = CardDeck.Round(ids, known, now).Count;
            Status = $"{ids.Count} cards: {due} to repeat now, {seen - due} known for now, {fresh} new."; CanStart = next > 0; StartText = next == 1 ? "Start with 1 card" : $"Start with {next} cards";
            if (next == 0) Status += $" The next card comes back {When(ids.Where(known.ContainsKey).Min(i => known[i].DueUtc))}.";
        }
        catch (Exception e) { Fail(e); }
    }
    static string When(DateTime utc) { int d = DateOnly.FromDateTime(utc.ToLocalTime()).DayNumber - DateOnly.FromDateTime(DateTime.Now).DayNumber; return d <= 0 ? "later today" : d == 1 ? "tomorrow" : $"in {d} days"; }
    [RelayCommand]
    async Task Start()
    {
        if (Deck is not { } d) return; Message = null; RoundResult = ""; var all = _cards[d.Value].ToDictionary(c => c.Id); var round = CardDeck.Round([.. _cards[d.Value].Select(c => c.Id)], await Bg(User.Cards), DateTime.UtcNow); if (round.Count == 0) { await Count(); return; }
        _queue.Clear(); _queue.AddRange(round.Select(i => all[i])); _forgotten.Clear(); _total = _queue.Count; _done = 0; IsRunning = true; Next();
    }
    void Next()
    {
        IsShown = false; Current = _queue[0]; Position = $"{_queue.Count} card{(_queue.Count == 1 ? "" : "s")} left"; Progress = 100.0 * _done / _total;
        Translation = _own.TryGetValue(Current.Id, out var t) ? $"{t.Name}: {t.Note}" : ""; Lesson = Current.TopicId is { } id && Content.Summary(id) is { } s ? TopicRow(s) : null;
    }
    [RelayCommand] void Show() { if (IsRunning) IsShown = true; }
    [RelayCommand] void Listen() { if (Current is { } c) Say(IsShown ? c.Spoken : c.Front); }
    [RelayCommand] Task Forgot() => Rate(CardRating.Forgot); [RelayCommand] Task Hard() => Rate(CardRating.Hard); [RelayCommand] Task Easy() => Rate(CardRating.Easy);
    async Task Rate(CardRating r)
    {
        if (!IsRunning || !IsShown || Current is not { } c) return;
        // Stored before the next card appears; a card that cannot be stored stays.
        try { User.RateCard(c.Id, r); } catch (Exception e) { Fail(e); return; }
        _queue.RemoveAt(0); if (r == CardRating.Forgot) { _forgotten.Add(c.Id); _queue.Add(c); } else _done++;
        if (_queue.Count > 0) Next(); else { RoundResult = _forgotten.Count == 0 ? $"Round finished. You knew all {_total} cards." : $"Round finished. You knew {_total - _forgotten.Count} of {_total} cards at once. The others come back tomorrow."; await Stop(); }
    }
    [RelayCommand] async Task Stop() { IsRunning = false; IsShown = false; Current = null; App.Speech.Stop(); await Count(); }
    public override void Leaving() => App.Speech.Stop();
}

public sealed record TenseRow(string Name, string Positive, string Negative, string Question, Row? Lesson) { public string SpeakName => "Listen: " + Name; }
/// <summary>Shows all forms and tenses of a verb.</summary>
public sealed partial class VerbFormsPage(AppContextServices app) : Page(app)
{
    public override string Title => "Verb forms"; public int MaxLength => Conjugator.MaxLength; [ObservableProperty] private string _input = ""; [ObservableProperty] private bool _hasResult; [ObservableProperty] private string _heading = ""; [ObservableProperty] private string _kind = ""; [ObservableProperty] private string _note = "";
    public string[] Subjects { get; } = Conjugator.Subjects; [ObservableProperty] private string _subject = "she"; [ObservableProperty] private bool _shortForms;
    [ObservableProperty] private IReadOnlyList<Stat> _parts = []; [ObservableProperty] private IReadOnlyList<TenseRow> _tenses = []; [ObservableProperty] private IReadOnlyList<Row> _others = []; [ObservableProperty] private Row? _lesson; VerbEntry? _verb;
    partial void OnSubjectChanged(string value) => Fill(); partial void OnShortFormsChanged(bool value) => Fill();
    [RelayCommand]
    void Look()
    {
        Message = null; HasResult = false; _verb = null; if (string.IsNullOrWhiteSpace(Input)) { Message = "Type a verb first, such as “write” or “gave up.”"; return; }
        if (Conjugator.IsModal(Input)) { Message = "This is a modal verb. Modal verbs have one form for every person and take the base form of another verb: “she can go.” The lesson “How modal verbs work” explains them."; return; }
        if (Conjugator.Find(Input) is not { } v) { Message = "This does not look like one English verb. Type a single verb in any form, such as “went,” or a verb with its particle, such as “give up.”"; return; }
        _verb = v; var p = v.Parts; Heading = p.Base + v.Rest; Kind = !v.Known ? "Not in the word list" : v.Irregular ? "Irregular verb" : "Regular verb";
        static string Or(string first, string[] more) => string.Join(" / ", more.Prepend(first)); Parts = [new(p.Base, "Base form"), new(p.Base == "be" ? "am / is / are" : p.ThirdPerson, p.Base == "be" ? "Present" : "With he, she, it"), new(p.Base == "be" ? "was / were" : Or(p.Past, v.OtherPast), "Past"), new(Or(p.Participle, v.OtherParticiple), "Past participle"), new(p.Ing, "-ing form")];
        var notes = new List<string>(); if (!v.Known) notes.Add("Check the spelling. These forms follow the rules for regular verbs and may be wrong for this word."); if (v.OtherPast.Length + v.OtherParticiple.Length > 0 && p.Base != "be") notes.Add("Where two forms are shown, the first is the usual one in American English."); if (p.Base == "be") notes.Add("“Be” is rarely used in the other continuous tenses, so they are left out."); Note = string.Join(" ", notes);
        Others = [.. v.AlsoFormOf.Select(o => new Row(o, $"“{Input.Trim().ToLowerInvariant()}” is also a form of “{o}.”", "", "", new RelayCommand(() => { Input = o; Look(); })))]; Lesson = Content.Summary(v.Irregular ? "verbs-irregular" : "verbs-forms") is { } s ? TopicRow(s) : null; Fill(); HasResult = true;
    }
    void Fill() { if (_verb is { } v) Tenses = [.. Conjugator.Tenses.Where(t => Conjugator.IsUsual(v, t)).Select(t => new TenseRow(t.Name, Conjugator.Build(v, t, Subject, '+', ShortForms), Conjugator.Build(v, t, Subject, '-', ShortForms), Conjugator.Build(v, t, Subject, '?', ShortForms), Content.Summary(t.TopicId) is { } s ? TopicRow(s) : null))]; }
    [RelayCommand] void Listen(TenseRow t) => Say($"{t.Positive}. {t.Negative}. {t.Question}");
    [RelayCommand] void ListenParts() { if (_verb is { } v) Say(string.Join(". ", new[] { v.Parts.Base, v.Parts.Past, v.Parts.Participle }.Select(x => x + v.Rest))); }
    public override void Leaving() => App.Speech.Stop();
}
