using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Cryptex.Exceptions;

namespace Cryptex.VM.Execution;

/// <summary>
///     The open calls of a script, with their arguments and results. It belongs to the VM, because .NET ends the whole
///     process when its own stack overflows.
/// </summary>
internal sealed class CallStack(ExecutorMemory memory)
{
    private static readonly int s_frameBytes = Unsafe.SizeOf<CallFrame>();
    private static readonly int s_valueBytes = Unsafe.SizeOf<VMValue>();

    private readonly List<CallFrame> m_frames = [];

    // Of the next call. A chunk that returns drops the ones that it did not use.
    private readonly List<VMValue> m_arguments = [];

    private VMValue m_result;

    internal bool IsEmpty => m_frames.Count == 0;

    /// <summary>The arguments that were collected for the next call. Valid until one is added or dropped.</summary>
    internal ReadOnlySpan<VMValue> Arguments => CollectionsMarshal.AsSpan(m_arguments);

    internal void Clear()
    {
        m_frames.Clear();
        m_arguments.Clear();
        m_result = VMValue.Undefined;
    }

    internal void AddArgument(VMValue value)
    {
        if (m_arguments.Count >= memory.Limits.MaxCallArguments)
            throw new VMRuntimeException(ErrorCodes.VM2028_TooManyCallArguments);

        memory.Charge(s_valueBytes);
        memory.Hold(value);
        m_arguments.Add(value);
    }

    /// <summary>Sets the result of the current call. A later one replaces it.</summary>
    internal void SetResult(VMValue value)
    {
        if (IsEmpty)
            throw new VMRuntimeException(ErrorCodes.VM2029_ReturnWithoutCall);

        // An array stays in its slot meanwhile, so it cannot lose its last holder here.
        memory.Drop(m_result);
        m_result = VMValue.Undefined;
        memory.Hold(value);
        m_result = value;
    }

    /// <summary>Opens a call. Its arguments are then in its first slots.</summary>
    /// <param name="chunk">The chunk that calls.</param>
    /// <param name="nextInstruction">Where that chunk continues.</param>
    /// <param name="resultSlot">The slot of that chunk for the result.</param>
    internal void Enter(int chunk, int nextInstruction, int resultSlot)
    {
        if (m_frames.Count >= memory.Limits.MaxCallDepth)
            throw new VMRuntimeException(ErrorCodes.VM2027_CallDepthExceeded);

        memory.Charge(s_frameBytes);
        m_frames.Add(new CallFrame(chunk, nextInstruction, resultSlot, memory.OpenWindow(), m_result));
        m_result = VMValue.Undefined;

        for (var i = 0; i < m_arguments.Count; i++)
        {
            memory.Charge(-s_valueBytes);
            memory.MoveToSlot(i, m_arguments[i]);
        }

        m_arguments.Clear();
    }

    internal void DropArguments()
    {
        foreach (var argument in m_arguments)
        {
            memory.Charge(-s_valueBytes);
            memory.Drop(argument);
        }

        m_arguments.Clear();
    }

    /// <summary>Closes the last call and stores its result in the slot that the caller asked for.</summary>
    internal CallFrame Leave()
    {
        DropArguments();

        var frame = m_frames[^1];
        m_frames.RemoveAt(m_frames.Count - 1);
        memory.CloseWindow(frame.Slots);

        var result = m_result;
        m_result = frame.Result;
        memory.Charge(-s_frameBytes);
        memory.MoveToSlot(frame.ResultSlot, result);
        return frame;
    }
}
