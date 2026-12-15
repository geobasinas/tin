namespace Tin.Core.Editing;

/// <summary>Snapshot-based undo/redo with a bounded history.</summary>
public sealed class UndoStack<T>(int capacity = 200)
{
    private readonly LinkedList<T> _undo = new();
    private readonly Stack<T> _redo = new();

    public bool CanUndo => _undo.Count > 0;
    public bool CanRedo => _redo.Count > 0;

    /// <summary>Remembers the state as it was before a change.</summary>
    public void Record(T before)
    {
        _undo.AddLast(before);
        if (_undo.Count > capacity) _undo.RemoveFirst();
        _redo.Clear();
    }

    public bool TryUndo(T current, out T previous)
    {
        if (_undo.Last is not { } node) { previous = current; return false; }
        _undo.RemoveLast();
        _redo.Push(current);
        previous = node.Value;
        return true;
    }

    public bool TryRedo(T current, out T next)
    {
        if (!_redo.TryPop(out var value)) { next = current; return false; }
        _undo.AddLast(current);
        next = value;
        return true;
    }

    public void Clear()
    {
        _undo.Clear();
        _redo.Clear();
    }
}
