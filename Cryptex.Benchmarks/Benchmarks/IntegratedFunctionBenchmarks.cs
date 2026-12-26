using Cryptex.VM.Execution.OperationCodes;

namespace Cryptex.Benchmarks.Benchmarks;

/// <summary>Benchmarks for the console and random instructions. The console is not a real one, which would take all the time.</summary>
[MemoryDiagnoser]
public class IntegratedFunctionBenchmarks
{
    private static readonly VMValue[] Constants = [VMValue.FromInteger(42), VMValue.FromInteger(1), VMValue.FromInteger(100)];

    private static readonly ScriptConsole Console = new() { Output = _ => { }, Input = new EndlessInput() };

    private Script m_print = null!;
    private Script m_read = null!;
    private Script m_readLine = null!;
    private Script m_random = null!;
    private Script m_randomF = null!;

    [GlobalSetup]
    public void Setup()
    {
        m_print = BuildRepeated("print", Constants,
            new ScriptInstruction(OpCodes.Load, [Mem(0), Const(0)]), new ScriptInstruction(OpCodes.Print, [Mem(0)]));
        m_read = BuildRepeated("read", Constants, new ScriptInstruction(OpCodes.Read, [Mem(0)]));
        m_readLine = BuildRepeated("readline", Constants, new ScriptInstruction(OpCodes.ReadLine, [Mem(0)]));
        m_random = BuildRepeated("random", Constants, new ScriptInstruction(OpCodes.Random, [Mem(0)]));
        m_randomF = BuildRepeated("randomf", Constants, new ScriptInstruction(OpCodes.RandomF, [Mem(0)]));
    }

    [Benchmark] public bool Print() => Run(m_print, Console);
    [Benchmark] public bool Read() => Run(m_read, Console);
    [Benchmark] public bool ReadLine() => Run(m_readLine, Console);
    [Benchmark] public bool Random() => Run(m_random);
    [Benchmark] public bool RandomF() => Run(m_randomF);

    private sealed class EndlessInput : TextReader
    {
        private const string LINE = "input\n";

        private int m_position;

        public override int Peek() => LINE[m_position];

        public override int Read()
        {
            var character = LINE[m_position];
            m_position = (m_position + 1) % LINE.Length;
            return character;
        }
    }
}
