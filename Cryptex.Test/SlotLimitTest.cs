using Cryptex.VM.Execution.OperationCodes;
using Cryptex.VM.Execution.Scripts.Loaders;
using Cryptex.VM.Execution.Scripts.Validation;

namespace Cryptex.Test;

public sealed class SlotLimitTest
{
    private const int HIGHEST = ExecutorLimits.DEFAULT_HIGHEST_SLOT;

    private static Script LoadInto(int slot) => Args.Build("slot", [VMValue.FromInteger(1)],
        new ScriptInstruction(OpCodes.Load, [Args.Mem(slot), Args.Const(0)]));

    [Fact]
    public void HighestSlot_CanBeUsed()
    {
        var executor = TestExecutor.Create(LoadInto(HIGHEST));

        Assert.True(ScriptValidator.Validate(LoadInto(HIGHEST)).IsValid);
        Assert.True(executor.ExecuteScript());
        Assert.Equal(VMValue.FromInteger(1), executor.GetValueInMemory(HIGHEST));
    }

    [Theory]
    [InlineData(10_000_000)]
    [InlineData(int.MaxValue)]
    public void SlotAboveMaximum_FailsWithoutAllocatingPages(int slot)
    {
        var executor = TestExecutor.Create(LoadInto(slot));

        var before = GC.GetAllocatedBytesForCurrentThread();
        Assert.False(executor.ExecuteScript());

        Assert.True(GC.GetAllocatedBytesForCurrentThread() - before < 1_000_000);
        Assert.Equal(ErrorCodes.VM2020_SlotAboveMaximum, executor.LastError!.Code);
    }

    [Theory]
    [MemberData(nameof(OpCodeTableTest.BuiltOpCodes), MemberType = typeof(OpCodeTableTest))]
    public void EveryInstruction_ChecksEverySlotOperand(OpCodes code)
    {
        var lists = OpCodeTableTest.ValidOperandLists(code).ToArray();
        // A conditional jump is never valid alone. It has no slot operands.
        Assert.True(lists.Length > 0 || code is >= OpCodes.Jeq and <= OpCodes.Jle);
        foreach (var operands in lists)
        {
            for (var i = 0; i < operands.Length; i++)
            {
                if (operands[i].Type != InstructionArgumentType.MemoryAddress)
                    continue;

                AssertRejected(code, [.. operands[..i], Args.Mem(-1), .. operands[(i + 1)..]], 2007);
                AssertRejected(code, [.. operands[..i], Args.Mem(HIGHEST + 1), .. operands[(i + 1)..]], 2020);
            }
        }
    }

    [Fact]
    public void Host_CanChangeTheLimit()
    {
        var low = new ExecutorLimits { HighestSlot = 10 };
        var high = new ExecutorLimits { HighestSlot = HIGHEST + 1 };

        Assert.True(TestExecutor.Create(LoadInto(10), low).ExecuteScript());
        Assert.False(TestExecutor.Create(LoadInto(11), low).ExecuteScript());
        Assert.False(ScriptValidator.Validate(LoadInto(11), low).IsValid);

        Assert.True(TestExecutor.Create(LoadInto(HIGHEST + 1), high).ExecuteScript());
        Assert.True(ScriptValidator.Validate(LoadInto(HIGHEST + 1), high).IsValid);
    }

    [Fact]
    public void Loader_UsesTheLimit()
    {
        var data = ScriptLoader.Save(LoadInto(HIGHEST + 1));
        var high = new ExecutorLimits { HighestSlot = HIGHEST + 1 };

        Assert.Null(ScriptLoader.Load(data, LoadersTest.FileBytes.AllowDebug));
        Assert.Null(ScriptLoader.LoadAndValidate(data, out _, LoadersTest.FileBytes.AllowDebug));
        Assert.NotNull(ScriptLoader.Load(data, LoadersTest.FileBytes.AllowDebug with { Limits = high }));
        Assert.NotNull(ScriptLoader.LoadAndValidate(data, out _, LoadersTest.FileBytes.AllowDebug with { Limits = high }));
    }

    [Fact]
    public void NegativeLimit_IsRefused()
        => Assert.Throws<ArgumentOutOfRangeException>(() => new ExecutorLimits { HighestSlot = -1 });

    private static void AssertRejected(OpCodes code, ScriptInstructionArgument[] operands, int runtimeError)
    {
        var script = OpCodeTableTest.BuildScript(code, operands);
        var error = Assert.Single(ScriptValidator.Validate(script).Errors);
        Assert.Equal(ScriptValidationErrorCode.SlotOutOfRange, error.Code);
        Assert.Equal(("main", 0), (error.ChunkName, error.InstructionIndex));

        var executor = TestExecutor.Create(script);
        Assert.False(executor.ExecuteScript());
        Assert.Equal(runtimeError, (int)executor.LastError!.Code);
        Assert.Equal("<EMPTY>", executor.DumpMemory());
    }
}
