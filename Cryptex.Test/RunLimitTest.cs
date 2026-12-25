using System.Diagnostics;
using Cryptex.VM.Execution.OperationCodes;

namespace Cryptex.Test;

[Collection(ErrorOutput.NAME)]
public sealed class RunLimitTest
{
    // Much more than any wait below should take, and much less than the waits that are cut short.
    private static readonly TimeSpan s_quickly = TimeSpan.FromSeconds(20);

    private static readonly ScriptInstruction s_increment = new(OpCodes.Inc, [Args.Mem(0)]);

    private static Script Endless() => Args.Build("endless", [VMValue.FromInteger(0)],
        new ScriptInstruction(OpCodes.Load, [Args.Mem(0), Args.Const(0)]), s_increment,
        new ScriptInstruction(OpCodes.Jmp, [Args.Label(1)]));

    private static Script Waits(params int[] milliseconds) => Args.Build("waits",
        [.. milliseconds.Select(ms => VMValue.FromInteger(ms))],
        [.. milliseconds.Select((_, i) => new ScriptInstruction(OpCodes.Nop, [Args.Const(i)]))]);

    private static void AssertFails(bool succeeded, Executor executor, ErrorCodes code)
    {
        Assert.False(succeeded);
        Assert.Equal(code, executor.LastError!.Code);
    }

    [Fact]
    public void EndlessLoop_StopsAtTheBudget()
    {
        var executor = TestExecutor.Create(Endless(), new ExecutorLimits { MaxInstructions = 1_001 });

        for (var run = 0; run < 2; run++) // The budget is for each run.
        {
            AssertFails(executor.ExecuteScript(), executor, ErrorCodes.VM2025_InstructionBudgetExceeded);
            Assert.Equal(VMValue.FromInteger(500), executor.GetValueInMemory(0));
        }
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(1, false)]
    [InlineData(0, false)]
    public void Budget_CountsExactly(long budget, bool succeeds)
    {
        var script = Args.Build("two", [VMValue.FromInteger(0)],
            new ScriptInstruction(OpCodes.Load, [Args.Mem(0), Args.Const(0)]), s_increment);

        Assert.Equal(succeeds, TestExecutor.Create(script, new ExecutorLimits { MaxInstructions = budget }).ExecuteScript());
    }

    [Fact]
    public void EndlessLoop_StopsWhenCancelled()
    {
        var executor = TestExecutor.Create(Endless());
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));

        AssertFails(executor.ExecuteScript(cancellation.Token), executor, ErrorCodes.VM2026_ExecutionCancelled);
        AssertFails(executor.ExecuteChunk(0, cancellation.Token), executor, ErrorCodes.VM2026_ExecutionCancelled);
        AssertFails(executor.ExecuteChunk("main", cancellation.Token), executor, ErrorCodes.VM2026_ExecutionCancelled);
        Assert.Equal("<EMPTY>", executor.DumpMemory());
    }

    [Fact]
    public void CancelledRun_DoesNotAffectTheNextOne()
    {
        var executor = TestExecutor.Create(Waits(0));

        Assert.False(executor.ExecuteScript(new CancellationToken(true)));
        Assert.True(executor.ExecuteScript());
    }

    [Fact]
    public void LongWait_EndsWhenCancelled()
    {
        var executor = TestExecutor.Create(Waits(60_000));
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));
        var time = Stopwatch.StartNew();

        AssertFails(executor.ExecuteScript(cancellation.Token), executor, ErrorCodes.VM2026_ExecutionCancelled);
        Assert.True(time.Elapsed < s_quickly);
    }

    [Fact]
    public void AllWaitsOfARun_CountTogether()
    {
        var limits = new ExecutorLimits { MaxWaitTime = TimeSpan.FromMilliseconds(20) };
        var enough = TestExecutor.Create(Waits(10, 10, 0), limits);
        Assert.True(enough.ExecuteScript());
        Assert.True(enough.ExecuteScript());

        var tooMuch = TestExecutor.Create(Waits(10, 10, 1), limits);
        AssertFails(tooMuch.ExecuteScript(), tooMuch, ErrorCodes.VM2036_WaitLimitExceeded);
        Assert.Equal(2, tooMuch.LastError!.InstructionIndex);
    }

    [Fact]
    public void WaitAboveTheDefaultLimit_IsRefusedAtOnce()
    {
        var executor = TestExecutor.Create(Waits(60_001));
        var time = Stopwatch.StartNew();

        AssertFails(executor.ExecuteScript(), executor, ErrorCodes.VM2036_WaitLimitExceeded);
        Assert.True(time.Elapsed < s_quickly);
    }

    [Fact]
    public void Wait_WithATokenThatIsNotCancelled_Finishes()
    {
        using var cancellation = new CancellationTokenSource();

        Assert.True(TestExecutor.Create(Waits(5)).ExecuteScript(cancellation.Token));
    }

    [Fact]
    public void NegativeLimits_AreRefused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ExecutorLimits { MaxInstructions = -1 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new ExecutorLimits { MaxWaitTime = TimeSpan.FromTicks(-1) });
    }
}
