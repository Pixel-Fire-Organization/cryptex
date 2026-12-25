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
        UsedBytes = 0;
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

        var pageIndex = slot >> PAGE_SHIFT;
        EnsurePage(pageIndex);
        ref var target = ref m_pages[pageIndex][slot & PAGE_MASK];
        // Copies of a string or integer share their data in .NET, but each is charged in full. That can only overcount.
        Charge((long)value.ContentBytes - target.ContentBytes);
        target = value;
    }

    public VMValue GetSlot(int slot)
    {
        if (slot < 0)
            return VMValue.Undefined;

        var pageIndex = slot >> PAGE_SHIFT;
        return pageIndex < m_pages.Count
            ? m_pages[pageIndex][slot & PAGE_MASK]
            : VMValue.Undefined;
    }
    
    public VMValue RemoveSlot(int slot)
    {
        if (slot < 0)
            return VMValue.Undefined;

        var pageIndex = slot >> PAGE_SHIFT;
        if (pageIndex >= m_pages.Count)
            return VMValue.Undefined;

        var offset = slot & PAGE_MASK;
        var val = m_pages[pageIndex][offset];
        Charge(-(long)val.ContentBytes);
        m_pages[pageIndex][offset] = VMValue.Undefined;
        return val;
    }

    /// <summary>
    ///     Returns a human-readable dump of every set memory slot, in ascending slot order.
    ///     Returns <c>"&lt;EMPTY&gt;"</c> when no slots have been written.
    /// </summary>
    public string DumpMemory()
    {
        // Fast path: check for any non-undefined value before building a StringBuilder.
        if (!HasAnyValue())
            return "<EMPTY>";

        StringBuilder sb = new();

        for (var pageIndex = 0; pageIndex < m_pages.Count; pageIndex++)
        {
            var page = m_pages[pageIndex];
            for (var offset = 0; offset < PAGE_SIZE; offset++)
            {
                var val = page[offset];
                if (val.IsUndefined)
                    continue;

                var slot = (pageIndex << PAGE_SHIFT) | offset;
                sb.Append('[');
                sb.Append(slot);
                sb.Append("]: `");
                sb.Append(val.ToString());
                sb.Append("`\n");
            }
        }

        return sb.ToString();
    }

    private bool HasAnyValue()
    {
        for (var p = 0; p < m_pages.Count; p++)
        {
            var page = m_pages[p];
            for (var o = 0; o < PAGE_SIZE; o++)
            {
                if (!page[o].IsUndefined)
                    return true;
            }
        }

        return false;
    }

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