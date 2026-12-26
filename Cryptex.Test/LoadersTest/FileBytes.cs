using System.Diagnostics.CodeAnalysis;
using Cryptex.VM.Execution.Scripts.Loaders;
using MessagePack;

namespace Cryptex.Test.LoadersTest;

/// <summary>Builds script files that <c>ScriptLoader.Save</c> would never write.</summary>
internal static class FileBytes
{
    /// <summary>For tests of unsigned files, which the loader refuses by default.</summary>
    internal static readonly ScriptLoadOptions AllowDebug = new() { AllowDebugScripts = true };

    /// <summary>Format version 1, VM version 1.0, debug, no signature.</summary>
    internal static readonly byte[] Header =
        [.. "CRXB"u8, 1, 0, /* VM */ (byte)Executor.VM_VERSION.Major, 0, 0, 0, (byte)Executor.VM_VERSION.Minor, 0, /* build, reserved */ 0, 0, /* signature length */ 0, 0, 0, 0];

    internal static byte[] FromJson([StringSyntax(StringSyntaxAttribute.Json)] string envelope)
        => [.. Header, .. MessagePackSerializer.ConvertFromJson(envelope)];
}
