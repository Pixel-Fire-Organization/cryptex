namespace Cryptex.VM.Execution.OperationCodes;

internal static class OpCodesExtensions
{
    /// <summary>
    ///     Returns the <see cref="OpCodeInfo" /> for this opcode, selecting the instruction
    ///     implementation appropriate for <paramref name="scriptVersion" />.
    /// </summary>
    internal static OpCodeInfo GetInfo(this OpCodes code, int scriptVersion)
        => OpCodeInfo.Get(code, scriptVersion);

    /// <summary>Returns <c>true</c> for a jump that reads the compare flag and therefore needs a <c>cmp</c>.</summary>
    internal static bool IsConditionalJump(this OpCodes code) => code is OpCodes.Jeq or OpCodes.Jnq or OpCodes.Jls
        or OpCodes.Jgr or OpCodes.Jge or OpCodes.Jle;
}