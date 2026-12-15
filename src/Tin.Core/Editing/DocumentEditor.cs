using Tin.Core.Markdown;
using Tin.Core.Model;

namespace Tin.Core.Editing;

public enum ChangeKind { Edit, Undo, Redo, External }

public sealed class DocumentChangedEventArgs(ChangeKind kind, bool persist) : EventArgs
{
    public ChangeKind Kind { get; } = kind;

    /// <summary>False when the change came from disk and is already saved.</summary>
    public bool Persist { get; } = persist;
}

/// <summary>Every change to the notes goes through here, so undo and saving see all of them.</summary>
public sealed class DocumentEditor(TinDocument document)
{
    private readonly UndoStack<TinDocument> _history = new();

    public TinDocument Document { get; private set; } = document;
    public bool CanUndo => _history.CanUndo;
    public bool CanRedo => _history.CanRedo;

    public event EventHandler<DocumentChangedEventArgs>? Changed;

    public Guid? AddItem(Guid listId, string text, ItemSource? source = null, int index = 0)
    {
        var list = Document.FindList(listId);
        var item = TinItem.Create(text, source: source);
        if (list is null || item.Text.Length == 0) return null;
        Apply(Document.ReplaceList(list with { Items = list.Items.Insert(Math.Clamp(index, 0, list.Items.Count), item) }));
        return item.Id;
    }

    /// <summary>Changes an item's text. Empty text deletes the item.</summary>
    public bool EditItem(Guid itemId, string text)
    {
        if (Document.FindItem(itemId) is not var (list, item)) return false;
        var normalized = TinItem.NormalizeText(text);
        if (normalized.Length == 0) return DeleteItem(itemId);
        if (normalized == item.Text) return false;
        Apply(Document.ReplaceList(list with { Items = list.Items.Replace(item, item with { Text = normalized }) }));
        return true;
    }

    public bool ToggleDone(Guid itemId)
    {
        if (Document.FindItem(itemId) is not var (list, item)) return false;
        Apply(Document.ReplaceList(list with { Items = list.Items.Replace(item, item with { Done = !item.Done }) }));
        return true;
    }

    public bool DeleteItem(Guid itemId)
    {
        if (Document.FindItem(itemId) is not var (list, item)) return false;
        Apply(Document.ReplaceList(list with { Items = list.Items.Remove(item) }));
        return true;
    }

    /// <summary>Moves an item up (-1) or down (+1) past its neighbour with the same done state.</summary>
    public bool MoveItem(Guid itemId, int direction)
    {
        if (Document.FindItem(itemId) is not var (list, item)) return false;
        var index = list.Items.IndexOf(item);
        var step = Math.Sign(direction);
        var other = index + step;
        while (other >= 0 && other < list.Items.Count && list.Items[other].Done != item.Done) other += step;
        if (step == 0 || other < 0 || other >= list.Items.Count) return false;
        Apply(Document.ReplaceList(list with { Items = list.Items.RemoveAt(index).Insert(other, item) }));
        return true;
    }

    /// <summary>Moves an item so it becomes the <paramref name="position"/>-th item with the same done state (used by drag and drop).</summary>
    public bool MoveItemTo(Guid itemId, int position)
    {
        if (Document.FindItem(itemId) is not var (list, item)) return false;
        var without = list.Items.Remove(item);
        var peers = without.Where(i => i.Done == item.Done).ToList();
        position = Math.Clamp(position, 0, peers.Count);
        var insertAt = position < peers.Count ? without.IndexOf(peers[position])
            : peers.Count > 0 ? without.IndexOf(peers[^1]) + 1
            : item.Done ? without.Count : 0;
        var items = without.Insert(insertAt, item);
        if (items.SequenceEqual(list.Items)) return false;
        Apply(Document.ReplaceList(list with { Items = items }));
        return true;
    }

    public bool MoveItemToList(Guid itemId, Guid targetListId)
    {
        if (Document.FindItem(itemId) is not var (list, item)) return false;
        if (list.Id == targetListId || Document.FindList(targetListId) is not { } target) return false;
        var next = Document.ReplaceList(list with { Items = list.Items.Remove(item) });
        Apply(next.ReplaceList(target with { Items = target.Items.Insert(0, item) }));
        return true;
    }

    public int ClearDone(Guid listId)
    {
        if (Document.FindList(listId) is not { } list) return 0;
        var remaining = list.Items.RemoveAll(i => i.Done);
        var removed = list.Items.Count - remaining.Count;
        if (removed > 0) Apply(Document.ReplaceList(list with { Items = remaining }));
        return removed;
    }

    /// <summary>Fills in the page URL once it has been read. Not an undo step of its own.</summary>
    public bool SetSourceUrl(Guid itemId, string url)
    {
        if (Document.FindItem(itemId) is not var (list, item)) return false;
        var source = (item.Source ?? new ItemSource(null, null, null, null)) with { Url = url };
        Document = Document.ReplaceList(list with { Items = list.Items.Replace(item, item with { Source = source }) });
        Changed?.Invoke(this, new DocumentChangedEventArgs(ChangeKind.Edit, persist: true));
        return true;
    }

    public Guid AddList(string name)
    {
        var list = TinList.Create(UniqueName(name, null));
        Apply(Document with { Lists = Document.Lists.Add(list) });
        return list.Id;
    }

    public bool RenameList(Guid listId, string name)
    {
        if (Document.FindList(listId) is not { } list) return false;
        var unique = UniqueName(name, listId);
        if (unique == list.Name) return false;
        Apply(Document.ReplaceList(list with { Name = unique }));
        return true;
    }

    /// <summary>Deletes a list and its items. The last remaining list cannot be deleted.</summary>
    public bool DeleteList(Guid listId)
    {
        if (Document.Lists.Count <= 1 || Document.FindList(listId) is not { } list) return false;
        Apply(Document with { Lists = Document.Lists.Remove(list) });
        return true;
    }

    public bool Undo()
    {
        if (!_history.TryUndo(Document, out var previous)) return false;
        Document = previous;
        Changed?.Invoke(this, new DocumentChangedEventArgs(ChangeKind.Undo, persist: true));
        return true;
    }

    public bool Redo()
    {
        if (!_history.TryRedo(Document, out var next)) return false;
        Document = next;
        Changed?.Invoke(this, new DocumentChangedEventArgs(ChangeKind.Redo, persist: true));
        return true;
    }

    /// <summary>
    /// Replaces the document with one read from disk. Undo history is cleared, because its
    /// snapshots predate the external edit and undoing to one would silently drop that edit.
    /// </summary>
    public void LoadExternal(TinDocument document, bool resetHistory = true)
    {
        if (resetHistory) _history.Clear();
        Document = document.Lists.Count > 0 ? document : TinDocument.CreateDefault();
        Changed?.Invoke(this, new DocumentChangedEventArgs(ChangeKind.External, persist: false));
    }

    private string UniqueName(string name, Guid? ignoreListId)
    {
        var clean = MarkdownSerializer.CleanName(name).TrimStart('#').Trim();
        if (clean.Length == 0) clean = "List";
        var candidate = clean;
        for (var n = 2; Document.Lists.Any(l => l.Id != ignoreListId && string.Equals(l.Name, candidate, StringComparison.OrdinalIgnoreCase)); n++)
            candidate = $"{clean} {n}";
        return candidate;
    }

    private void Apply(TinDocument next)
    {
        _history.Record(Document);
        Document = next;
        Changed?.Invoke(this, new DocumentChangedEventArgs(ChangeKind.Edit, persist: true));
    }
}
