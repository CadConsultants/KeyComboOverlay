namespace KeyComboOverlay;

/// <summary>
/// The queue of key combinations waiting to be shown, plus the one currently on screen.
/// Pure logic (no UI, no timing) so it can be unit tested; <see cref="OverlayWindow"/> drives it.
/// </summary>
internal sealed class DisplayQueue
{
    public sealed class Item
    {
        public required string[] Keys { get; init; }
        public int Count { get; set; } = 1;
        public bool Same(string[] other) => Keys.SequenceEqual(other);
        public override string ToString() => string.Join("+", Keys) + (Count > 1 ? $" x{Count}" : "");
    }

    public enum EnqueueResult
    {
        /// <summary>Added as a new waiting entry.</summary>
        Queued,
        /// <summary>Same as the last waiting entry: its counter went up.</summary>
        CollapsedIntoPending,
        /// <summary>Same as the combination on screen (nothing waiting): its counter went up.</summary>
        CollapsedIntoCurrent,
    }

    private readonly List<Item> _pending = new();

    public Item? Current { get; private set; }
    public int PendingCount => _pending.Count;
    public IReadOnlyList<Item> Pending => _pending;

    public EnqueueResult Enqueue(string[] keys, bool collapseRepeats, int maxPending)
    {
        if (collapseRepeats)
        {
            if (_pending.Count > 0 && _pending[^1].Same(keys))
            {
                _pending[^1].Count++;
                return EnqueueResult.CollapsedIntoPending;
            }
            if (_pending.Count == 0 && Current != null && Current.Same(keys))
            {
                Current.Count++;
                return EnqueueResult.CollapsedIntoCurrent;
            }
        }

        _pending.Add(new Item { Keys = keys });
        Trim(maxPending);
        return EnqueueResult.Queued;
    }

    /// <summary>Moves the oldest waiting entry on screen. Returns null if nothing is waiting.</summary>
    public Item? TakeNext()
    {
        if (_pending.Count == 0) return null;
        Current = _pending[0];
        _pending.RemoveAt(0);
        return Current;
    }

    /// <summary>The combination on screen has gone.</summary>
    public void ClearCurrent() => Current = null;

    public void Clear()
    {
        _pending.Clear();
        Current = null;
    }

    /// <summary>Drops the oldest waiting entries until at most <paramref name="maxPending"/> remain.</summary>
    public void Trim(int maxPending)
    {
        int max = Math.Max(1, maxPending);
        if (_pending.Count > max) _pending.RemoveRange(0, _pending.Count - max);
    }
}
