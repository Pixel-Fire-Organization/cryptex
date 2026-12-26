using Cryptex.VM.Execution.OperationCodes;

namespace Cryptex.Benchmarks.Benchmarks;

/// <summary>Benchmarks for the array instructions. The loops work on an array with 10,000 elements.</summary>
[MemoryDiagnoser]
public class ArrayBenchmarks
{
    private static readonly VMValue[] Constants =
        [VMValue.FromInteger(0), VMValue.FromInteger(10), VMValue.FromInteger(10_000)];

    private Script m_create = null!;
    private Script m_createAndFree = null!;
    private Script m_length = null!;
    private Script m_fill = null!;
    private Script m_fillAndSum = null!;

    [GlobalSetup]
    public void Setup()
    {
        var create = new ScriptInstruction(OpCodes.ArrCreate, [Mem(0), Const(1)]);
        m_create = BuildRepeated("arrcreate", Constants, create);
        m_createAndFree = BuildRepeated("arrfree", Constants, create, new ScriptInstruction(OpCodes.ArrFree, [Mem(0)]));
        m_length = BuildRepeated("arrlen", Constants, create, new ScriptInstruction(OpCodes.ArrLen, [Mem(1), Mem(0)]));

        ScriptInstruction[] fill =
        [
            new(OpCodes.ArrCreate, [Mem(0), Const(2)]),
            new(OpCodes.ArrLen, [Mem(2), Mem(0)]),
            new(OpCodes.Load, [Mem(1), Const(0)]),
            new(OpCodes.ArrSet, [Mem(1), Mem(0), Mem(1)]),
            new(OpCodes.Inc, [Mem(1)]),
            new(OpCodes.Cmp, [Mem(1), Mem(2)]),
            new(OpCodes.Jls, [Label(3)])
        ];
        m_fill = Build("fill", Constants, fill);
        m_fillAndSum = Build("sum", Constants,
        [
            .. fill,
            new(OpCodes.Load, [Mem(1), Const(0)]),
            new(OpCodes.Load, [Mem(3), Const(0)]),
            new(OpCodes.ArrAccess, [Mem(4), Mem(0), Mem(1)]),
            new(OpCodes.Add, [Mem(3), Mem(4)]),
            new(OpCodes.Inc, [Mem(1)]),
            new(OpCodes.Cmp, [Mem(1), Mem(2)]),
            new(OpCodes.Jls, [Label(9)])
        ]);
    }

    [Benchmark] public bool ArrCreate() => Run(m_create);
    [Benchmark] public bool ArrFree() => Run(m_createAndFree);
    [Benchmark] public bool ArrLen() => Run(m_length);
    [Benchmark] public bool FillLoop() => Run(m_fill);
    [Benchmark] public bool FillAndSumLoop() => Run(m_fillAndSum);
}
