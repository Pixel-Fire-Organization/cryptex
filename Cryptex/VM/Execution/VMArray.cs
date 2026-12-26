using System.Runtime.CompilerServices;

namespace Cryptex.VM.Execution;

/// <summary>
///     The elements of an array. Every value that holds the array points to the same object, so a change is seen
///     through all of them. Only the memory changes it, because it has to charge the elements.
/// </summary>
/// <param name="owner"><c>null</c> if the host created the array.</param>
/// <param name="items">Not copied.</param>
internal sealed class VMArray(ExecutorMemory? owner, VMValue[] items)
{
    // The object itself and what .NET adds to the elements, rounded up.
    private const int OVERHEAD = 64;

    internal ExecutorMemory? Owner { get; } = owner;

    internal VMValue[] Items { get; } = items;

    /// <summary>The kind of all elements that are not empty. The first one that is stored decides it.</summary>
    internal VMValueKind ElementKind { get; set; }

    /// <summary>How many slots, arguments, results and elements hold the array.</summary>
    internal int Holders { get; set; }

    /// <summary>The charge without the content of the elements.</summary>
    internal static long SizeOf(int length) => OVERHEAD + (long)length * Unsafe.SizeOf<VMValue>();
}
