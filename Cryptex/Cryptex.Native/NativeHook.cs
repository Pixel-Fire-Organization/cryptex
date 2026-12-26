using Cryptex.VM.Execution;
using Cryptex.VM.Hooks;

namespace Cryptex.Native;

/// <summary>A hook that is a C function.</summary>
internal sealed unsafe class NativeHook(HookSignature signature, delegate* unmanaged[Cdecl]<void*, ulong, int> function, void* userData)
    : Hook(signature)
{
    protected override VMValue Execute(ReadOnlySpan<VMValue> arguments, CancellationToken cancellationToken)
    {
        var call = new HookCall(arguments.ToArray(), Signature.Result);
        var handle = Handles.Add(call);
        try
        {
            var result = function(userData, handle);
            return result == 0
                ? call.Result
                : throw new InvalidOperationException($"The hook {Signature.Name} returned {result}.");
        }
        finally
        {
            Handles.Remove(handle);
        }
    }
}
