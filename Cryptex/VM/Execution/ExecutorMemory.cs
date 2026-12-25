using System.Runtime.CompilerServices;
using System.Text;
using Cryptex.Exceptions;

namespace Cryptex.VM.Execution;

/// <summary>
///     The memory of one executor. It owns everything that a script stores and charges it against
///     <see cref="ExecutorLimits.MaxMemory" />.
/// </summary>
public sealed class ExecutorMemory
{
    // PAGE_SIZE must be a power of two so that / and % compile to bit shifts.
    private const int PAGE_SIZE = 1024;
    private const int PAGE_SHIFT = 10; // log₂(PAGE_SIZE)
    private const int PAGE_MASK = PAGE_SIZE - 1;

    private static readonly int s_pageBytes = PAGE_SIZE * Unsafe.SizeOf<VMValue>();

    private readonly List<VMValue[]> m_pages = [];

    // Each call has its own slots, which start behind those that its caller has used. The caller waits meanwhile, so
    // it cannot use more of them.
    private long m_firstSlot;
    private int m_usedSlots;

    public ExecutorMemory(ExecutorLimits? limits = null) => Limits = limits ?? ExecutorLimits.Default;

    internal ExecutorLimits Limits { get; }

    /// <summary>The bytes that count against the limit now.</summary>
    public long UsedBytes { get; private set; }

    /// <summary>
    ///     Counts bytes before they are allocated. Everything that a script can make grow has to go through here.
    /// </summary>
    /// <param name="bytes">Negative to give back a charge.</param>
    internal void Charge(long bytes)
    {
        if (bytes > Limits.MaxMemory - UsedBytes)
            throw new VMRuntimeException(ErrorCodes.VM2024_MemoryLimitExceeded);

        UsedBytes += bytes;
    }

    // Also gives the pages back, so that one large run does not hold its memory during the later ones.
    internal void Clear()
    {
        m_pages.Clear();
        m_firstSlot = 0;
        m_usedSlots = 0;
        UsedBytes = 0;
    }

    /// <summary>Gives a called chunk its own empty slots, numbered from 0.</summary>
    /// <returns>The slots of the caller, for <see cref="CloseWindow" />.</returns>
    internal MemoryWindow OpenWindow()
    {
        var caller = new MemoryWindow(m_firstSlot, m_usedSlots);
        m_firstSlot += m_usedSlots;
        m_usedSlots = 0;
        return caller;
    }

    /// <summary>Empties the slots of a called chunk and goes back to those of its caller.</summary>
    internal void CloseWindow(MemoryWindow caller)
    {
        for (var slot = 0; slot < m_usedSlots; slot++)
            RemoveSlot(slot);

        m_firstSlot = caller.FirstSlot;
        m_usedSlots = caller.UsedSlots;
    }

    /// <summary>Fails when a script may not use the slot, whether to read or to write.</summary>
    internal void CheckSlot(int slot)
    {
        if (slot < 0)
            throw new VMRuntimeException(ErrorCodes.VM2007_InvalidMemoryLocationSpecifiedAsArgument);

        if (slot > Limits.HighestSlot)
            throw new VMRuntimeException(ErrorCodes.VM2020_SlotAboveMaximum);
    }

    public void SetSlot(int slot, VMValue value)
    {
        CheckSlot(slot);
        if (value.LargeIntegerBytes > Limits.MaxIntegerSize)
            throw new VMRuntimeException(ErrorCodes.VM2017_IntegerTooLarge);

        var position = m_firstSlot + slot;
        EnsurePage((int)(position >> PAGE_SHIFT));
        ref var target = ref At(position);
        // Copies of a string or integer share their data in .NET, but each is charged in full. That can only overcount.
        Charge((long)value.ContentBytes - target.ContentBytes);
        target = value;
        if (slot >= m_usedSlots)
            m_usedSlots = slot + 1;
    }

    public VMValue GetSlot(int slot)
    {
        // Also keeps a chunk away from the slots of its caller, which are the ones before slot 0.
        return IsUsed(slot) ? At(m_firstSlot + slot) : VMValue.Undefined;
    }

    public VMValue RemoveSlot(int slot)
    {
        if (!IsUsed(slot))
            return VMValue.Undefined;

        ref var target = ref At(m_firstSlot + slot);
        var val = target;
        Charge(-val.ContentBytes);
        target = VMValue.Undefined;
        return val;
    }

    /// <summary>
    ///     Returns a human-readable dump of every set memory slot of the current chunk, in ascending slot order.
    ///     Returns <c>"&lt;EMPTY&gt;"</c> when no slots have been written.
    /// </summary>
    public string DumpMemory()
    {
        StringBuilder sb = new();
        for (var slot = 0; slot < m_usedSlots; slot++)
        {
            var val = GetSlot(slot);
            if (!val.IsUndefined)
                sb.Append('[').Append(slot).Append("]: `").Append(val.ToString()).Append("`\n");
        }

        return sb.Length == 0 ? "<EMPTY>" : sb.ToString();
    }

    private bool IsUsed(int slot) => (uint)slot < (uint)m_usedSlots;

    private ref VMValue At(long position) => ref m_pages[(int)(position >> PAGE_SHIFT)][position & PAGE_MASK];

    private void EnsurePage(int pageIndex)
    {
        var missing = pageIndex + 1 - m_pages.Count;
        if (missing <= 0)
            return;

        Charge((long)missing * s_pageBytes);
        while (m_pages.Count <= pageIndex)
        {
            m_pages.Add(new VMValue[PAGE_SIZE]);
        }
    }
}
