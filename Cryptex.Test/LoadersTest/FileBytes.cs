using System.Diagnostics.CodeAnalysis;
using MessagePack;

namespace Cryptex.Test.LoadersTest;

/// <summary>Builds script files that <c>ScriptLoader.Save</c> would never write.</summary>
internal static class FileBytes
{
    /// <summary>Format version 1, VM version 1.0, debug, no signature.</summary>
    internal static readonly byte[] Header =
        [.. "CRXB"u8, 1, 0, /* VM */ 1, 0, 0, 0, 0, 0, /* build, reserved */ 0, 0, /* signature length */ 0, 0, 0, 0];

    internal static byte[] FromJson([StringSyntax(StringSyntaxAttribute.Json)] string envelope)
        => [.. Header, .. MessagePackSerializer.ConvertFromJson(envelope)];
}
