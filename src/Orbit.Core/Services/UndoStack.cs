namespace Orbit.Core.Services;

/// <summary>Snapshot-based undo/redo with a bounded history.</summary>
public sealed class UndoStack<T>
{
    private readonly LinkedList<T> _undo = new();
    private readonly Stack<T> _redo = new();
    private readonly int _capacity;
    private readonly Func<T, T> _clone;

    public UndoStack(Func<T, T> clone, int capacity = 100)
    {
        _clone = clone;
        _capacity = capacity;
    }

    public bool CanUndo => _undo.Count > 0;
    public bool CanRedo => _redo.Count > 0;

    /// <summary>Record the state *before* a change.</summary>
    public void Push(T state)
    {
        _undo.AddLast(_clone(state));
        if (_undo.Count > _capacity) _undo.RemoveFirst();
        _redo.Clear();
    }

    public T Undo(T current)
    {
        var prev = _undo.Last!.Value;
        _undo.RemoveLast();
        _redo.Push(_clone(current));
        return prev;
    }

    public T Redo(T current)
    {
        var next = _redo.Pop();
        _undo.AddLast(_clone(current));
        return next;
    }

    public void Clear()
    {
        _undo.Clear();
        _redo.Clear();
    }
}
