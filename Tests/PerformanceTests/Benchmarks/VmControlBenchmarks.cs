using Cryptex.VM.Execution.OperationCodes;

namespace Cryptex.Benchmarks.Benchmarks;

/// <summary>
///     Benchmarks for VM-control instructions: Nop, Exit, GetError, Crash, Term.
/// </summary>
[MemoryDiagnoser]
public class VmControlBenchmarks
{
    private static readonly VMValue[] Constants =
    [
        VMValue.FromInteger(0), // const[0] — Nop sleep ms and Exit code
        VMValue.FromInteger(2015) // const[1] — an error that crash reports
    ];

    private Script m_nopScript  = null!;
    private Script m_exitScript = null!;
    private Script m_getErrorScript = null!;
    private Script m_crashScript = null!;
    private Script m_termScript = null!;

    [GlobalSetup]
    public void Setup()
    {
        // Nop requires a Constant arg specifying sleep milliseconds (0 = no sleep).
        m_nopScript = BuildRepeated("nop", Constants,
            new ScriptInstruction(OpCodes.Nop, [Const(0)]));

        // Exit sets the VM exit code from a Constant and stops execution.
        m_exitScript = Build("exit", Constants,
            new ScriptInstruction(OpCodes.Exit, [Const(0)]));

        m_getErrorScript = BuildRepeated("geterror", Constants,
            new ScriptInstruction(OpCodes.GetError, [Mem(0)]));

        // These two end the run with an error, which takes most of the time.
        m_crashScript = Build("crash", Constants,
            new ScriptInstruction(OpCodes.Crash, [Const(1)]));

        // Not validated, because the validator refuses it.
        m_termScript = new Script("term", [Chunk("main", new ScriptInstruction(OpCodes.Term))], Constants);
    }

    [Benchmark] public bool Nop()  => Run(m_nopScript);
    [Benchmark] public bool Exit() => Run(m_exitScript);
    [Benchmark] public bool GetError() => Run(m_getErrorScript);
    [Benchmark] public bool Crash() => Fail(m_crashScript);
    [Benchmark] public bool Term() => Fail(m_termScript);

    private static bool Fail(Script script)
        => new Executor(script).ExecuteScript() ? throw new InvalidOperationException("The script did not fail.") : true;
}
