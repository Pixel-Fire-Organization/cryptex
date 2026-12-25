using Cryptex.VM.Execution.OperationCodes;

namespace Cryptex.Test;

/// <summary>
///     These numbers are stored in saved scripts. Do not change a line here: a changed number gives every saved
///     script another meaning. New opcodes are added at the end.
/// </summary>
public sealed class StoredNumbersTest
{
    private static readonly (OpCodes Code, int Number)[] OpCodeNumbers =
    [
        (OpCodes.Term, 0), (OpCodes.Nop, 1), (OpCodes.Exit, 2), (OpCodes.Crash, 3),
        (OpCodes.GetError, 4), (OpCodes.Inc, 5), (OpCodes.Add, 6), (OpCodes.Sub, 7),
        (OpCodes.Dec, 8), (OpCodes.Mul, 9), (OpCodes.Div, 10), (OpCodes.IncF, 11),
        (OpCodes.AddF, 12), (OpCodes.SubF, 13), (OpCodes.DecF, 14), (OpCodes.MulF, 15),
        (OpCodes.DivF, 16), (OpCodes.Mod, 17), (OpCodes.AddImm, 18), (OpCodes.SubImm, 19),
        (OpCodes.MulImm, 20), (OpCodes.DivImm, 21), (OpCodes.ModImm, 22), (OpCodes.Arg, 23),
        (OpCodes.Exec, 24), (OpCodes.Call, 25), (OpCodes.Ret, 26), (OpCodes.Res, 27),
        (OpCodes.Cmp, 28), (OpCodes.Jmp, 29), (OpCodes.Jeq, 30), (OpCodes.Jnq, 31),
        (OpCodes.Jls, 32), (OpCodes.Jgr, 33), (OpCodes.Jge, 34), (OpCodes.Jle, 35),
        (OpCodes.Shl, 36), (OpCodes.Shr, 37), (OpCodes.And, 38), (OpCodes.Or, 39),
        (OpCodes.Xor, 40), (OpCodes.Not, 41), (OpCodes.Load, 42), (OpCodes.Free, 43),
        (OpCodes.ArrAccess, 46), (OpCodes.ArrCreate, 47),
        (OpCodes.ArrFree, 48), (OpCodes.ArrLen, 49), (OpCodes.ArrSet, 50), (OpCodes.StrCreate, 51),
        (OpCodes.StrSub, 52), (OpCodes.StrAppend, 53), (OpCodes.StrFree, 54), (OpCodes.StrNum, 55),
        (OpCodes.StrChar, 56), (OpCodes.Print, 57), (OpCodes.Read, 58), (OpCodes.ReadLine, 59),
        (OpCodes.Random, 60), (OpCodes.RandomF, 61), (OpCodes.ShlMem, 62), (OpCodes.ShrMem, 63),
        (OpCodes.NumStr, 64), (OpCodes.StrLen, 65), (OpCodes.StrCmp, 66), (OpCodes.StrFind, 67),
        (OpCodes.IToF, 68), (OpCodes.FToI, 69), (OpCodes.Pow, 70), (OpCodes.Neg, 71), (OpCodes.Abs, 72),
        (OpCodes.Min, 73), (OpCodes.Max, 74), (OpCodes.Swap, 75), (OpCodes.Type, 76), (OpCodes.JErr, 77),
    ];

    // Never built, and never to be used for something else.
    private static readonly int[] s_droppedNumbers = [44, 45];

    [Fact]
    public void OpCodes_KeepTheirNumbers()
    {
        Assert.All(OpCodeNumbers, x => Assert.Equal(x.Number, (int)x.Code));

        // A new opcode has to be listed here as well.
        Assert.Equal((int)OpCodes.__LAST, OpCodeNumbers.Length + s_droppedNumbers.Length);
        Assert.DoesNotContain(OpCodeNumbers, x => s_droppedNumbers.Contains(x.Number));
        Assert.Equal(OpCodeNumbers.Length + 1, Enum.GetValues<OpCodes>().Distinct().Count());
    }

    [Fact]
    public void OperandTypes_KeepTheirNumbers() => Assert.Equal(
        [(InstructionArgumentType.Empty, 0), (InstructionArgumentType.Constant, 1),
            (InstructionArgumentType.MemoryAddress, 2), (InstructionArgumentType.Label, 3),
            (InstructionArgumentType.External, 4)],
        Enum.GetValues<InstructionArgumentType>().Select(x => (x, (int)x)));

    [Fact]
    public void ValueKinds_KeepTheirNumbers() => Assert.Equal(
        [(VMValueKind.Undefined, 0), (VMValueKind.Integer, 1), (VMValueKind.Float, 2), (VMValueKind.String, 3), (VMValueKind.Array, 4)],
        Enum.GetValues<VMValueKind>().Select(x => (x, (int)x)));
}
