using System.Numerics;
using Cryptex.VM.Execution.OperationCodes;
using Cryptex.VM.Execution.Scripts.Validation;

namespace Cryptex.Test.InstructionsTests;

/// <summary>Runs all four shift instructions through the validator and then through the executor.</summary>
[Collection(ErrorOutput.NAME)]
public sealed class ShiftInstructionTest
{
    private static bool TakesConstant(OpCodes code) => code is OpCodes.Shl or OpCodes.Shr;

    // The value is in slot 0 and the amount in slot 1.
    private static Script Build(OpCodes code, VMValue value, VMValue amount) => Args.Build("shift", [value, amount],
        new ScriptInstruction(OpCodes.Load, [Args.Mem(0), Args.Const(0)]),
        new ScriptInstruction(OpCodes.Load, [Args.Mem(1), Args.Const(1)]),
        new ScriptInstruction(code, [Args.Mem(0), TakesConstant(code) ? Args.Const(1) : Args.Mem(1)]));

    [Theory]
    [InlineData(OpCodes.Shl, 5, 3, 40)]
    [InlineData(OpCodes.Shl, -5, 3, -40)]
    [InlineData(OpCodes.Shl, 5, 0, 5)]
    [InlineData(OpCodes.Shr, 40, 3, 5)]
    [InlineData(OpCodes.Shr, -7, 1, -4)]
    [InlineData(OpCodes.Shr, 1, int.MaxValue, 0)]
    [InlineData(OpCodes.ShlMem, 5, 3, 40)]
    [InlineData(OpCodes.ShlMem, -5, 3, -40)]
    [InlineData(OpCodes.ShlMem, 5, 0, 5)]
    [InlineData(OpCodes.ShrMem, 40, 3, 5)]
    [InlineData(OpCodes.ShrMem, -7, 1, -4)]
    [InlineData(OpCodes.ShrMem, 1, int.MaxValue, 0)]
    public void Shift_ValidatedScript_GivesResult(OpCodes code, int value, int amount, int expected)
    {
        var script = Build(code, VMValue.FromInteger(value), VMValue.FromInteger(amount));
        var executor = TestExecutor.Create(script);

        Assert.True(ScriptValidator.Validate(script).IsValid);
        Assert.True(executor.ExecuteScript());
        Assert.Equal(VMValue.FromInteger(expected), executor.GetValueInMemory(0));
        Assert.Equal(VMValue.FromInteger(amount), executor.GetValueInMemory(1));
    }

    [Theory]
    [InlineData(OpCodes.Shl)]
    [InlineData(OpCodes.Shr)]
    [InlineData(OpCodes.ShlMem)]
    [InlineData(OpCodes.ShrMem)]
    public void Shift_BadValues_FailAndChangeNothing(OpCodes code)
    {
        var five = VMValue.FromInteger(5);

        AssertFails(code, five, VMValue.FromInteger(-1), 2019);
        AssertFails(code, five, VMValue.FromInteger(new BigInteger(int.MaxValue) + 1), 2012);
        AssertFails(code, five, VMValue.FromFloat(1.5m), 2011);
        AssertFails(code, five, VMValue.FromString("1"), 2011);
        AssertFails(code, VMValue.FromFloat(1.5m), five, 2011);
    }

    [Fact]
    public void ShlMem_HugeAmount_Fails()
        => AssertFails(OpCodes.ShlMem, VMValue.FromInteger(1), VMValue.FromInteger(int.MaxValue), 2017);

    [Theory]
    [InlineData(OpCodes.ShlMem, 24)]
    [InlineData(OpCodes.ShrMem, 0)]
    public void ShiftMem_BySameSlot_UsesTheOriginalValue(OpCodes code, int expected)
    {
        var executor = TestExecutor.Create(Args.Build("same", [VMValue.FromInteger(3)],
            new ScriptInstruction(OpCodes.Load, [Args.Mem(0), Args.Const(0)]),
            new ScriptInstruction(code, [Args.Mem(0), Args.Mem(0)])));

        Assert.True(executor.ExecuteScript());
        Assert.Equal(VMValue.FromInteger(expected), executor.GetValueInMemory(0));
    }

    [Theory]
    [InlineData(OpCodes.ShlMem)]
    [InlineData(OpCodes.ShrMem)]
    public void ShiftMem_EmptySlots_Fail(OpCodes code)
    {
        var emptyAmount = TestExecutor.Create(Args.Build("empty", [VMValue.FromInteger(5)],
            new ScriptInstruction(OpCodes.Load, [Args.Mem(0), Args.Const(0)]),
            new ScriptInstruction(code, [Args.Mem(0), Args.Mem(1)])));

        Assert.False(emptyAmount.ExecuteScript());
        Assert.Equal(VMValue.FromInteger(5), emptyAmount.GetValueInMemory(0));
        Assert.False(TestExecutor.Create(Args.Build("empty", [], new ScriptInstruction(code, [Args.Mem(0), Args.Mem(1)])))
            .ExecuteScript());
    }

    private static void AssertFails(OpCodes code, VMValue value, VMValue amount, int error)
    {
        var executor = TestExecutor.Create(Build(code, value, amount));

        Assert.False(executor.ExecuteScript());
        Assert.Equal(error, (int)executor.LastError!.Code);
        Assert.Equal(value, executor.GetValueInMemory(0));
        Assert.Equal(amount, executor.GetValueInMemory(1));
    }
}
