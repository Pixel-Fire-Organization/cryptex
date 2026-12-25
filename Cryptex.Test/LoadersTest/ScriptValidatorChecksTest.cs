using System.Numerics;
using Cryptex.VM.Execution.OperationCodes;
using Cryptex.VM.Execution.Scripts.Validation;

namespace Cryptex.Test.LoadersTest;

public sealed class ScriptValidatorChecksTest
{
    private static readonly VMValue One = VMValue.FromInteger(1);

    private static ScriptInstruction Load(int slot) => new(OpCodes.Load, [Args.Mem(slot), Args.Const(0)]);
    private static ScriptInstruction Cmp() => new(OpCodes.Cmp, [Args.Mem(0), Args.Mem(1)]);
    private static ScriptInstruction Jump(OpCodes code, int target) => new(code, [Args.Label(target)]);

    private static ScriptValidationError[] Errors(VMValue constant, params ScriptInstruction[] instructions)
        => ScriptValidator.Validate(Args.Build("checks", [constant], instructions)).Errors;

    private static void AssertError(ScriptValidationErrorCode code, int index, ScriptValidationError[] errors)
    {
        var error = Assert.Single(errors);
        Assert.Equal((code, "main", index), (error.Code, error.ChunkName, error.InstructionIndex));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(3)]
    [InlineData(int.MaxValue)]
    public void JumpOutOfTheChunk_IsReported(int target)
        => AssertError(ScriptValidationErrorCode.InvalidJumpTarget, 1, Errors(One, Load(0), Jump(OpCodes.Jmp, target)));

    [Fact]
    public void JumpInsideTheChunk_IsValid()
        => Assert.Empty(Errors(One, Load(0), Load(1), Cmp(), Jump(OpCodes.Jeq, 5), Jump(OpCodes.Jmp, 2), Load(2)));

    [Theory]
    [InlineData(OpCodes.Jeq)]
    [InlineData(OpCodes.Jnq)]
    [InlineData(OpCodes.Jls)]
    [InlineData(OpCodes.Jgr)]
    [InlineData(OpCodes.Jge)]
    [InlineData(OpCodes.Jle)]
    public void ConditionalJump_NeedsACmpDirectlyBefore(OpCodes code)
    {
        const ScriptValidationErrorCode MISSING = ScriptValidationErrorCode.MissingComparison;

        Assert.Empty(Errors(One, Cmp(), Jump(code, 0)));
        AssertError(MISSING, 0, Errors(One, Jump(code, 0)));
        AssertError(MISSING, 2, Errors(One, Cmp(), Load(2), Jump(code, 0)));
        // The first jump clears the flag.
        AssertError(MISSING, 2, Errors(One, Cmp(), Jump(code, 0), Jump(code, 0)));
        // The jump at the end skips the comparison.
        AssertError(MISSING, 1, Errors(One, Cmp(), Jump(code, 0), Jump(OpCodes.Jmp, 1)));
    }

    public static TheoryData<OpCodes> OpCodesWithIntegerConstant() =>
    [
        OpCodes.Nop, OpCodes.Exit, OpCodes.Crash, OpCodes.AddImm, OpCodes.SubImm, OpCodes.MulImm, OpCodes.DivImm,
        OpCodes.ModImm, OpCodes.Shl, OpCodes.Shr
    ];

    [Theory]
    [MemberData(nameof(OpCodesWithIntegerConstant))]
    public void ConstantOfTheWrongKind_IsReported(OpCodes code)
    {
        foreach (var constant in new[] { VMValue.FromFloat(1m), VMValue.FromString("1"), VMValue.Undefined })
            AssertError(ScriptValidationErrorCode.InvalidConstantKind, 0, Errors(constant, WithConstant(code)));

        Assert.Empty(Errors(OpCodeTableTest.ConstantFor(code), WithConstant(code)));
    }

    [Fact]
    public void Load_TakesEveryKind()
    {
        foreach (var constant in new[] { One, VMValue.FromFloat(1m), VMValue.FromString("1") })
            Assert.Empty(Errors(constant, Load(0)));
    }

    [Theory]
    [InlineData(OpCodes.DivImm, 0)]
    [InlineData(OpCodes.ModImm, 0)]
    [InlineData(OpCodes.Nop, -1)]
    [InlineData(OpCodes.Nop, int.MaxValue + 1L)]
    [InlineData(OpCodes.Shl, -1)]
    [InlineData(OpCodes.Shl, int.MaxValue + 1L)]
    [InlineData(OpCodes.Shr, -1)]
    [InlineData(OpCodes.Shr, int.MaxValue + 1L)]
    [InlineData(OpCodes.Crash, 1)]
    [InlineData(OpCodes.Crash, long.MaxValue)]
    public void ConstantThatAlwaysFails_IsReported(OpCodes code, long value)
        => AssertError(ScriptValidationErrorCode.InvalidConstantValue, 0,
            Errors(VMValue.FromInteger(new BigInteger(value)), WithConstant(code)));

