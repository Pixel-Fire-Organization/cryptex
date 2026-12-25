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

    /// <summary>The longest string that .NET can hold.</summary>
    internal const int MAX_STRING_LENGTH = 0x3FFFFFDF;

    private static readonly int s_pageBytes = PAGE_SIZE * Unsafe.SizeOf<VMValue>();

    private readonly List<VMValue[]> m_pages = [];

    // Arrays without holders that still have to give up their elements. Empty between instructions.
    private readonly Stack<VMArray> m_released = [];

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
        if (value.IsArray && value.ArrayContent.Owner != this)
            value = Import(value);

        var position = m_firstSlot + slot;
        EnsurePage((int)(position >> PAGE_SHIFT));
        Replace(ref At(position), value);
        if (slot >= m_usedSlots)
            m_usedSlots = slot + 1;
    }

    /// <summary>
    ///     Fails if a string of that length does not fit in the slot. For instructions to call before they create one,
    ///     because a script can double a string with each instruction.
    /// </summary>
    internal void CheckRoomForString(int slot, long length)
    {
        var bytes = VMValue.BytesOfString(length) - GetSlot(slot).ContentBytes;
        if (length > MAX_STRING_LENGTH || bytes > Limits.MaxMemory - UsedBytes)
            throw new VMRuntimeException(ErrorCodes.VM2024_MemoryLimitExceeded);
    }

    public VMValue GetSlot(int slot)
    {
        // Also keeps a chunk away from the slots of its caller, which are the ones before slot 0.
        return IsUsed(slot) ? At(m_firstSlot + slot) : VMValue.Undefined;
    }

    /// <summary>Exchanges two values. Both slots must be filled.</summary>
    internal void SwapSlots(int first, int second)
        => (At(m_firstSlot + first), At(m_firstSlot + second)) = (At(m_firstSlot + second), At(m_firstSlot + first));

    public VMValue RemoveSlot(int slot)
    {
        if (!IsUsed(slot))
            return VMValue.Undefined;

        ref var target = ref At(m_firstSlot + slot);
        var val = target;
        target = VMValue.Undefined;
        Drop(val);
        return val;
    }

    /// <summary>Creates an array of empty elements. It stays charged until its last holder drops it.</summary>
    internal VMArray CreateArray(int length)
    {
        Charge(VMArray.SizeOf(length));
        return new VMArray(this, new VMValue[length]);
    }

    /// <summary>Stores an element. The index must be in range.</summary>
    internal void SetElement(VMArray array, int index, VMValue value)
    {
        if (!value.IsUndefined && array.ElementKind is not VMValueKind.Undefined && array.ElementKind != value.Kind)
            throw new VMRuntimeException(ErrorCodes.VM2011_InvalidDataTypeAtSpecifiedLocation);

        Replace(ref array.Items[index], value);
        if (!value.IsUndefined)
            array.ElementKind = value.Kind;
    }

    /// <summary>Copies an array of the host, with every array inside it. Other values are returned as they are.</summary>
    internal VMValue Import(VMValue value)
    {
        if (!value.IsArray)
            return value;

        // The host may use one array in several places, and an array of a script can contain itself.
        var copies = new Dictionary<VMArray, VMArray>();
        var open = new Stack<VMArray>();
        var result = VMValue.FromArray(Copy(value.ArrayContent));
        while (open.TryPop(out var source))
        {
            var target = copies[source];
            for (var i = 0; i < source.Items.Length; i++)
            {
                var item = source.Items[i];
                SetElement(target, i, item.IsArray ? VMValue.FromArray(Copy(item.ArrayContent)) : item);
            }
        }

        return result;

        VMArray Copy(VMArray source)
        {
            if (copies.TryGetValue(source, out var copy))
                return copy;

            copies[source] = copy = CreateArray(source.Items.Length);
            open.Push(source);
            return copy;
        }
    }

    /// <summary>Charges a value that is kept outside of the slots. It needs a <see cref="Drop" /> later.</summary>
    internal void Hold(in VMValue value)
    {
        Charge(value.ContentBytes);
        if (value.IsArray)
            value.ArrayContent.Holders++;
    }

    /// <summary>Gives back what <see cref="Hold" /> charged.</summary>
    internal void Drop(in VMValue value)
    {
        Charge(-value.ContentBytes);
        if (value.IsArray)
            Release(value.ArrayContent);
    }

    /// <summary>Stores a value for which <see cref="Hold" /> was called, and drops it.</summary>
    internal void MoveToSlot(int slot, in VMValue value)
    {
        // An array must not be without a holder in between. Other values are not charged twice.
        if (!value.IsArray)
            Drop(value);
        SetSlot(slot, value);
        if (value.IsArray)
            Drop(value);
    }

    private void Replace(ref VMValue target, in VMValue value)
    {
        if (value.LargeIntegerBytes > Limits.MaxIntegerSize)
            throw new VMRuntimeException(ErrorCodes.VM2017_IntegerTooLarge);

        // Copies of a string or integer share their data in .NET, but each is charged in full. That can only overcount.
        Charge((long)value.ContentBytes - target.ContentBytes);
        if (value.IsArray)
            value.ArrayContent.Holders++;

        // Only the reference, because every write comes through here and a copy of the whole value takes time.
        var replaced = target.IsArray ? target.ArrayContent : null;
        target = value;
        // Last, because the new value may be an element of the old one.
        if (replaced is not null)
            Release(replaced);
    }

    // Arrays that hold each other in a circle keep their holders. They stay charged until the run ends.
    private void Release(VMArray array)
    {
        if (--array.Holders > 0)
            return;

        // Not recursive: a script can nest arrays more deeply than the .NET stack allows.
        m_released.Push(array);
        while (m_released.TryPop(out var released))
        {
            Charge(-VMArray.SizeOf(released.Items.Length));
            if (released.ElementKind is VMValueKind.Undefined or VMValueKind.Float)
                continue;

            foreach (ref readonly var item in released.Items.AsSpan())
            {
                Charge(-item.ContentBytes);
                if (item.IsArray && --item.ArrayContent.Holders == 0)
                    m_released.Push(item.ArrayContent);
            }
        }
    }

    /// <summary>
    ///     Returns a human-readable dump of every set memory slot of the current chunk, in ascending slot order.
    ///     An array shows only its length, because many slots can hold the same large one.
    ///     Returns <c>"&lt;EMPTY&gt;"</c> when no slots have been written.
    /// </summary>
    public string DumpMemory()
    {
        StringBuilder sb = new();
        for (var slot = 0; slot < m_usedSlots; slot++)
        {
            var val = GetSlot(slot);
            if (!val.IsUndefined)
                sb.Append('[').Append(slot).Append("]: `").Append(val.ToShortString()).Append("`\n");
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
