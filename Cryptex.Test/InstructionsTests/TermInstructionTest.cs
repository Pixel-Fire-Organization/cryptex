using Cryptex.VM.Execution.OperationCodes;

namespace Cryptex.Test.InstructionsTests;

public sealed class TermInstructionTest
{
    // Slot 0 is set before `term` and slot 1 after it.
    private static Script TermScript() => Args.Build("term", [VMValue.FromInteger(1)],
        new ScriptInstruction(OpCodes.Load, [Args.Mem(0), Args.Const(0)]),
        new ScriptInstruction(OpCodes.Term),
        new ScriptInstruction(OpCodes.Load, [Args.Mem(1), Args.Const(0)]));

    [Fact]
    public void TestTerm_ExecuteScript_StopsWithExitCode()
    {
        var executor = TestExecutor.Create(TermScript());

        Assert.False(executor.ExecuteScript());
        AssertStopped(executor);
    }

    [Fact]
    public void TestTerm_ExecuteChunk_StopsWithExitCode()
    {
        var executor = TestExecutor.Create(TermScript());

        Assert.False(executor.ExecuteChunk());
        AssertStopped(executor);
    }

    private static void AssertStopped(Executor executor)
    {
        Assert.Equal(-2, executor.GetExitCode());
        Assert.Equal(VMValue.FromInteger(1), executor.GetValueInMemory(0));
        Assert.True(executor.GetValueInMemory(1).IsUndefined);
    }
}
