using System.Numerics;
using Cryptex.VM.Execution.OperationCodes;

namespace Cryptex.VM.Execution.Scripts.Validation;

/// <summary>What an opcode demands of its constant, as far as that is known without running the script.</summary>
internal static class ConstantRules
{
    internal static bool NeedsInteger(OpCodes code) => code is OpCodes.Nop or OpCodes.Exit or OpCodes.Crash
        or OpCodes.AddImm or OpCodes.SubImm or OpCodes.MulImm or OpCodes.DivImm or OpCodes.ModImm
        or OpCodes.Shl or OpCodes.Shr or OpCodes.ArrCreate or OpCodes.ArrAccess or OpCodes.ArrSet
        or OpCodes.StrCreate or OpCodes.StrSub or OpCodes.StrChar;

    /// <returns>What is wrong with the value, or <c>null</c> when the opcode can use it.</returns>
    internal static string? FindProblem(OpCodes code, BigInteger value) => code switch
    {
        OpCodes.DivImm or OpCodes.ModImm when value.IsZero => "the divisor is zero",
        OpCodes.Nop or OpCodes.Shl or OpCodes.Shr or OpCodes.ArrCreate or OpCodes.ArrAccess or OpCodes.ArrSet
            or OpCodes.StrCreate or OpCodes.StrSub or OpCodes.StrChar when value.Sign < 0 => "it is negative",
        OpCodes.Nop or OpCodes.Shl or OpCodes.Shr when value > int.MaxValue => $"it is above {int.MaxValue}",
        OpCodes.Crash when !IsKnownErrorCode(value) => "it is not a known error code",
        _ => null
    };

    private static bool IsKnownErrorCode(BigInteger value) => value >= int.MinValue && value <= int.MaxValue &&
                                                              ((ErrorCodes)(int)value).ToMessage().Length > 0;
}
