using System.Numerics;
using System.Text;
using Cryptex.Exceptions;
using Cryptex.VM.Execution;
using Cryptex.VM.Execution.Scripts.Loaders;
using Cryptex.VM.Hooks;

namespace Cryptex.Native;

/// <summary>One script with its hooks, limits and console. It does one thing at a time.</summary>
internal sealed unsafe class Host
{
    private const int IDLE = 0;
    private const int WORKING = 1;
    private const int DESTROYED = 2;

    private readonly HookRegistry m_hooks = new();
    private readonly Lock m_cancellationLock = new();

    private int m_state;
    private ScriptLoadOptions m_options = new();
    private ScriptConsole? m_console;
    private Executor? m_executor;
    private CancellationTokenSource? m_cancellation;
    private int m_errorCode;
    private string m_error = "";

    internal Status Do(Func<Host, Status> action, bool destroy = false)
    {
        switch (Interlocked.CompareExchange(ref m_state, WORKING, IDLE))
        {
            case WORKING:
                return Status.Busy;
            case DESTROYED:
                return Status.InvalidHandle;
        }

        try
        {
            return action(this);
        }
        catch (Exception ex)
        {
            return Fail(Status.InternalError, ex.Message);
        }
        finally
        {
            // Another thread may have found this host just before it was destroyed.
            Volatile.Write(ref m_state, destroy ? DESTROYED : IDLE);
        }
    }

    private Status Fail(Status status, string message, int code = 0)
    {
        m_error = message;
        m_errorCode = code;
        return status;
    }

    internal Status SetLimit(int limit, long value)
    {
        var limits = m_options.Limits;
        try
        {
            limits = limit switch
            {
                1 => limits with { HighestSlot = checked((int)value) },
                2 => limits with { MaxFileSize = value },
                3 => limits with { MaxMemory = value },
                4 => limits with { MaxIntegerSize = checked((int)value) },
                5 => limits with { MaxCallDepth = checked((int)value) },
                6 => limits with { MaxCallArguments = checked((int)value) },
                7 => limits with { MaxInstructions = value },
                8 => limits with { MaxWaitTime = TimeSpan.FromMilliseconds(value) },
                _ => null
            };
        }
        catch (Exception ex) when (ex is ArgumentException or OverflowException)
        {
            return Fail(Status.InvalidArgument, $"The value {value} is not allowed for the limit {limit}.");
        }

        if (limits is null)
            return Fail(Status.InvalidArgument, $"There is no limit {limit}.");

        m_options = m_options with { Limits = limits };
        return Status.Ok;
    }

    internal Status AddPublicKey(byte* key, long length)
    {
        if (key is null || length is < 0 or > int.MaxValue)
            return Fail(Status.InvalidArgument, "There is no key.");

        try
        {
            var publicKey = ScriptPublicKey.Import(new ReadOnlySpan<byte>(key, (int)length));
            m_options = m_options with { PublicKeys = [.. m_options.PublicKeys, publicKey] };
            return Status.Ok;
        }
        catch (ArgumentException ex)
        {
            return Fail(Status.InvalidArgument, ex.Message);
        }
    }

    internal Status AllowDebugScripts(bool allow)
    {
        m_options = m_options with { AllowDebugScripts = allow };
        return Status.Ok;
    }

    internal Status SetConsole(ScriptConsole? console)
    {
        m_console = console;
        return Status.Ok;
    }

    internal Status SetOutput(delegate* unmanaged[Cdecl]<void*, byte*, long, void> output, void* userData) => SetConsole(output is null
        ? null
        : new ScriptConsole
        {
            Output = text =>
            {
                var bytes = new byte[Encoding.UTF8.GetByteCount(text) + 1];
                Encoding.UTF8.GetBytes(text, bytes);
                fixed (byte* start = bytes)
                    output(userData, start, bytes.Length - 1);
            }
        });

    internal Status RegisterHook(byte* signature, long length, delegate* unmanaged[Cdecl]<void*, ulong, int> function, void* userData)
    {
        if (function is null)
            return Fail(Status.InvalidArgument, "There is no function for the hook.");
        if (!Text.TryRead(signature, length, out var text) || !HookSignature.TryParse(text, out var parsed))
            return Fail(Status.InvalidArgument, "This is not a signature such as \"Player::Heal(int) -> int\".");

        try
        {
            m_hooks.Register(new NativeHook(parsed, function, userData));
            return Status.Ok;
        }
        catch (ArgumentException ex)
        {
            return Fail(Status.InvalidArgument, ex.Message);
        }
    }

    internal Status Load(byte* data, long length)
    {
        m_executor = null;
        if (length < 0 || (data is null && length > 0))
            return Fail(Status.InvalidArgument, "There is no script.");
        // Before the data is copied.
        if (length > m_options.Limits.MaxFileSize || length > Array.MaxLength)
            return Fail(Status.LoadFailed, $"The script has {length} bytes, but the limit is {m_options.Limits.MaxFileSize}.");

        var script = ScriptLoader.LoadAndValidate(new ReadOnlySpan<byte>(data, (int)length).ToArray(), out var result, m_options);
        if (script is null)
            return Fail(Status.LoadFailed, string.Join('\n', result.Errors.Select(error => error.Message)));

        m_executor = new Executor(script, m_options.Limits);
        return Status.Ok;
    }

    internal Status Attach()
    {
        if (m_executor is null)
            return Fail(Status.NoScript, "No script is loaded.");

        var problems = m_executor.Attach(m_hooks);
        return problems.Count == 0 ? Status.Ok : Fail(Status.AttachFailed, string.Join('\n', problems));
    }

    internal Status Run()
    {
        if (m_executor is null)
            return Fail(Status.NoScript, "No script is loaded.");

        using var cancellation = new CancellationTokenSource();
        lock (m_cancellationLock)
            m_cancellation = cancellation;

        try
        {
            m_executor.Console = m_console;
            if (m_executor.ExecuteScript(cancellation.Token))
                return Status.Ok;
        }
        finally
        {
            lock (m_cancellationLock)
                m_cancellation = null;
        }

        var error = m_executor.LastError!;
        var message = error.ToString();
        if (error is { Code: ErrorCodes.VM2035_HookFailed, Cause: { } cause })
            message += " " + cause.Message;
        return Fail(Status.RunFailed, message, (int)error.Code);
    }

    /// <summary>The only method that another thread may call while the host works.</summary>
    internal Status Cancel()
    {
        lock (m_cancellationLock)
        {
            if (m_cancellation is null)
                return Volatile.Read(ref m_state) == DESTROYED ? Status.InvalidHandle : Status.NotRunning;

            m_cancellation.Cancel();
            return Status.Ok;
        }
    }

    internal Status GetExitCode(long* exitCode)
    {
        if (exitCode is null)
            return Fail(Status.InvalidArgument, "There is no place for the exit code.");
        if (m_executor is null)
            return Fail(Status.NoScript, "No script is loaded.");

        BigInteger value = m_executor.GetExitCode();
        if (value < long.MinValue || value > long.MaxValue)
            return Fail(Status.OutOfRange, "The exit code does not fit in 64 bits.");

        *exitCode = (long)value;
        return Status.Ok;
    }

    internal Status GetError(int* code, byte* buffer, long capacity, long* length)
    {
        var status = Text.Write(m_error, buffer, capacity, length);
        if (code is not null && status is not Status.InvalidArgument)
            *code = m_errorCode;
        return status;
    }
}
