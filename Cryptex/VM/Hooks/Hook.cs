using Cryptex.VM.Execution;

namespace Cryptex.VM.Hooks;

/// <summary>
///     A function of the application that scripts can call with <c>exec</c>. Inherit from one of the typed classes, such
///     as <see cref="Hook{T1,TResult}" />, or from this one if the types are known only at run time.
/// </summary>
/// <remarks>
///     A hook runs with all rights of the application, and a script may call it in any order, as often as it likes and
///     with any values of the declared types. Cryptex cannot make an unsafe hook safe:
///     <list type="bullet">
///         <item>Check ranges, lengths and formats of every argument.</item>
///         <item>Offer narrow actions, not general ones such as "run command" or "open any file".</item>
///         <item>Never pass on file paths, URLs, SQL or shell text without an allow list.</item>
///         <item>Expect repeated calls, and do not rely on their order.</item>
///         <item>Return soon. The instruction budget does not count time inside a hook.</item>
///         <item>Return only what the script needs, and keep secrets out of it.</item>
///     </list>
/// </remarks>
public abstract class Hook
{
    protected Hook(HookSignature signature)
    {
        ArgumentNullException.ThrowIfNull(signature);
        Signature = signature;
    }

    public HookSignature Signature { get; }

    /// <summary>
    ///     Does the work, on the thread that runs the script. An exception stops the script. The hook must not run the
    ///     executor that is calling it.
    /// </summary>
    /// <param name="arguments">Their number and kinds were already checked against the signature.</param>
    /// <param name="cancellationToken">The token of the run.</param>
    /// <returns>A value of the declared kind, or <see cref="VMValue.Undefined" /> if the hook has no result.</returns>
    protected internal abstract VMValue Execute(ReadOnlySpan<VMValue> arguments, CancellationToken cancellationToken);

    /// <summary>Fails for a number that does not fit in the C# type of its parameter.</summary>
    internal virtual void CheckRanges(ReadOnlySpan<VMValue> arguments)
    {
    }
}
