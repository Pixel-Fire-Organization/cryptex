using Cryptex.VM.Execution.OperationCodes;

namespace Cryptex.Test;

public sealed class ScriptConsoleTest
{
    // Prints 0 and every number up to the last one.
    private static Script Counter(int last) => Args.Build("counter", [VMValue.FromInteger(0), VMValue.FromInteger(last)],
        new ScriptInstruction(OpCodes.Load, [Args.Mem(0), Args.Const(0)]),
        new ScriptInstruction(OpCodes.Load, [Args.Mem(1), Args.Const(1)]),
        new ScriptInstruction(OpCodes.Print, [Args.Mem(0)]),
        new ScriptInstruction(OpCodes.Inc, [Args.Mem(0)]),
        new ScriptInstruction(OpCodes.Cmp, [Args.Mem(0), Args.Mem(1)]),
        new ScriptInstruction(OpCodes.Jle, [Args.Label(2)]));

    [Fact]
    public void ParallelExecutors_WriteToTheirOwnOutput()
    {
        var script = Counter(5_000);
        Assert.True(TestExecutor.Create(script).ExecuteScript());

        Parallel.For(0, 8, _ =>
        {
            var lines = new List<string>();
            var executor = new Executor(script) { Console = new ScriptConsole { Output = lines.Add } };

            Assert.True(executor.ExecuteScript());
            Assert.Equal(Enumerable.Range(0, 5_001).Select(i => i.ToString()), lines);
        });
    }

    [Fact]
    public void Console_IsOffByDefault()
    {
        var executor = TestExecutor.Create(Counter(3));

        Assert.Null(executor.Console);
        Assert.True(executor.ExecuteScript());
        Assert.Null(executor.PendingError);
    }

    [Fact]
    public void Console_CanBeTurnedOffDuringTheRun()
    {
        var lines = new List<string>();
        var executor = TestExecutor.Create(Counter(3));
        executor.Console = new ScriptConsole
        {
            Output = line =>
            {
                lines.Add(line);
                if (line == "1")
                    executor.Console = null;
            }
        };

        Assert.True(executor.ExecuteScript());
        Assert.Equal(["0", "1"], lines);
    }
}