    [Theory]
    [InlineData]
    [InlineData(OpCodes.Ret, OpCodes.Exit)]
    [InlineData(OpCodes.Jmp)]
    public void ChunkThatDoesNotEndWithRet_IsReported(params OpCodes[] codes)
    {
        var instructions = codes.Select(code => code switch
        {
            OpCodes.Exit => WithConstant(code),
            OpCodes.Jmp => Jump(code, 0),
            _ => new ScriptInstruction(code)
        }).ToArray();
        var script = new Script("end", [Args.Chunk("main", []), new ScriptChunk("open", instructions)], [One]);

        var error = Assert.Single(ScriptValidator.Validate(script).Errors);
        Assert.Equal((ScriptValidationErrorCode.MissingReturn, "open", codes.Length - 1),
            (error.Code, error.ChunkName, error.InstructionIndex));
    }

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(2, false)]
    [InlineData(int.MaxValue, false)]
    public void Call_NeedsAnExistingChunk(int chunk, bool valid)
    {
        var call = new ScriptInstruction(OpCodes.Call, [Args.Mem(0), Args.Label(chunk)]);
        var errors = ScriptValidator.Validate(new Script("call", [Args.Chunk("main", [call]), Args.Chunk("other", [])])).Errors;

        if (valid)
            Assert.Empty(errors);
        else
            AssertError(ScriptValidationErrorCode.InvalidCallTarget, 0, errors);
    }

    [Fact]
    public void ChunkOfACall_IsNotAJumpTarget()
    {
        // Chunk 1 is called. Instruction 1 is a jump that must only be reached through its comparison.
        var script = new Script("call", [
            Args.Chunk("main", [Cmp(), Jump(OpCodes.Jeq, 0), new ScriptInstruction(OpCodes.Call, [Args.Mem(0), Args.Label(1)])]),
            Args.Chunk("other", [])
        ]);

        Assert.Empty(ScriptValidator.Validate(script).Errors);
    }

    [Fact]
    public void Term_IsReported()
        => AssertError(ScriptValidationErrorCode.TermNotAllowed, 1, Errors(One, Load(0), new ScriptInstruction(OpCodes.Term)));

    [Fact]
    public void DuplicateChunkNames_AreReported()
    {
        var script = new Script("names",
            [Args.Chunk("main", []), Args.Chunk("a", []), Args.Chunk("a", []), Args.Chunk("A", [])]);

        var error = Assert.Single(ScriptValidator.Validate(script).Errors);
        Assert.Equal((ScriptValidationErrorCode.DuplicateChunkName, "a"), (error.Code, error.ChunkName));
    }

    [Fact]
    public void EveryByteThatIsNotAnOpCode_IsUnknown()
    {
        for (var value = (int)OpCodes.__LAST; value <= byte.MaxValue; value++)
            AssertError(ScriptValidationErrorCode.InvalidOpCode, 0, Errors(One, new ScriptInstruction((OpCodes)value)));

        // Reserved numbers of instructions that were dropped.
        foreach (var value in (int[])[44, 45])
            AssertError(ScriptValidationErrorCode.UnsupportedOpCode, 0, Errors(One, new ScriptInstruction((OpCodes)value)));
    }

    [Fact]
    public void AllProblems_AreReportedTogether()
    {
        var errors = Errors(VMValue.FromFloat(1m), new ScriptInstruction(OpCodes.Term), WithConstant(OpCodes.AddImm),
            Jump(OpCodes.Jeq, 9), new ScriptInstruction((OpCodes)200));

        Assert.Equal(
            [
                ScriptValidationErrorCode.InvalidOpCode, ScriptValidationErrorCode.InvalidJumpTarget,
                ScriptValidationErrorCode.InvalidConstantKind, ScriptValidationErrorCode.MissingComparison,
                ScriptValidationErrorCode.TermNotAllowed
            ],
            errors.Select(e => e.Code).Order());
    }

    private static ScriptInstruction WithConstant(OpCodes code) => code is OpCodes.Nop or OpCodes.Exit or OpCodes.Crash
        ? new ScriptInstruction(code, [Args.Const(0)])
        : new ScriptInstruction(code, [Args.Mem(0), Args.Const(0)]);
}
