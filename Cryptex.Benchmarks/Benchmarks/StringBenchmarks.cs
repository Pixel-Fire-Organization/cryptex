using Cryptex.VM.Execution.OperationCodes;

namespace Cryptex.Benchmarks.Benchmarks;

/// <summary>
///     Benchmarks for the string instructions. Each script loads its texts, mostly of 1,000 characters, and runs one instruction, again and again.
/// </summary>
[MemoryDiagnoser]
public class StringBenchmarks
{
    private const int TEXT = 0;
    private const int PART = 1;
    private const int NUMBER_TEXT = 2;
    private const int NUMBER = 3;
    private const int START = 4;
    private const int END = 5;
    private const int LONG_TEXT = 6;
    private const int LONG_PART = 7;

    private static readonly VMValue[] Constants =
    [
        VMValue.FromString(new string('a', 990) + "0123456789"), VMValue.FromString("456"), VMValue.FromString("-1234.50"),
        VMValue.FromFloat(-1234.50m), VMValue.FromInteger(100), VMValue.FromInteger(200),
        VMValue.FromString(new string('a', 1_000_000)),
        VMValue.FromString(new string('a', 200_000) + "b" + new string('a', 200_000))
    ];

    private readonly Dictionary<OpCodes, Script> m_scripts = [];
    private Script m_worstFind = null!;

    [GlobalSetup]
    public void Setup()
    {
        Add(OpCodes.StrCreate, [], Mem(0), Const(START));
        Add(OpCodes.StrSub, [TEXT], Mem(1), Mem(0), Const(START), Const(END));
        Add(OpCodes.StrAppend, [TEXT, PART], Mem(0), Mem(1));
        Add(OpCodes.StrFree, [TEXT], Mem(0));
        Add(OpCodes.StrNum, [NUMBER_TEXT], Mem(1), Mem(0));
        Add(OpCodes.StrChar, [TEXT], Mem(1), Mem(0), Const(START));
        Add(OpCodes.NumStr, [NUMBER], Mem(1), Mem(0));
        Add(OpCodes.StrLen, [TEXT], Mem(1), Mem(0));
        Add(OpCodes.StrCmp, [TEXT, TEXT], Mem(0), Mem(1));
        Add(OpCodes.StrFind, [TEXT, PART], Mem(2), Mem(0), Mem(1));
        m_worstFind = Build("strfind", Constants,
            new ScriptInstruction(OpCodes.Load, [Mem(0), Const(LONG_TEXT)]),
            new ScriptInstruction(OpCodes.Load, [Mem(1), Const(LONG_PART)]),
            new ScriptInstruction(OpCodes.StrFind, [Mem(2), Mem(0), Mem(1)]));
    }

    private void Add(OpCodes code, int[] constants, params ScriptInstructionArgument[] operands)
        => m_scripts[code] = Create(code, constants, operands);

    private static Script Create(OpCodes code, int[] constants, params ScriptInstructionArgument[] operands)
        => BuildRepeated("strings", Constants,
        [
            .. constants.Select((constant, slot) => new ScriptInstruction(OpCodes.Load, [Mem(slot), Const(constant)])),
            new ScriptInstruction(code, operands)
        ]);

    [Benchmark] public bool StrCreate() => Run(m_scripts[OpCodes.StrCreate]);
    [Benchmark] public bool StrSub()    => Run(m_scripts[OpCodes.StrSub]);
    [Benchmark] public bool StrAppend() => Run(m_scripts[OpCodes.StrAppend]);
    [Benchmark] public bool StrFree()   => Run(m_scripts[OpCodes.StrFree]);
    [Benchmark] public bool StrNum()    => Run(m_scripts[OpCodes.StrNum]);
    [Benchmark] public bool StrChar()   => Run(m_scripts[OpCodes.StrChar]);
    [Benchmark] public bool NumStr()    => Run(m_scripts[OpCodes.NumStr]);
    [Benchmark] public bool StrLen()    => Run(m_scripts[OpCodes.StrLen]);
    [Benchmark] public bool StrCmp()    => Run(m_scripts[OpCodes.StrCmp]);
    [Benchmark] public bool StrFind()   => Run(m_scripts[OpCodes.StrFind]);

    /// <summary>1,000,000 characters, and a part that almost fits everywhere.</summary>
    [Benchmark] public bool StrFindWorstCase() => Run(m_worstFind);
}
