using Cryptex.VM.Execution.OperationCodes;

namespace Cryptex.Benchmarks.Benchmarks;

/// <summary>
///     Runs 30,000 instructions in one script, so that the cost of the run loop itself is visible.
///     The other benchmarks run a few instructions and mostly measure the creation of the executor.
/// </summary>
[MemoryDiagnoser]
public class LoopBenchmarks
{
    private Script m_script = null!;

    [GlobalSetup]
    public void Setup() => m_script = Build("loop", [VMValue.FromInteger(0), VMValue.FromInteger(10_000)],
        new ScriptInstruction(OpCodes.Load, [Mem(0), Const(0)]),
        new ScriptInstruction(OpCodes.Load, [Mem(1), Const(1)]),
        new ScriptInstruction(OpCodes.Inc, [Mem(0)]),
        new ScriptInstruction(OpCodes.Cmp, [Mem(0), Mem(1)]),
        new ScriptInstruction(OpCodes.Jls, [Label(2)]));

    [Benchmark] public bool IncLoop() => Run(m_script);
}
