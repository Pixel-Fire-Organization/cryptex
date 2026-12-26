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

    /// <summary>The lowest free slot, until it is released.</summary>
    internal int TakeTemporary()
    {
        var slot = m_free.TryDequeue(out var free, out _) ? free : m_next++;
        m_temporary.Add(slot);
        return slot;
    }

    /// <summary>For <see cref="ReleaseTemporary" />.</summary>
    internal int MarkTemporary() => m_temporary.Count;

    /// <summary>Releases all temporary slots that were taken after the mark.</summary>
    internal void ReleaseTemporary(int mark = 0)
    {
        foreach (var slot in m_temporary[mark..])
            m_free.Enqueue(slot, slot);
        m_temporary.RemoveRange(mark, m_temporary.Count - mark);
    }
}
