namespace Cryptex.Compiler;

/// <summary>Gives out the slots of one chunk.</summary>
internal sealed class SlotAllocator
{
    private readonly PriorityQueue<int, int> m_free = new();
    private readonly List<int> m_temporary = [];
    private int m_next;

    /// <summary>
    ///     A slot that is never used for something else, not even before. A variable that has no value yet is
    ///     therefore empty, and using it is an error instead of a calculation with an old temporary value.
    /// </summary>
    internal int TakeForVariable() => m_next++;

    /// <summary>The lowest free slot, until the next call of <see cref="ReleaseTemporary" />.</summary>
    internal int TakeTemporary()
    {
        var slot = m_free.TryDequeue(out var free, out _) ? free : m_next++;
        m_temporary.Add(slot);
        return slot;
    }

    internal void ReleaseTemporary()
    {
        foreach (var slot in m_temporary)
            m_free.Enqueue(slot, slot);
        m_temporary.Clear();
    }
}
