using System.Numerics;
using Cryptex.Exceptions;
using Cryptex.VM.Execution.Scripts;

namespace Cryptex.VM.Execution;

public sealed class Executor
{
    public static VMVersion VM_VERSION { get; } = new(1, 0); // This must be changed on each publish.

    private readonly ExecutorMemory m_memory;
    private readonly Script m_script;
    private readonly ExecutorLimits m_limits;
    private BigInteger m_exitCode = 0;
    private bool m_vmExited;

    private CompareFlag m_compareFlag;
    private bool m_hasError;
    private ErrorCodes m_errorCode;
    private bool m_jumpPending;
    private int m_jumpTarget;

    private int m_instructionIndex;
    private long m_instructionsLeft;
    private TimeSpan m_waitTimeLeft;
    private CancellationToken m_cancellationToken;

    public Executor(Script script, ExecutorLimits? limits = null)
    {
        m_script = script;
        m_limits = limits ?? ExecutorLimits.Default;
        m_memory = new ExecutorMemory(m_limits);
    }

    /// <summary>
    ///     Runs the script from its entry point. Every run starts from the beginning: slots, flags, exit code and
    ///     <see cref="LastError" /> of an earlier run are cleared first.
    /// </summary>
    /// <param name="cancellationToken">
    ///     Stops the script between two instructions or during a <c>nop</c>. It cannot interrupt a script that waits
    ///     for console input.
    /// </param>
    /// <returns>
    ///     <c>false</c> if the run failed with a runtime error, which is then in <see cref="LastError" />. A cancelled
    ///     run fails with <see cref="ErrorCodes.VM2026_ExecutionCancelled" />.
    /// </returns>
    public bool ExecuteScript(CancellationToken cancellationToken = default) => Run(m_script.EntryPoint, cancellationToken);

    /// <summary>
    ///     Runs one chunk, like <see cref="ExecuteScript" />. Works only while the script has names. Use the index for
    ///     scripts from release files.
    /// </summary>
    public bool ExecuteChunk(string chunkName = "main", CancellationToken cancellationToken = default)
        => Run(m_script.FindChunk(chunkName), cancellationToken);

    /// <summary>Runs one chunk, like <see cref="ExecuteScript" />.</summary>
    public bool ExecuteChunk(int index, CancellationToken cancellationToken = default) => Run(index, cancellationToken);

    /// <summary>Why the last run failed, or <c>null</c> if it did not.</summary>
    public ScriptRuntimeError? LastError { get; private set; }

    /// <summary>
    ///     The error that an instruction reported through the <c>Error</c> flag and that the script never asked for.
    /// </summary>
    public ErrorCodes? PendingError => m_hasError ? m_errorCode : null;

    /// <summary>Notes the position for errors, and checks whether the script may go on.</summary>
    internal void BeginInstruction(int index)
    {
        m_instructionIndex = index;

        if (m_cancellationToken.IsCancellationRequested)
            throw new VMRuntimeException(ErrorCodes.VM2026_ExecutionCancelled);
        if (m_instructionsLeft == 0)
            throw new VMRuntimeException(ErrorCodes.VM2025_InstructionBudgetExceeded);
        m_instructionsLeft--;
    }

    /// <summary>Waits, unless that would pass the limit for all waits of this run.</summary>
    internal void Wait(int milliseconds)
    {
        var time = TimeSpan.FromMilliseconds(milliseconds);
        if (time > m_waitTimeLeft)
            throw new VMRuntimeException(ErrorCodes.VM2036_WaitLimitExceeded);
        m_waitTimeLeft -= time;

        if (!m_cancellationToken.CanBeCanceled)
            Thread.Sleep(milliseconds);
        else if (m_cancellationToken.WaitHandle.WaitOne(milliseconds))
            throw new VMRuntimeException(ErrorCodes.VM2026_ExecutionCancelled);
    }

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
    private bool Run(int chunk, CancellationToken cancellationToken)
    {
        Reset();
        m_cancellationToken = cancellationToken;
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
        m_instructionIndex = -1;
        m_instructionsLeft = m_limits.MaxInstructions;
        m_waitTimeLeft = m_limits.MaxWaitTime;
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
        var chunk = m_instructionIndex < 0 ? null : m_script.Chunks[chunkIndex];
        LastError = new ScriptRuntimeError
        {
            Code = code,
            Message = message,
            ChunkIndex = chunk is null ? -1 : chunkIndex,
            ChunkName = chunk?.ChunkName,
            InstructionIndex = m_instructionIndex,
            Source = chunk?.FindSource(m_instructionIndex),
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
