using System.Runtime.InteropServices;
using System.Text;
using Cryptex.VM.Assembler;
using Cryptex.VM.Execution.Scripts.Loaders;

namespace Cryptex.Native.Tests;

/// <summary>
///     Calls the exported functions through function pointers, as other languages do. C/test.c tests the finished
///     library.
/// </summary>
internal sealed unsafe class NativeHost : IDisposable
{
    internal delegate int HookBody(ulong call);

    private readonly List<GCHandle> m_pinned = [];
    private long m_result;

    internal NativeHost()
    {
        ulong handle;
        delegate* unmanaged[Cdecl]<ulong*, Status> create = &Exports.Create;
        Assert.Equal(Status.Ok, create(&handle));
        Handle = handle;

        delegate* unmanaged[Cdecl]<ulong, int, Status> allow = &Exports.AllowDebugScripts;
        Assert.Equal(Status.Ok, allow(Handle, 1));
    }

    internal ulong Handle { get; }

    public void Dispose()
    {
        Destroy();
        m_pinned.ForEach(handle => handle.Free());
    }

    internal Status Destroy()
    {
        delegate* unmanaged[Cdecl]<ulong, Status> destroy = &Exports.Destroy;
        return destroy(Handle);
    }

    internal Status Run()
    {
        delegate* unmanaged[Cdecl]<ulong, Status> run = &Exports.Run;
        return run(Handle);
    }

    internal Status Cancel()
    {
        delegate* unmanaged[Cdecl]<ulong, Status> cancel = &Exports.Cancel;
        return cancel(Handle);
    }

    internal Status Attach()
    {
        delegate* unmanaged[Cdecl]<ulong, Status> attach = &Exports.Attach;
        return attach(Handle);
    }

    internal void Hook(string signature, HookBody body)
    {
        var handle = GCHandle.Alloc(body);
        m_pinned.Add(handle);
        delegate* unmanaged[Cdecl]<ulong, byte*, long, delegate* unmanaged[Cdecl]<void*, ulong, int>, void*, Status> register =
            &Exports.RegisterHook;
        var bytes = Encoding.UTF8.GetBytes(signature);
        fixed (byte* text = bytes)
            Assert.Equal(Status.Ok, register(Handle, text, bytes.Length, &CallBody, (void*)GCHandle.ToIntPtr(handle)));
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvCdecl)])]
    private static int CallBody(void* userData, ulong call)
    {
        try
        {
            return ((HookBody)GCHandle.FromIntPtr((nint)userData).Target!)(call);
        }
        catch (Exception ex)
        {
            // An exception must not leave this function. The script fails, and the test shows why.
            Console.Error.WriteLine(ex);
            return -1;
        }
    }

    /// <summary>A hook <c>Test::Result(int)</c>, because only constants can be exit codes in assembly.</summary>
    internal void KeepResult() => Hook("Test::Result(int)", call => (int)CallFunctions.Integer(call, 0, -1, out m_result));

    internal long Result => m_result;

    internal void Load(string assembly)
    {
        Assert.True(ScriptAssembler.TryAssemble(assembly, out var script, out var errors, "test"), string.Join('\n', errors));
        delegate* unmanaged[Cdecl]<ulong, byte*, long, Status> load = &Exports.Load;
        var data = ScriptLoader.Save(script);
        fixed (byte* start = data)
            Assert.Equal(Status.Ok, load(Handle, start, data.Length));
        Assert.Equal(Status.Ok, Attach());
    }

    internal long ExitCode()
    {
        long value;
        delegate* unmanaged[Cdecl]<ulong, long*, Status> get = &Exports.GetExitCode;
        Assert.Equal(Status.Ok, get(Handle, &value));
        return value;
    }

    internal (int Code, string Text) Error()
    {
        int code;
        long length;
        delegate* unmanaged[Cdecl]<ulong, int*, byte*, long, long*, Status> get = &Exports.GetError;
        var buffer = new byte[4096];
        fixed (byte* start = buffer)
            Assert.Equal(Status.Ok, get(Handle, &code, start, buffer.Length, &length));
        return (code, Encoding.UTF8.GetString(buffer, 0, (int)length));
    }
}
