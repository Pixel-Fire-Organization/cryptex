using System.Numerics;
using Cryptex.VM.Execution.OperationCodes;

namespace Cryptex.Benchmarks.Benchmarks;

/// <summary>
///     Runs at least 30,000 instructions in one script, so that the cost of the run loop itself is visible.
///     The other benchmarks run a few instructions and mostly measure the creation of the executor.
/// </summary>
[MemoryDiagnoser]
public class LoopBenchmarks
{
    private Script m_script = null!;
    private Script m_smallMathScript = null!;
    private Script m_largeMathScript = null!;

    [GlobalSetup]
    public void Setup()
    {
        m_smallMathScript = BuildMath(1_000_003);
        m_largeMathScript = BuildMath((BigInteger.One << 100) + 3);
        m_script = Build("loop", [VMValue.FromInteger(0), VMValue.FromInteger(10_000)],
        new ScriptInstruction(OpCodes.Load, [Mem(0), Const(0)]),
        new ScriptInstruction(OpCodes.Load, [Mem(1), Const(1)]),
        new ScriptInstruction(OpCodes.Inc, [Mem(0)]),
        new ScriptInstruction(OpCodes.Cmp, [Mem(0), Mem(1)]),
        new ScriptInstruction(OpCodes.Jls, [Label(2)]));
    }

    // x = (x * 31 + i) % modulus, so the modulus decides how large the numbers are.
    private static Script BuildMath(BigInteger modulus) => Build("math",
        [VMValue.FromInteger(0), VMValue.FromInteger(10_000), VMValue.FromInteger(modulus - 1), VMValue.FromInteger(31), VMValue.FromInteger(modulus)],
        new ScriptInstruction(OpCodes.Load, [Mem(0), Const(0)]),
        new ScriptInstruction(OpCodes.Load, [Mem(1), Const(1)]),
        new ScriptInstruction(OpCodes.Load, [Mem(2), Const(2)]),
        new ScriptInstruction(OpCodes.MulImm, [Mem(2), Const(3)]),
        new ScriptInstruction(OpCodes.Add, [Mem(2), Mem(0)]),
        new ScriptInstruction(OpCodes.ModImm, [Mem(2), Const(4)]),
        new ScriptInstruction(OpCodes.Inc, [Mem(0)]),
        new ScriptInstruction(OpCodes.Cmp, [Mem(0), Mem(1)]),
        new ScriptInstruction(OpCodes.Jls, [Label(3)]));

    [Benchmark] public bool IncLoop() => Run(m_script);

    [Benchmark] public bool SmallMathLoop() => Run(m_smallMathScript);

    [Benchmark] public bool LargeMathLoop() => Run(m_largeMathScript);
}
