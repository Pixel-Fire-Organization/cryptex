using Cryptex.VM.Execution.OperationCodes;

namespace Cryptex.Benchmarks.Benchmarks;

/// <summary>Benchmarks for conversions, additional math and helpers. Each script loads its operands and runs one instruction, again and again.</summary>
[MemoryDiagnoser]
public class HelperBenchmarks
{
    private static readonly VMValue[] Constants =
        [VMValue.FromInteger(-7), VMValue.FromInteger(20), VMValue.FromFloat(2.75m)];

    private readonly Dictionary<OpCodes, Script> m_scripts = [];
    private Script m_largePow = null!;

    [GlobalSetup]
    public void Setup()
    {
        Add(OpCodes.IToF, [0], Mem(0));
        Add(OpCodes.FToI, [2], Mem(0));
        Add(OpCodes.Pow, [0, 1], Mem(0), Mem(1));
        Add(OpCodes.Neg, [0], Mem(0));
        Add(OpCodes.Abs, [0], Mem(0));
        Add(OpCodes.Min, [1, 0], Mem(0), Mem(1));
        Add(OpCodes.Max, [0, 1], Mem(0), Mem(1));
        Add(OpCodes.Swap, [0, 1], Mem(0), Mem(1));
        Add(OpCodes.Type, [0], Mem(1), Mem(0));
        Add(OpCodes.JErr, [], Label(1));
        m_largePow = Build("pow", [VMValue.FromInteger(3), VMValue.FromInteger(41_000)],
            new ScriptInstruction(OpCodes.Load, [Mem(0), Const(0)]), new ScriptInstruction(OpCodes.Load, [Mem(1), Const(1)]),
            new ScriptInstruction(OpCodes.Pow, [Mem(0), Mem(1)]));
    }

    private void Add(OpCodes code, int[] constants, params ScriptInstructionArgument[] operands)
        => m_scripts[code] = Create(code, constants, operands);

    private static Script Create(OpCodes code, int[] constants, params ScriptInstructionArgument[] operands)
        => BuildRepeated("helpers", Constants,
        [
            .. constants.Select((constant, slot) => new ScriptInstruction(OpCodes.Load, [Mem(slot), Const(constant)])),
            new ScriptInstruction(code, operands)
        ]);

    [Benchmark] public bool IToF() => Run(m_scripts[OpCodes.IToF]);
    [Benchmark] public bool FToI() => Run(m_scripts[OpCodes.FToI]);
    [Benchmark] public bool Pow()  => Run(m_scripts[OpCodes.Pow]);
    [Benchmark] public bool Neg()  => Run(m_scripts[OpCodes.Neg]);
    [Benchmark] public bool Abs()  => Run(m_scripts[OpCodes.Abs]);
    [Benchmark] public bool Min()  => Run(m_scripts[OpCodes.Min]);
    [Benchmark] public bool Max()  => Run(m_scripts[OpCodes.Max]);
    [Benchmark] public bool Swap() => Run(m_scripts[OpCodes.Swap]);
    [Benchmark] public bool Type() => Run(m_scripts[OpCodes.Type]);
    [Benchmark] public bool JErr() => Run(m_scripts[OpCodes.JErr]);

    /// <summary>Close to the largest result that the default limit allows.</summary>
    [Benchmark] public bool PowLarge() => Run(m_largePow);
}
