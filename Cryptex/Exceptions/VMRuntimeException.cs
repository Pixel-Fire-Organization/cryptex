namespace Cryptex.Exceptions;

/// <summary>
///     A failed check of the VM. While a script runs, the executor catches it. A host sees it only when it calls a method
///     such as <c>VMValue.AsInteger</c> itself.
/// </summary>
public sealed class VMRuntimeException : Exception
{
    internal VMRuntimeException(ErrorCodes code, Exception? innerException = null)
        : base($"Runtime exception: {(int)code} | {code.ToMessage()}", innerException)
        => Code = code;

    public ErrorCodes Code { get; }
}