namespace DeskCells;

/// <summary>Undo and redo as a list of states. The states must not be changed after they were recorded.</summary>
internal sealed class History<T>(T current)
{
    private const int MaxSteps = 100;
    private static readonly TimeSpan SameStep = TimeSpan.FromSeconds(1);

    private readonly List<T> _undo = [];
    private readonly Stack<T> _redo = [];
    private T _current = current;
    private string? _lastKey;
    private DateTime _lastTime;

    public bool CanUndo => _undo.Count > 0;
    public bool CanRedo => _redo.Count > 0;

    /// <summary>Changes that follow each other quickly with the same key, such as dragging a slider, are one step.</summary>
    public void Record(T next, string? key, DateTime now)
    {
        if (key is null || key != _lastKey || now - _lastTime > SameStep)
            _undo.Add(_current);
        if (_undo.Count > MaxSteps)
            _undo.RemoveAt(0);
        _redo.Clear();
        (_current, _lastKey, _lastTime) = (next, key, now);
    }

    /// <summary>For a difference that is no step of its own, such as another selection.</summary>
    public void Replace(T current) => (_current, _lastKey) = (current, null);

    /// <summary>Call only if <see cref="CanUndo"/>.</summary>
    public T Undo()
    {
        _redo.Push(_current);
        _current = _undo[^1];
        _undo.RemoveAt(_undo.Count - 1);
        _lastKey = null;
        return _current;
    }

    /// <summary>Call only if <see cref="CanRedo"/>.</summary>
    public T Redo()
    {
        _undo.Add(_current);
        _current = _redo.Pop();
        _lastKey = null;
        return _current;
    }
}
