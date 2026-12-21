namespace UltimateManager.Application.Abstractions;

/// <summary>
/// Bounded in-memory undo/redo history. Snapshot creation and restoration stay with the caller.
/// </summary>
public sealed class BoundedUndoRedoHistory<T>
{
    private readonly int _capacity;
    private readonly Stack<T> _undo = [];
    private readonly Stack<T> _redo = [];

    public BoundedUndoRedoHistory(int capacity)
    {
        if (capacity < 1)
            throw new ArgumentOutOfRangeException(nameof(capacity), "History capacity must be positive.");
        _capacity = capacity;
    }

    public bool CanUndo => _undo.Count > 0;
    public bool CanRedo => _redo.Count > 0;

    public void Push(T snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        _undo.Push(snapshot);
        TrimUndoHistory();
        _redo.Clear();
    }

    public bool TryUndo(T current, out T previous)
    {
        ArgumentNullException.ThrowIfNull(current);
        if (_undo.Count == 0) { previous = default!; return false; }
        _redo.Push(current);
        previous = _undo.Pop();
        return true;
    }

    public bool TryRedo(T current, out T next)
    {
        ArgumentNullException.ThrowIfNull(current);
        if (_redo.Count == 0) { next = default!; return false; }
        _undo.Push(current);
        TrimUndoHistory();
        next = _redo.Pop();
        return true;
    }

    public void Clear()
    {
        _undo.Clear();
        _redo.Clear();
    }

    private void TrimUndoHistory()
    {
        if (_undo.Count <= _capacity) return;
        var retained = _undo.Take(_capacity).Reverse().ToArray();
        _undo.Clear();
        foreach (var snapshot in retained) _undo.Push(snapshot);
    }
}
