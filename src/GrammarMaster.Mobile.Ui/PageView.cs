using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows.Input;
using GrammarMaster.App.ViewModels;
using Microsoft.AspNetCore.Components;
namespace GrammarMaster.Mobile;

/// <summary>Draws a view model and draws it again whenever the view model or one of its lists changes.</summary>
public abstract class PageView<T> : ComponentBase, IDisposable where T : Page
{
    [Parameter, EditorRequired] public T P { get; set; } = null!; [CascadingParameter] public MobileApp Host { get; set; } = null!;
    readonly List<INotifyCollectionChanged> _lists = []; bool _queued;
    protected override void OnInitialized()
    {
        P.PropertyChanged += Property; foreach (var l in typeof(T).GetProperties().Where(p => typeof(INotifyCollectionChanged).IsAssignableFrom(p.PropertyType) && p.GetIndexParameters().Length == 0).Select(p => p.GetValue(P)).OfType<INotifyCollectionChanged>()) { l.CollectionChanged += List; _lists.Add(l); }
    }
    void Property(object? s, PropertyChangedEventArgs e) => Redraw(); void List(object? s, NotifyCollectionChangedEventArgs e) => Redraw();
    protected void Redraw() { if (_queued) return; _queued = true; _ = InvokeAsync(async () => { await Task.Yield(); _queued = false; StateHasChanged(); }); }
    public virtual void Dispose() { P.PropertyChanged -= Property; foreach (var l in _lists) l.CollectionChanged -= List; GC.SuppressFinalize(this); }
    protected static void Do(ICommand c, object? with = null) { if (c.CanExecute(with)) c.Execute(with); }
}

/// <summary>A list whose entries open on a page of their own, because a phone has no room for both.</summary>
public abstract class ListDetailView<T> : PageView<T> where T : Page
{
    // Kept for the page rather than the view, so that Back from a lesson returns to the entry that led there.
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Page, object> Opened = [];
    protected bool Detail { get => Opened.TryGetValue(P, out _); private set { if (value) Opened.AddOrUpdate(P, this); else Opened.Remove(P); } }
    protected override void OnInitialized() { base.OnInitialized(); if (StartsOpen) Detail = true; Host.CloseDetail = Close; }
    /// <summary>True when another page asked for a certain entry.</summary>
    protected virtual bool StartsOpen => false;
    protected void Show() { Detail = true; StateHasChanged(); }
    protected bool Close() { if (!Detail) return false; Detail = false; Closed(); _ = InvokeAsync(StateHasChanged); return true; }
    protected virtual void Closed() { }
    public override void Dispose() { if (Host.CloseDetail == Close) Host.CloseDetail = null; base.Dispose(); }
}
