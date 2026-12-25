namespace Cryptex.VM.Execution.OperationCodes;

internal static class OpCodesExtensions
{
    /// <summary>Whether the opcode sets the compare flag, which a conditional jump then reads.</summary>
    internal static bool IsComparison(this OpCodes code) => code is OpCodes.Cmp or OpCodes.StrCmp;

    /// <summary>Returns <c>true</c> for a jump that reads the compare flag and therefore needs a comparison.</summary>
    internal static bool IsConditionalJump(this OpCodes code) => code is OpCodes.Jeq or OpCodes.Jnq or OpCodes.Jls
        or OpCodes.Jgr or OpCodes.Jge or OpCodes.Jle;
}
