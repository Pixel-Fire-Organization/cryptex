using System.Numerics;
using Cryptex.VM.Execution.OperationCodes;
using Cryptex.VM.Hooks;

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
    private Script m_callScript = null!;
    private Script m_argumentScript = null!;
    private Executor m_hookExecutor = null!;

    [GlobalSetup]
    public void Setup()
    {
        m_smallMathScript = BuildMath(1_000_003);
        m_largeMathScript = BuildMath((BigInteger.One << 100) + 3);
        m_callScript = BuildCalls([], []);
        m_argumentScript = BuildCalls(
            [new ScriptInstruction(OpCodes.Arg, [Mem(0)])],
            [new ScriptInstruction(OpCodes.Res, [Mem(0)])]);
        m_hookExecutor = new Executor(Validate(new Script("hooks",
        [
            Chunk("main",
                new ScriptInstruction(OpCodes.Load, [Mem(0), Const(0)]),
                new ScriptInstruction(OpCodes.Load, [Mem(1), Const(1)]),
                new ScriptInstruction(OpCodes.Arg, [Mem(0)]),
                new ScriptInstruction(OpCodes.Exec, [Mem(0), new ScriptInstructionArgument(0, InstructionArgumentType.External)]),
                new ScriptInstruction(OpCodes.Cmp, [Mem(0), Mem(1)]),
                new ScriptInstruction(OpCodes.Jls, [Label(2)]))
        ], [VMValue.FromInteger(0), VMValue.FromInteger(10_000)]) { Hooks = [HookSignature.Parse("Test::Next(int) -> int")] }));
        m_hookExecutor.Attach(new HookRegistry().Register(new NextHook()));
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

    // 10,000 calls, with the given instructions before each call and in the called chunk.
    private static Script BuildCalls(ScriptInstruction[] before, ScriptInstruction[] callee) => Validate(new Script("calls",
        [
            Chunk("main",
            [
                new ScriptInstruction(OpCodes.Load, [Mem(0), Const(0)]),
                new ScriptInstruction(OpCodes.Load, [Mem(1), Const(1)]),
                .. before,
                new ScriptInstruction(OpCodes.Call, [Mem(2), Label(1)]),
                new ScriptInstruction(OpCodes.Inc, [Mem(0)]),
                new ScriptInstruction(OpCodes.Cmp, [Mem(0), Mem(1)]),
                new ScriptInstruction(OpCodes.Jls, [Label(2)])
            ]),
            Chunk("callee", callee)
        ],
        [VMValue.FromInteger(0), VMValue.FromInteger(10_000)]));

    /// <summary>Adds <c>call</c> and <c>ret</c> to each round of <see cref="IncLoop" />.</summary>
    [Benchmark] public bool CallLoop() => Run(m_callScript);

    /// <summary>Adds <c>arg</c> and <c>res</c> to each round of <see cref="CallLoop" />.</summary>
    [Benchmark] public bool CallLoopWithArgument() => Run(m_argumentScript);

    /// <summary>Like <see cref="IncLoop" />, but a hook adds 1, so each round has an <c>arg</c> and an <c>exec</c>.</summary>
    [Benchmark] public bool HookLoop() => m_hookExecutor.ExecuteScript();

    private sealed class NextHook() : Hook<long, long>("Test::Next")
    {
        protected override long Execute(long number, CancellationToken cancellationToken) => number + 1;
    }

    [Benchmark] public bool IncLoop() => Run(m_script);

    [Benchmark] public bool SmallMathLoop() => Run(m_smallMathScript);

    [Benchmark] public bool LargeMathLoop() => Run(m_largeMathScript);
}
