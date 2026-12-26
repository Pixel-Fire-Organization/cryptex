using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Cryptex.VM.Execution;

namespace Cryptex.Native;

/// <summary>The functions of the native library. cryptex.h describes them. No exception may leave them.</summary>
public static unsafe class Exports
{
    [UnmanagedCallersOnly(EntryPoint = "cryptex_get_version", CallConvs = [typeof(CallConvCdecl)])]
    public static Status GetVersion(int* major, int* minor)
    {
        if (major is null || minor is null)
            return Status.InvalidArgument;

        *major = Executor.VM_VERSION.Major;
        *minor = Executor.VM_VERSION.Minor;
        return Status.Ok;
    }


    [UnmanagedCallersOnly(EntryPoint = "cryptex_create", CallConvs = [typeof(CallConvCdecl)])]
    public static Status Create(ulong* host)
    {
        if (host is null)
            return Status.InvalidArgument;

        try
        {
            *host = Handles.Add(new Host());
            return Status.Ok;
        }
        catch (Exception)
        {
            return Status.InternalError;
        }
    }


    [UnmanagedCallersOnly(EntryPoint = "cryptex_destroy", CallConvs = [typeof(CallConvCdecl)])]
    public static Status Destroy(ulong host)
    {
        var status = OnHost(host, _ => Status.Ok, true);
        if (status is Status.Ok)
            Handles.Remove(host);
        return status;
    }


    [UnmanagedCallersOnly(EntryPoint = "cryptex_set_limit", CallConvs = [typeof(CallConvCdecl)])]
    public static Status SetLimit(ulong host, int limit, long value)
        => OnHost(host, target => target.SetLimit(limit, value));


    [UnmanagedCallersOnly(EntryPoint = "cryptex_add_public_key", CallConvs = [typeof(CallConvCdecl)])]
    public static Status AddPublicKey(ulong host, byte* key, long length)
        => OnHost(host, target => target.AddPublicKey(key, length));


    [UnmanagedCallersOnly(EntryPoint = "cryptex_allow_debug_scripts", CallConvs = [typeof(CallConvCdecl)])]
    public static Status AllowDebugScripts(ulong host, int allow)
        => OnHost(host, target => target.AllowDebugScripts(allow != 0));


    [UnmanagedCallersOnly(EntryPoint = "cryptex_set_output", CallConvs = [typeof(CallConvCdecl)])]
    public static Status SetOutput(ulong host, delegate* unmanaged[Cdecl]<void*, byte*, long, void> output, void* userData)
        => OnHost(host, target => target.SetOutput(output, userData));


    [UnmanagedCallersOnly(EntryPoint = "cryptex_use_system_console", CallConvs = [typeof(CallConvCdecl)])]
    public static Status UseSystemConsole(ulong host)
        => OnHost(host, target => target.SetConsole(ScriptConsole.SystemConsole));


    [UnmanagedCallersOnly(EntryPoint = "cryptex_register_hook", CallConvs = [typeof(CallConvCdecl)])]
    public static Status RegisterHook(ulong host, byte* signature, long length,
        delegate* unmanaged[Cdecl]<void*, ulong, int> hook, void* userData)
        => OnHost(host, target => target.RegisterHook(signature, length, hook, userData));


    [UnmanagedCallersOnly(EntryPoint = "cryptex_load", CallConvs = [typeof(CallConvCdecl)])]
    public static Status Load(ulong host, byte* data, long length)
        => OnHost(host, target => target.Load(data, length));


    [UnmanagedCallersOnly(EntryPoint = "cryptex_attach", CallConvs = [typeof(CallConvCdecl)])]
    public static Status Attach(ulong host)
        => OnHost(host, target => target.Attach());


    [UnmanagedCallersOnly(EntryPoint = "cryptex_run", CallConvs = [typeof(CallConvCdecl)])]
    public static Status Run(ulong host)
        => OnHost(host, target => target.Run());


    [UnmanagedCallersOnly(EntryPoint = "cryptex_cancel", CallConvs = [typeof(CallConvCdecl)])]
    public static Status Cancel(ulong host)
    {
        try
        {
            return Handles.Find<Host>(host)?.Cancel() ?? Status.InvalidHandle;
        }
        catch (Exception)
        {
            return Status.InternalError;
        }
    }


    [UnmanagedCallersOnly(EntryPoint = "cryptex_get_exit_code", CallConvs = [typeof(CallConvCdecl)])]
    public static Status GetExitCode(ulong host, long* exitCode)
        => OnHost(host, target => target.GetExitCode(exitCode));


    [UnmanagedCallersOnly(EntryPoint = "cryptex_get_error", CallConvs = [typeof(CallConvCdecl)])]
    public static Status GetError(ulong host, int* code, byte* buffer, long capacity, long* length)
        => OnHost(host, target => target.GetError(code, buffer, capacity, length));


