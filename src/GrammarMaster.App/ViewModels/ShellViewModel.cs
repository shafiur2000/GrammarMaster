using System.Collections.ObjectModel;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GrammarMaster.App.Services;
namespace GrammarMaster.App.ViewModels;

public sealed partial class NavEntry(string key, string label, string icon, ICommand command, string? group = null) : ObservableObject
{
    public string Key => key; public string Label => label; public string Icon => icon; public ICommand Command => command; public string? Group => group; [ObservableProperty] private bool _isCurrent;
}

public sealed partial class ShellViewModel : ObservableObject
{
    public Navigator Nav { get; } readonly Preferences _prefs;
    public ObservableCollection<NavEntry> Entries { get; } = [];
    [ObservableProperty] private double _scale = 1; [ObservableProperty] private string _learner = ""; [ObservableProperty] private string? _notice; [ObservableProperty, NotifyPropertyChangedFor(nameof(NavigationVisible), nameof(MenuVisible))] private bool _showNavigation;
    /// <summary>Set by the window when there is little room; the navigation then opens from a Menu button.</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(NavigationVisible), nameof(MenuVisible))] private bool _isNarrow; [ObservableProperty, NotifyPropertyChangedFor(nameof(NavigationVisible))] private bool _isMenuOpen;
    public bool NavigationVisible => ShowNavigation && (!IsNarrow || IsMenuOpen); public bool MenuVisible => ShowNavigation && IsNarrow; [RelayCommand] void Menu() => IsMenuOpen = !IsMenuOpen; [ObservableProperty] private string _quickSearch = "";
    public ShellViewModel(Navigator nav, Preferences prefs)
    {
        Nav = nav; _prefs = prefs; _showBangla = prefs.ShowBangla; RefreshScale();
        void Add<T>(string key, string label, string icon, string? group = null) where T : Page => Entries.Add(new(key, label, icon, new AsyncRelayCommand(() => nav.Current?.GetType() == typeof(T) ? Task.CompletedTask : nav.Go<T>()), group));
        Add<HomePage>("Home", "Home", "IconHome");
        Add<LevelsPage>("Levels", "CEFR levels", "IconLevels", "Learn"); Add<LibraryPage>("Library", "Grammar library", "IconBook"); Add<ExplorerPage>("Explorer", "Category explorer", "IconGrid"); Add<DictionaryPage>("Dictionary", "Dictionary", "IconDictionary"); Add<ComparePage>("Compare", "Comparisons", "IconCompare");
        Add<ExercisePage>("Exercise", "Exercise center", "IconPencil", "Practice"); Add<ExamPage>("Exam", "Exam center", "IconExam"); Add<ReadingPage>("Reading", "Reading", "IconPage"); Add<ListeningPage>("Listening", "Listening", "IconSound");
#if WINDOWS
        Add<SpeakingPage>("Speaking", "Speaking", "IconMic");
#endif
        Add<WritingPage>("Writing", "Writing", "IconWrite"); Add<RevisionPage>("Revision", "Revision center", "IconRevision"); Add<FlashcardsPage>("Flashcards", "Flashcards", "IconCards");
        Add<AnalyzerPage>("Analyzer", "Sentence analyzer", "IconTree", "Tools"); Add<CorrectionPage>("Correction", "Sentence correction", "IconCheck"); Add<VerbFormsPage>("VerbForms", "Verb forms", "IconTable");
        Add<BookmarksPage>("Bookmarks", "Bookmarks", "IconBookmark", "My work"); Add<NotebookPage>("Notebook", "Notebook", "IconNote"); Add<ProgressPage>("Progress", "Progress", "IconChart");
#if WINDOWS
        Add<WorksheetPage>("Worksheet", "Worksheets", "IconPrint", "Teach"); Add<OwnLessonsPage>("OwnLessons", "Lesson editor", "IconEdit"); Add<ReviewPage>("Review", "Teacher review", "IconStamp");
#endif
        Add<SettingsPage>("Settings", "Settings", "IconSettings", "Application"); Add<AboutPage>("About", "About and licenses", "IconInfo");
        nav.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(Navigator.Current)) Sync(); if (e.PropertyName == nameof(Navigator.CanGoBack)) BackCommand.NotifyCanExecuteChanged(); };
    }
    /// <summary>The Bangla panel. It is open or closed on every page alike, and the choice is kept.</summary>
    [ObservableProperty] private bool _showBangla; [ObservableProperty] private IReadOnlyList<BanglaItem> _banglaItems = []; public string BanglaNote => Page.BanglaNote; Page? _watched; bool _queued;
    partial void OnShowBanglaChanged(bool value) { _prefs.ShowBangla = value; RefreshBangla(); }
    [RelayCommand] void ToggleBangla() => ShowBangla = !ShowBangla;
    void Watch() { if (_watched is not null) _watched.PropertyChanged -= PageChanged; _watched = Nav.Current; if (_watched is not null) _watched.PropertyChanged += PageChanged; RefreshBangla(); }
    void PageChanged(object? s, System.ComponentModel.PropertyChangedEventArgs e) { if (!ShowBangla || _queued) return; _queued = true; Platform.Later(() => { _queued = false; RefreshBangla(); }); }
    void RefreshBangla() { if (!ShowBangla || Nav.Current is not { } p) return; var items = p.BanglaHelp(); if (!items.SequenceEqual(BanglaItems)) BanglaItems = items; }
    void Sync() { Watch(); IsMenuOpen = false; ShowNavigation = Nav.Current is not (WelcomePage or null) && !(Nav.Current is TestPage { Kind: "Placement" } && !_prefs.Onboarded); foreach (var e in Entries) e.IsCurrent = e.Key == Nav.Current?.Section; }
    public void RefreshScale() => Scale = _prefs.TextScale / 100.0;
    public Task StartAsync() => _prefs.Onboarded ? Nav.Go<HomePage>() : Nav.Go<WelcomePage>();
    bool CanBack() => Nav.CanGoBack;
    [RelayCommand(CanExecute = nameof(CanBack))] Task Back() => Nav.Back();
    [RelayCommand] Task Search() { if (!ShowNavigation) return Task.CompletedTask; var q = QuickSearch; QuickSearch = ""; return Nav.Go<SearchPage>(p => p.Query = q); }
    [RelayCommand] void DismissNotice() => Notice = null;
    [RelayCommand] async Task ZoomIn() => await Zoom(10); [RelayCommand] async Task ZoomOut() => await Zoom(-10); [RelayCommand] async Task ZoomReset() => await Zoom(100 - _prefs.TextScale);
    Task Zoom(int by) { _prefs.TextScale = Math.Clamp(_prefs.TextScale + by, 80, 175); RefreshScale(); return Task.CompletedTask; }
}
