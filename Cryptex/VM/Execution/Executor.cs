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
        m_memory = new ExecutorMemory(limits);
    }

    /// <summary>
    ///     Runs the script from its entry point. Every run starts from the beginning: slots, flags, exit code and
    ///     <see cref="LastError" /> of an earlier run are cleared first.
    /// </summary>
    /// <returns><c>false</c> if the run failed with a runtime error, which is then in <see cref="LastError" />.</returns>
    public bool ExecuteScript() => Run(m_script.EntryPoint);

    /// <summary>
    ///     Runs one chunk, like <see cref="ExecuteScript" />. Works only while the script has names. Use the index for
    ///     scripts from release files.
    /// </summary>
    public bool ExecuteChunk(string chunkName = "main") => Run(m_script.FindChunk(chunkName));

    /// <summary>Runs one chunk, like <see cref="ExecuteScript" />.</summary>
    public bool ExecuteChunk(int index) => Run(index);

    /// <summary>Why the last run failed, or <c>null</c> if it did not.</summary>
    public ScriptRuntimeError? LastError { get; private set; }

    /// <summary>
    ///     The error that an instruction reported through the <c>Error</c> flag and that the script never asked for.
    /// </summary>
    public ErrorCodes? PendingError => m_hasError ? m_errorCode : null;

    /// <summary>The instruction that is running, for the position of an error.</summary>
    internal int InstructionIndex { private get; set; }

    internal ExecutorMemory GetMemory() => m_memory;

    public string DumpMemory() => m_memory.DumpMemory();

    /// <summary>The bytes that the script uses, as counted against <see cref="ExecutorLimits.MaxMemory" />.</summary>
    public long UsedMemory => m_memory.UsedBytes;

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

    /// <summary>Reports an error to the script. One that is fatal stops the script instead.</summary>
    internal void SetError(ErrorCodes code)
    {
        if (!code.IsRecoverable())
            throw new VMRuntimeException(code);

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
        Reset();
        try
        {
            CheckRunnable(chunk);
            m_script.Chunks[chunk].Execute(this);
            return true;
        }
        catch (TerminateInstructionFoundException ex)
        {
            m_exitCode = -2;
            Fail(ErrorCodes.VM2008_InvalidInstructionFoundInScriptChunk, ex.Message, chunk);
        }
        catch (VMRuntimeException ex)
        {
            m_exitCode = -1;
            Fail(ex.Code, ex.Code.ToMessage(), chunk);
        }
        catch (Exception ex)
        {
            m_exitCode = -1;
            Fail(ErrorCodes.VM2018_UnexpectedInternalError, ErrorCodes.VM2018_UnexpectedInternalError.ToMessage(), chunk, ex);
        }

        return false;
    }

    private void Reset()
    {
        m_memory.Clear();
        m_exitCode = 0;
        m_vmExited = false;
        m_compareFlag = CompareFlag.None;
        m_hasError = false;
        m_errorCode = default;
        m_jumpPending = false;
        InstructionIndex = -1;
        LastError = null;
    }

    private void CheckRunnable(int chunk)
    {
        if (!VM_VERSION.CanRun(m_script.VMVersion))
            throw new VMRuntimeException(ErrorCodes.VM2021_IncompatibleScriptVersion);
        if (!m_script.IsValidated)
            throw new VMRuntimeException(ErrorCodes.VM2022_ScriptNotValidated);
        if (!m_script.HasChunk(chunk))
            throw new VMRuntimeException(ErrorCodes.VM2000_NoChunkFoundToExecute);
    }

    private void Fail(ErrorCodes code, string message, int chunkIndex, Exception? cause = null)
    {
        var chunk = InstructionIndex < 0 ? null : m_script.Chunks[chunkIndex];
        LastError = new ScriptRuntimeError
        {
            Code = code,
            Message = message,
            ChunkIndex = chunk is null ? -1 : chunkIndex,
            ChunkName = chunk?.ChunkName,
            InstructionIndex = InstructionIndex,
            Source = chunk?.FindSource(InstructionIndex),
            Cause = cause
        };

        try
        {
            PrintingDelegates.WriteError($"Execution of script threw a runtime exception: {LastError}");
        }
        catch
        {
            // The host's own handler failed. The error is still in LastError.
        }
    }
}