    [UnmanagedCallersOnly(EntryPoint = "cryptex_get_argument_count", CallConvs = [typeof(CallConvCdecl)])]
    public static Status GetArgumentCount(ulong call, int* count)
        => OnCall(call, target =>
        {
            if (count is null)
                return Status.InvalidArgument;

            *count = target.Count;
            return Status.Ok;
        });


    [UnmanagedCallersOnly(EntryPoint = "cryptex_get_argument_kind", CallConvs = [typeof(CallConvCdecl)])]
    public static Status GetArgumentKind(ulong call, int argument, long element, int* kind)
        => OnCall(call, target =>
        {
            if (kind is null)
                return Status.InvalidArgument;

            var status = target.Find(argument, element, out var value);
            if (status is Status.Ok)
                *kind = (int)value.Kind;
            return status;
        });


    [UnmanagedCallersOnly(EntryPoint = "cryptex_get_argument_elements", CallConvs = [typeof(CallConvCdecl)])]
    public static Status GetArgumentElements(ulong call, int argument, long* count)
        => OnCall(call, target =>
        {
            if (count is null)
                return Status.InvalidArgument;

            var status = target.GetArray(argument, out var elements);
            if (status is Status.Ok)
                *count = elements.Length;
            return status;
        });


    [UnmanagedCallersOnly(EntryPoint = "cryptex_get_argument_integer", CallConvs = [typeof(CallConvCdecl)])]
    public static Status GetArgumentInteger(ulong call, int argument, long element, long* result)
        => OnCall(call, target =>
        {
            if (result is null)
                return Status.InvalidArgument;

            var status = target.Find(argument, element, out var value);
            if (status is not Status.Ok)
                return status;
            if (!value.IsInteger)
                return Status.WrongKind;

            var integer = value.AsInteger();
            if (integer < long.MinValue || integer > long.MaxValue)
                return Status.OutOfRange;

            *result = (long)integer;
            return Status.Ok;
        });


    [UnmanagedCallersOnly(EntryPoint = "cryptex_get_argument_text", CallConvs = [typeof(CallConvCdecl)])]
    public static Status GetArgumentText(ulong call, int argument, long element, byte* buffer, long capacity, long* length)
        => OnCall(call, target =>
        {
            var status = target.Find(argument, element, out var value);
            if (status is not Status.Ok)
                return status;

            return value.IsArray || value.IsUndefined ? Status.WrongKind : Text.Write(value.ToString(), buffer, capacity, length);
        });


    [UnmanagedCallersOnly(EntryPoint = "cryptex_set_result_integer", CallConvs = [typeof(CallConvCdecl)])]
    public static Status SetResultInteger(ulong call, long value)
        => OnCall(call, target => target.SetResult(VMValue.FromInteger(value)));


    [UnmanagedCallersOnly(EntryPoint = "cryptex_set_result_text", CallConvs = [typeof(CallConvCdecl)])]
    public static Status SetResultText(ulong call, byte* text, long length)
        => OnCall(call, target => Text.TryRead(text, length, out var value) ? target.SetResult(value) : Status.InvalidArgument);


    [UnmanagedCallersOnly(EntryPoint = "cryptex_set_result_array", CallConvs = [typeof(CallConvCdecl)])]
    public static Status SetResultArray(ulong call)
        => OnCall(call, target => target.StartArray());


    [UnmanagedCallersOnly(EntryPoint = "cryptex_add_result_integer", CallConvs = [typeof(CallConvCdecl)])]
    public static Status AddResultInteger(ulong call, long value)
        => OnCall(call, target => target.Add(VMValue.FromInteger(value)));


    [UnmanagedCallersOnly(EntryPoint = "cryptex_add_result_text", CallConvs = [typeof(CallConvCdecl)])]
    public static Status AddResultText(ulong call, int kind, byte* text, long length)
        => OnCall(call, target =>
        {
            if (!Text.TryRead(text, length, out var content) || kind is < 1 or > 3)
                return Status.InvalidArgument;

            var status = HookCall.Parse((VMValueKind)kind, content, out var value);
            return status is Status.Ok ? target.Add(value) : status;
        });


    private static Status OnHost(ulong handle, Func<Host, Status> action, bool destroy = false)
    {
        try
        {
            return Handles.Find<Host>(handle)?.Do(action, destroy) ?? Status.InvalidHandle;
        }
        catch (Exception)
        {
            return Status.InternalError;
        }
    }

    private static Status OnCall(ulong handle, Func<HookCall, Status> action)
    {
        try
        {
            if (Handles.Find<HookCall>(handle) is not { } call)
                return Status.InvalidHandle;

            return call.IsOnItsThread ? action(call) : Status.Busy;
        }
        catch (Exception)
        {
            return Status.InternalError;
        }
    }
}
