using System.Numerics;
using Cryptex.Exceptions;
using Cryptex.VM.Execution.OperationCodes;
using Cryptex.VM.Execution.Scripts;
using Cryptex.VM.Hooks;

namespace Cryptex.VM.Execution;

public sealed class Executor
{
    public static VMVersion VM_VERSION { get; } = new(0, 1); // This must be changed on each publish, with the version in Directory.Build.props.

    private readonly ExecutorMemory m_memory;
    private readonly CallStack m_calls;
    private readonly Script m_script;
    private readonly ExecutorLimits m_limits;
    private Hook[] m_hooks = [];
    private IReadOnlyList<HookSignature>? m_attachedTo;
    private bool m_isRunning;

    private BigInteger m_exitCode = 0;
    private bool m_finished;

    private CompareFlag m_compareFlag;
    private bool m_hasError;
    private ErrorCodes m_errorCode;

    private int m_chunkIndex;
    private ScriptInstruction[] m_instructions = [];
    private int m_instructionIndex;
    private int m_nextInstruction;
    private long m_instructionsLeft;
    private TimeSpan m_waitTimeLeft;
    private CancellationToken m_cancellationToken;

    public Executor(Script script, ExecutorLimits? limits = null)
    {
        m_script = script;
        m_limits = limits ?? ExecutorLimits.Default;
        m_memory = new ExecutorMemory(m_limits);
        m_calls = new CallStack(m_memory);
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
    /// <exception cref="InvalidOperationException">The executor is already running, for example because a hook calls this.</exception>
    public bool ExecuteScript(CancellationToken cancellationToken = default) => Run(m_script.EntryPoint, cancellationToken);

    /// <summary>
    ///     Runs one chunk, like <see cref="ExecuteScript" />. Works only while the script has names. Use the index for
    ///     scripts from release files.
    /// </summary>
    public bool ExecuteChunk(string chunkName = "main", CancellationToken cancellationToken = default)
        => Run(m_script.FindChunk(chunkName), cancellationToken);

    /// <summary>Runs one chunk, like <see cref="ExecuteScript" />.</summary>
    public bool ExecuteChunk(int index, CancellationToken cancellationToken = default) => Run(index, cancellationToken);

    /// <summary>
    ///     The console of the script. <c>null</c>, the default, means that it has none. A change takes effect at the next
    ///     instruction.
    /// </summary>
    public ScriptConsole? Console { get; set; }

    /// <summary>
    ///     Connects the hooks that the script declares with those of the application. A script that declares any does not
    ///     run without this. Hooks that are registered later are not noticed.
    /// </summary>
    /// <returns>
    ///     Every hook that is missing or has another signature. If there is one, nothing is attached. Empty on success.
    /// </returns>
    public IReadOnlyList<HookProblem> Attach(HookRegistry hooks)
    {
        ArgumentNullException.ThrowIfNull(hooks);
        ThrowIfRunning();

        var declared = m_script.Hooks;
        var found = hooks.Find(declared, out var problems);
        m_hooks = found ?? [];
        m_attachedTo = found is null ? null : declared;
        return problems;
    }

    /// <summary>Why the last run failed, or <c>null</c> if it did not.</summary>
    public ScriptRuntimeError? LastError { get; private set; }

    /// <summary>
    ///     The error that an instruction reported through the <c>Error</c> flag and that the script never asked for.
    /// </summary>
    public ErrorCodes? PendingError => m_hasError ? m_errorCode : null;

    private void CheckRunLimits()
    {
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

    /// <summary>The slots of the chunk that ran last. That is a called chunk if the run ended inside of it.</summary>
    public string DumpMemory() => m_memory.DumpMemory();

    /// <summary>The bytes that the script uses, as counted against <see cref="ExecutorLimits.MaxMemory" />.</summary>
    public long UsedMemory => m_memory.UsedBytes;

    public BigInteger GetExitCode() => m_exitCode;

    /// <summary>One slot of the chunk that ran last, like <see cref="DumpMemory" />.</summary>
    public VMValue GetValueInMemory(int location) => m_memory.GetSlot(location);

    internal VMValue GetConstant(int index) => m_script.ConstantsBlock.Get(index);

    internal void ExitInstructionCall(BigInteger code)
    {
        m_finished = true;
        m_exitCode = code;
    }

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
        if ((uint)instructionIndex >= (uint)m_instructions.Length)
            throw new VMRuntimeException(ErrorCodes.VM2012_InstructionArgumentIsOutOfRange);

        m_nextInstruction = instructionIndex;
    }

    internal void AddArgument(VMValue value) => m_calls.AddArgument(value);

    internal void SetResult(VMValue value) => m_calls.SetResult(value);

    internal void Call(int chunk, int resultSlot)
    {
        if (!m_script.HasChunk(chunk))
            throw new VMRuntimeException(ErrorCodes.VM2000_NoChunkFoundToExecute);

        m_calls.Enter(m_chunkIndex, m_nextInstruction, resultSlot);
        EnterChunk(chunk, 0);
    }

    /// <summary>Calls a hook with the collected arguments. Everything that goes wrong in it becomes a script error.</summary>
    internal void CallHook(int index, int resultSlot)
    {
        if ((uint)index >= (uint)m_hooks.Length)
            throw new VMRuntimeException(ErrorCodes.VM2033_UnknownHook);

        var hook = m_hooks[index];
        var arguments = m_calls.Arguments;
        if (!hook.Signature.Accepts(arguments))
            throw new VMRuntimeException(ErrorCodes.VM2034_HookSignatureMismatch);
        hook.CheckRanges(arguments);

        VMValue result;
        try
        {
            result = hook.Execute(arguments, m_cancellationToken);
        }
        catch (OperationCanceledException) when (m_cancellationToken.IsCancellationRequested)
        {
            throw new VMRuntimeException(ErrorCodes.VM2026_ExecutionCancelled);
        }
        catch (Exception ex)
        {
            throw new VMRuntimeException(ErrorCodes.VM2035_HookFailed, ex);
        }

        if (result.Kind != hook.Signature.Result)
            throw new VMRuntimeException(ErrorCodes.VM2034_HookSignatureMismatch);

        m_calls.DropArguments();
        // Always a copy: the hook may keep the array, or return one of an earlier run.
        m_memory.SetSlot(resultSlot, m_memory.Import(result));
    }

    /// <summary>Goes back to the caller. In the chunk where the run started it ends the script.</summary>
    internal void Return()
    {
        if (m_calls.IsEmpty)
        {
            m_finished = true;
            return;
        }

        var caller = m_calls.Leave();
        EnterChunk(caller.Chunk, caller.NextInstruction);
    }

    private void EnterChunk(int chunk, int instruction)
    {
        m_chunkIndex = chunk;
        m_instructions = m_script.Chunks[chunk].Instructions;
        m_instructionIndex = -1;
        m_nextInstruction = instruction;
        m_compareFlag = CompareFlag.None;
    }

    /// <summary>
    ///     Runs a chunk and turns every exception into a failed run, so that a script can never crash the host.
    /// </summary>
    private bool Run(int chunk, CancellationToken cancellationToken)
    {
        ThrowIfRunning();
        Reset();
        m_isRunning = true;
        m_cancellationToken = cancellationToken;
        try
        {
            CheckRunnable(chunk);
            EnterChunk(chunk, 0);
            RunInstructions();
            return true;
        }
        catch (TerminateInstructionFoundException ex)
        {
            m_exitCode = -2;
            Fail(ErrorCodes.VM2008_InvalidInstructionFoundInScriptChunk, ex.Message);
        }
        catch (VMRuntimeException ex)
        {
            m_exitCode = -1;
            Fail(ex.Code, ex.Code.ToMessage(), ex.InnerException);
        }
        catch (Exception ex)
        {
            m_exitCode = -1;
            Fail(ErrorCodes.VM2018_UnexpectedInternalError, ErrorCodes.VM2018_UnexpectedInternalError.ToMessage(), ex);
        }
        finally
        {
            m_isRunning = false;
        }

        return false;
    }

    // A hook or a console of the host could try it, and would clear the run that is calling it.
    private void ThrowIfRunning()
    {
        if (m_isRunning)
            throw new InvalidOperationException("The executor is already running a script.");
    }

    // One loop for all chunks. If each call started its own, deep calls would overflow the stack of .NET.
    private void RunInstructions()
    {
        var opCodes = OpCodeInfo.Table;
        while (!m_finished)
        {
            var index = m_nextInstruction;
            if ((uint)index >= (uint)m_instructions.Length)
                throw new VMRuntimeException(ErrorCodes.VM2038_MissingReturn);

            m_instructionIndex = index;
            m_nextInstruction = index + 1;
            CheckRunLimits();

            ref readonly var instruction = ref m_instructions[index];
            var implementation = opCodes[(byte)instruction.Code].Instruction;
            if (implementation is null)
                throw new VMRuntimeException(ErrorCodes.VM2008_InvalidInstructionFoundInScriptChunk);

            CheckSlots(instruction);
            implementation.Execute(instruction, this);
        }
    }

    // Done here for every instruction, so that none can forget it and a rejected one has changed nothing.
    private void CheckSlots(in ScriptInstruction instruction)
    {
        foreach (var arg in instruction.Args)
            if (arg.Type == InstructionArgumentType.MemoryAddress)
                m_memory.CheckSlot(arg.Value);
    }

    private void Reset()
    {
        m_calls.Clear();
        m_memory.Clear();
        m_exitCode = 0;
        m_finished = false;
        m_compareFlag = CompareFlag.None;
        m_hasError = false;
        m_errorCode = default;
        m_chunkIndex = -1;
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
        if (m_script.Hooks.Count > 0 && !ReferenceEquals(m_attachedTo, m_script.Hooks))
            throw new VMRuntimeException(ErrorCodes.VM2039_HooksNotAttached);
    }

    private void Fail(ErrorCodes code, string message, Exception? cause = null)
    {
        var chunk = m_chunkIndex < 0 ? null : m_script.Chunks[m_chunkIndex];
        LastError = new ScriptRuntimeError
        {
            Code = code,
            Message = message,
            ChunkIndex = m_chunkIndex,
            ChunkName = chunk?.ChunkName,
            InstructionIndex = m_instructionIndex,
            Source = chunk?.FindSource(m_instructionIndex),
            Cause = cause
        };
    }
}
