using Cryptex.VM.Execution.OperationCodes;

namespace Cryptex.Test;

[Collection(ErrorOutput.NAME)]
public sealed class OverflowTest
{
    // Constants: [0]=largest float, [1]=smallest float, [2]=0.1, [3]=1 (int), [4]=int.MaxValue
    private static readonly VMValue[] Constants =
    [
        VMValue.FromFloat(decimal.MaxValue), VMValue.FromFloat(decimal.MinValue), VMValue.FromFloat(0.1m),
        VMValue.FromInteger(1), VMValue.FromInteger(int.MaxValue)
    ];

    [Theory]
    [InlineData(OpCodes.AddF, 0, 0)]
    [InlineData(OpCodes.AddF, 1, 1)]
    [InlineData(OpCodes.SubF, 0, 1)]
    [InlineData(OpCodes.SubF, 1, 0)]
    [InlineData(OpCodes.MulF, 0, 0)]
    [InlineData(OpCodes.MulF, 0, 1)]
    [InlineData(OpCodes.DivF, 0, 2)]
    [InlineData(OpCodes.DivF, 1, 2)]
    public void BinaryFloatOverflow_IsScriptError_AndChangesNothing(OpCodes code, int left, int right)
    {
        var executor = TestExecutor.Create(Args.Build("overflow", Constants,
            new ScriptInstruction(OpCodes.Load, [Args.Mem(0), Args.Const(left)]),
            new ScriptInstruction(OpCodes.Load, [Args.Mem(1), Args.Const(right)]),
            new ScriptInstruction(code, [Args.Mem(0), Args.Mem(1)])));

        AssertFails(executor, 2016);
        Assert.Equal(Constants[left], executor.GetValueInMemory(0));
        Assert.Equal(Constants[right], executor.GetValueInMemory(1));
    }

    [Theory]
    [InlineData(OpCodes.IncF, 0)]
    [InlineData(OpCodes.DecF, 1)]
    public void UnaryFloatOverflow_IsScriptError_AndChangesNothing(OpCodes code, int constant)
    {
        var executor = TestExecutor.Create(Args.Build("overflow", Constants,
            new ScriptInstruction(OpCodes.Load, [Args.Mem(0), Args.Const(constant)]),
            new ScriptInstruction(code, [Args.Mem(0)])));

        AssertFails(executor, 2016);
        Assert.Equal(Constants[constant], executor.GetValueInMemory(0));
    }

    [Fact]
    public void ShlByHugeAmount_IsScriptError_AndChangesNothing()
    {
        var executor = TestExecutor.Create(Args.Build("overflow", Constants,
            new ScriptInstruction(OpCodes.Load, [Args.Mem(0), Args.Const(3)]),
            new ScriptInstruction(OpCodes.Shl, [Args.Mem(0), Args.Const(4)])));

        AssertFails(executor, 2017);
        Assert.Equal(VMValue.FromInteger(1), executor.GetValueInMemory(0));
    }

    [Fact]
    public void ExecuteChunk_Overflow_IsScriptError()
    {
        var executor = TestExecutor.Create(Args.Build("overflow", Constants,
            new ScriptInstruction(OpCodes.Load, [Args.Mem(0), Args.Const(0)]),
            new ScriptInstruction(OpCodes.IncF, [Args.Mem(0)])));

        Assert.False(executor.ExecuteChunk());
    }

    [Fact]
    public void UnexpectedException_IsScriptError()
    {
        // Null operands make the instruction itself throw a NullReferenceException.
        var script = Args.Build("broken", [], new ScriptInstruction(OpCodes.Inc, null!));

        AssertFails(TestExecutor.Create(script), 2018);
        Assert.False(TestExecutor.Create(script).ExecuteChunk());
    }

    private static void AssertFails(Executor executor, int code)
    {
        var error = ErrorOutput.Capture(() => Assert.False(executor.ExecuteScript()));

        Assert.Contains($" {code} ", error);
        Assert.Equal(-1, executor.GetExitCode());
    }
}
