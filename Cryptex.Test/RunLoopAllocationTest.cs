using Cryptex.VM.Execution.OperationCodes;

namespace Cryptex.Test;

public sealed class RunLoopAllocationTest
{
    private static long AllocatedByLoop(int rounds)
    {
        var executor = TestExecutor.Create(Args.Build("loop", [VMValue.FromInteger(0), VMValue.FromInteger(rounds)],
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
    public void MoreRounds_AllocateNoObjects()
    {
        AllocatedByLoop(10); // Whatever is created once.

        var more = AllocatedByLoop(10_000) - AllocatedByLoop(10);

        // The runtime itself may allocate a little now and then. One object per round would be at least 240,000 bytes.
        Assert.InRange(more, -10_000, 10_000);
    }
}
