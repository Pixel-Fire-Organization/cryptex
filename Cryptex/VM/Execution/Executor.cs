using System.Numerics;
using Cryptex.Exceptions;
using Cryptex.VM.Execution.Scripts;

namespace Cryptex.VM.Execution;

public sealed class Executor
{
    public static VMVersion VM_VERSION { get; } = new(1, 0); // This must be changed on each publish.

    private readonly ExecutorMemory m_memory;
    private readonly Script m_script;
    private BigInteger m_exitCode = 0;
    private bool m_vmExited;

    private CompareFlag m_compareFlag;
    private bool m_hasError;
    private ErrorCodes m_errorCode;
    private bool m_jumpPending;
    private int m_jumpTarget;

    public Executor(Script script, ExecutorLimits? limits = null)
    {
        m_script = script;
        m_memory = new ExecutorMemory((limits ?? ExecutorLimits.Default).HighestSlot);
    }

    public bool ExecuteScript() => Run(m_script.EntryPoint);

    /// <summary>Works only while the script has names. Use the index for scripts from release files.</summary>
    public bool ExecuteChunk(string chunkName = "main") => ExecuteChunk(m_script.FindChunk(chunkName));

    /// <returns><c>false</c> if the chunk does not exist or its run failed.</returns>
    public bool ExecuteChunk(int index) => m_script.HasChunk(index) && Run(index);

    internal ExecutorMemory GetMemory() => m_memory;

    public string DumpMemory() => m_memory.DumpMemory();

    public BigInteger GetExitCode() => m_exitCode;

    public VMValue GetValueInMemory(int location) => m_memory.GetSlot(location);
    
    internal VMValue GetConstant(int index) => m_script.ConstantsBlock.Get(index);

    internal void ExitInstructionCall(BigInteger code)
    {
        m_vmExited = true;
        m_exitCode = code;
    }

    internal bool HasExitBeenCalled() => m_vmExited;

    internal CompareFlag GetCompareFlag() => m_compareFlag;
    internal void SetCompareFlag(CompareFlag flag) => m_compareFlag = flag;
    internal void ClearCompareFlag() => m_compareFlag = CompareFlag.None;

    internal void SetError(ErrorCodes code)
    {
        m_hasError = true;
        m_errorCode = code;
    }

    internal bool HasError() => m_hasError;

    internal ErrorCodes ConsumeError()
    {
        if (!m_hasError)
            return ErrorCodes.SYS0000_ErrorCodeNotFound;

        var code = m_errorCode;
        m_hasError = false;
        m_errorCode = default;
        return code;
    }

    internal void RequestJump(int instructionIndex)
    {
        m_jumpPending = true;
        m_jumpTarget = instructionIndex;
    }

    internal bool TryConsumeJump(out int target)
    {
        if (!m_jumpPending)
        {
            target = 0;
            return false;
        }

        target = m_jumpTarget;
        m_jumpPending = false;
        return true;
    }

    /// <summary>
    ///     Runs a chunk and turns every exception into a failed run, so that a script can never crash the host.
    /// </summary>
    private bool Run(int chunk)
    {
        try
        {
            if (!VM_VERSION.CanRun(m_script.VMVersion))
                throw new VMRuntimeException(ErrorCodes.VM2021_IncompatibleScriptVersion);

            m_script.Execute(this, chunk);
            return true;
        }
        catch (TerminateInstructionFoundException)
        {
            PrintingDelegates.WriteError(
                "Critical error - a `term` instruction found in the current script chunk! Recovering from this might be impossible.");
            m_exitCode = -2;
            return false;
        }
        catch (Exception ex)
        {
            var error = ex as VMRuntimeException ??
                        new VMRuntimeException(ErrorCodes.VM2018_UnexpectedInternalError, ex);
            PrintingDelegates.WriteError($"Execution of script threw a runtime exception: {error.Message}");
            m_exitCode = -1;
            return false;
        }
    }
}
