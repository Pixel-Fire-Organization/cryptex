using Cryptex.VM.Execution.OperationCodes;

namespace Cryptex.Benchmarks.Benchmarks;

/// <summary>
///     Benchmarks for bitwise instructions: And, Or, Xor, Not, Shl, Shr, ShlMem, ShrMem.
/// </summary>
[MemoryDiagnoser]
public class BitwiseBenchmarks
{
    private static readonly VMValue[] Constants =
    [
        VMValue.FromInteger(0xFF00), // const[0]
        VMValue.FromInteger(0x00FF), // const[1]
        VMValue.FromInteger(1)       // const[2] — shift amount for Shl/Shr
    ];

    private Script m_andScript  = null!;
    private Script m_orScript   = null!;
    private Script m_xorScript  = null!;
    private Script m_notScript  = null!;
    private Script m_shlScript  = null!;
    private Script m_shrScript  = null!;
    private Script m_shlMemScript = null!;
    private Script m_shrMemScript = null!;

    [GlobalSetup]
    public void Setup()
    {
        m_andScript = BuildRepeated("and", Constants,
            new ScriptInstruction(OpCodes.Load, [Mem(1), Const(0)]),
            new ScriptInstruction(OpCodes.Load, [Mem(2), Const(1)]),
            new ScriptInstruction(OpCodes.And,  [Mem(1), Mem(2)]));

        m_orScript = BuildRepeated("or", Constants,
            new ScriptInstruction(OpCodes.Load, [Mem(1), Const(0)]),
            new ScriptInstruction(OpCodes.Load, [Mem(2), Const(1)]),
            new ScriptInstruction(OpCodes.Or,   [Mem(1), Mem(2)]));

        m_xorScript = BuildRepeated("xor", Constants,
            new ScriptInstruction(OpCodes.Load, [Mem(1), Const(0)]),
            new ScriptInstruction(OpCodes.Load, [Mem(2), Const(1)]),
            new ScriptInstruction(OpCodes.Xor,  [Mem(1), Mem(2)]));

        m_notScript = BuildRepeated("not", Constants,
            new ScriptInstruction(OpCodes.Load, [Mem(1), Const(0)]),
            new ScriptInstruction(OpCodes.Not,  [Mem(1)]));

        // Shl/Shr: shift amount must be a Constant arg.
        m_shlScript = BuildRepeated("shl", Constants,
            new ScriptInstruction(OpCodes.Load, [Mem(1), Const(0)]),
            new ScriptInstruction(OpCodes.Shl,  [Mem(1), Const(2)]));  // shift by const[2]=1

        m_shrScript = BuildRepeated("shr", Constants,
            new ScriptInstruction(OpCodes.Load, [Mem(1), Const(0)]),
            new ScriptInstruction(OpCodes.Shr,  [Mem(1), Const(2)]));  // shift by const[2]=1

        m_shlMemScript = BuildRepeated("shlmem", Constants,
            new ScriptInstruction(OpCodes.Load,   [Mem(1), Const(0)]),
            new ScriptInstruction(OpCodes.Load,   [Mem(2), Const(2)]),
            new ScriptInstruction(OpCodes.ShlMem, [Mem(1), Mem(2)]));

        m_shrMemScript = BuildRepeated("shrmem", Constants,
            new ScriptInstruction(OpCodes.Load,   [Mem(1), Const(0)]),
            new ScriptInstruction(OpCodes.Load,   [Mem(2), Const(2)]),
            new ScriptInstruction(OpCodes.ShrMem, [Mem(1), Mem(2)]));
    }

    [Benchmark] public bool And() => Run(m_andScript);
    [Benchmark] public bool Or()  => Run(m_orScript);
    [Benchmark] public bool Xor() => Run(m_xorScript);
    [Benchmark] public bool Not() => Run(m_notScript);
    [Benchmark] public bool Shl() => Run(m_shlScript);
    [Benchmark] public bool Shr() => Run(m_shrScript);
    [Benchmark] public bool ShlMem() => Run(m_shlMemScript);
    [Benchmark] public bool ShrMem() => Run(m_shrMemScript);
}
