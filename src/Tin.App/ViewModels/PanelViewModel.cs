using System.Collections.ObjectModel;
using Tin.Core.Editing;
using Tin.Core.Model;
using Tin.Core.Search;
using Tin.Core.Settings;
using Tin.Services;

namespace Tin.ViewModels;

/// <summary>State and commands of the capture panel. The window only translates input into these calls.</summary>
internal sealed class PanelViewModel : Observable
{
    private readonly NotesService _notes;
    private readonly TinSettings _settings;
    private readonly Action _saveSettings;
    private Guid _currentListId;
    private string _query = "";

    public PanelViewModel(NotesService notes, TinSettings settings, Action saveSettings)
    {
        _notes = notes;
        _settings = settings;
        _saveSettings = saveSettings;
        var lists = Document.Lists;
        _currentListId = (lists.Find(l => string.Equals(l.Name, settings.LastList, StringComparison.OrdinalIgnoreCase)) ?? lists[0]).Id;
        _notes.Editor.Changed += (_, _) => Refresh();
        Refresh();
    }

    public ObservableCollection<RowViewModel> Rows { get; } = [];

    private DocumentEditor Editor => _notes.Editor;
    private TinDocument Document => Editor.Document;

    public IReadOnlyList<TinList> Lists => Document.Lists;
    public TinList CurrentList => Document.FindList(_currentListId) ?? Document.Lists[0];
    public string CurrentListName => CurrentList.Name;
    public bool IsSearching => _query.Trim().Length > 0;

    public string Query
    {
        get => _query;
        set { if (Set(ref _query, value)) Refresh(); }
    }

    /// <summary>Raised after the rows were rebuilt.</summary>
    public event EventHandler? Refreshed;

    public void Refresh()
    {
        // The current list can disappear through undo, deletion or an external edit.
        if (Document.FindList(_currentListId) is null)
            _currentListId = (Document.Lists.Find(l => string.Equals(l.Name, _settings.LastList, StringComparison.OrdinalIgnoreCase)) ?? Document.Lists[0]).Id;

        var desired = new List<(RowKind Kind, Guid Id, Action<RowViewModel> Update)>();
        if (IsSearching)
        {
            foreach (var group in ItemSearch.Find(Document, _query).GroupBy(h => h.List))
            {
                var list = group.Key;
                desired.Add((RowKind.GroupHeader, list.Id, r => r.Text = list.Name));
                foreach (var hit in group) desired.Add(ItemRow(hit.Item));
            }
        }
        else
        {
            var list = CurrentList;
            foreach (var item in list.Active) desired.Add(ItemRow(item));
            var done = list.Completed.ToList();
            if (done.Count > 0)
            {
                var expanded = _settings.DoneExpanded;
                desired.Add((RowKind.DoneHeader, list.Id, r => { r.Count = done.Count; r.Expanded = expanded; }));
                if (expanded) foreach (var item in done) desired.Add(ItemRow(item));
            }
        }

        // Change the collection as little as possible so the list animates and keeps its place.
        for (var i = 0; i < desired.Count; i++)
        {
            var (kind, id, update) = desired[i];
            var key = $"{kind}:{id}";
            if (i >= Rows.Count || Rows[i].Key != key)
            {
                var existing = -1;
                for (var j = i + 1; j < Rows.Count; j++)
                    if (Rows[j].Key == key) { existing = j; break; }
                if (existing >= 0) Rows.Move(existing, i);
                else Rows.Insert(i, new RowViewModel(kind, id));
            }
            update(Rows[i]);
        }
        while (Rows.Count > desired.Count) Rows.RemoveAt(Rows.Count - 1);

        Raise(nameof(CurrentListName));
        Refreshed?.Invoke(this, EventArgs.Empty);
    }

    private static (RowKind, Guid, Action<RowViewModel>) ItemRow(TinItem item) =>
        (RowKind.Item, item.Id, r =>
        {
            r.Text = item.Text;
            r.Done = item.Done;
            r.Pinned = item.Pinned;
            r.ImagePath = Views.LinkText.FirstImagePath(item.Text);
            r.Source = RowViewModel.FormatSource(item.Source);
        });

    public TinItem? Item(Guid id) => Document.FindItem(id)?.Item;

    public Guid? Add(string text, ItemSource? source = null) => Editor.AddItem(_currentListId, text, source);

    /// <summary>Adds captured text to the current list and leaves search so the new item is visible.</summary>
    public Guid? Capture(string text, ItemSource? source)
    {
        _query = "";
        Raise(nameof(Query));
        return Add(text, source);
    }

    public void Edit(Guid id, string text) => Editor.EditItem(id, text);
    public void Toggle(Guid id) => Editor.ToggleDone(id);
    public void Delete(Guid id) => Editor.DeleteItem(id);
    public bool Move(Guid id, int direction) => Editor.MoveItem(id, direction);
    public void MoveTo(Guid id, int position) => Editor.MoveItemTo(id, position);
    public void MoveToList(Guid id, Guid listId) => Editor.MoveItemToList(id, listId);
    public void ClearDone() => Editor.ClearDone(_currentListId);
    public void TogglePinned(Guid id) => Editor.TogglePinned(id);

    // Several selected items at once; each call is one undo step.
    public void SetDone(IReadOnlyCollection<Guid> ids, bool done) => Editor.SetDone(ids, done);
    public void SetPinned(IReadOnlyCollection<Guid> ids, bool pinned) => Editor.SetPinned(ids, pinned);
    public void Delete(IReadOnlyCollection<Guid> ids) => Editor.DeleteItems(ids);
    public void MoveToList(IReadOnlyCollection<Guid> ids, Guid listId) => Editor.MoveItemsToList(ids, listId);
    public void Undo() => Editor.Undo();
    public void Redo() => Editor.Redo();
    public void SetSourceUrl(Guid id, string url) => Editor.SetSourceUrl(id, url);

    public bool DoneExpanded
    {
        get => _settings.DoneExpanded;
        set
        {
            if (_settings.DoneExpanded == value) return;
            _settings.DoneExpanded = value;
            _saveSettings();
            Refresh();
        }
    }

    public void SwitchList(Guid listId)
    {
        if (Document.FindList(listId) is not { } list) return;
        _currentListId = listId;
        _query = "";
        Raise(nameof(Query));
        _settings.LastList = list.Name;
        _saveSettings();
        Refresh();
    }

    public void SwitchListByIndex(int index)
    {
        if (index >= 0 && index < Lists.Count) SwitchList(Lists[index].Id);
    }

    public void SwitchListBy(int offset)
    {
        var count = Lists.Count;
        var index = Document.Lists.FindIndex(l => l.Id == _currentListId);
        SwitchListByIndex(((index + offset) % count + count) % count);
    }

    public void NewList(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return;
        SwitchList(Editor.AddList(name));
    }

    public void RenameCurrentList(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return;
        Editor.RenameList(_currentListId, name);
        _settings.LastList = CurrentListName;
        _saveSettings();
    }

    public void DeleteCurrentList()
    {
        var index = Document.Lists.FindIndex(l => l.Id == _currentListId);
        if (!Editor.DeleteList(_currentListId)) return;
        SwitchListByIndex(Math.Min(index, Lists.Count - 1));
    }
}
