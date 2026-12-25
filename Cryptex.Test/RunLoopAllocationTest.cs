using Cryptex.VM.Execution.OperationCodes;

namespace Cryptex.Test;

public sealed class RunLoopAllocationTest
{
    private static long AllocatedByLoop(int rounds)
    {
        var executor = new Executor(Args.Build("loop", [VMValue.FromInteger(0), VMValue.FromInteger(rounds)],
            new ScriptInstruction(OpCodes.Load, [Args.Mem(0), Args.Const(0)]),
            new ScriptInstruction(OpCodes.Load, [Args.Mem(1), Args.Const(1)]),
            new ScriptInstruction(OpCodes.Inc, [Args.Mem(0)]),
            new ScriptInstruction(OpCodes.Cmp, [Args.Mem(0), Args.Mem(1)]),
            new ScriptInstruction(OpCodes.Jls, [Args.Label(2)])));

        var before = GC.GetAllocatedBytesForCurrentThread();
        Assert.True(executor.ExecuteScript());
        return GC.GetAllocatedBytesForCurrentThread() - before;
    }

    [Fact]
    public void MoreRounds_AllocateNothingMore()
    {
        AllocatedByLoop(10); // Whatever is created once.

        Assert.Equal(AllocatedByLoop(10), AllocatedByLoop(10_000));
    }
}
