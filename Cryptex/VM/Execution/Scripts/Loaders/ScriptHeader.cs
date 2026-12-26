using System.Buffers.Binary;
using MessagePack;

namespace Cryptex.VM.Execution.Scripts.Loaders;

/// <summary>
///     The start of a script file: everything needed to refuse it before its content is read.
///     All numbers are little-endian. The layout is described in Docs/Specs/BinaryFormat.md.
/// </summary>
internal readonly record struct ScriptHeader(VMVersion VMVersion, ScriptBuildType BuildType, int SignatureLength)
{
    internal const ushort FORMAT_VERSION = 1;

    /// <summary>The size without the signature, which follows directly.</summary>
    internal const int SIZE = 18;

    internal int ContentStart => SIZE + SignatureLength;

    private static ReadOnlySpan<byte> Magic => "CRXB"u8;

    internal void Write(Span<byte> target)
    {
        Magic.CopyTo(target);
        BinaryPrimitives.WriteUInt16LittleEndian(target[4..], FORMAT_VERSION);
        BinaryPrimitives.WriteInt32LittleEndian(target[6..], VMVersion.Major);
        BinaryPrimitives.WriteUInt16LittleEndian(target[10..], VMVersion.Minor);
        target[12] = (byte)BuildType;
        target[13] = 0;
        BinaryPrimitives.WriteInt32LittleEndian(target[14..], SignatureLength);
    }

    /// <exception cref="MessagePackSerializationException">This VM cannot read the file.</exception>
    internal static ScriptHeader Read(ReadOnlySpan<byte> data)
    {
        if (!data.StartsWith(Magic))
            throw Refused("It does not start with 'CRXB', so it is not a script file.");

        // The version comes first, because the rest of the header may differ in another version.
        if (data.Length < 6)
            throw Refused("The header is not complete.");
        var version = BinaryPrimitives.ReadUInt16LittleEndian(data[4..]);
        if (version != FORMAT_VERSION)
            throw Refused($"It has the format version {version}, but this VM reads only {FORMAT_VERSION}. Files from before format version 1 have to be compiled again.");

        if (data.Length < SIZE)
            throw Refused("The header is not complete.");

        var header = new ScriptHeader(
            new VMVersion(BinaryPrimitives.ReadInt32LittleEndian(data[6..]), BinaryPrimitives.ReadUInt16LittleEndian(data[10..])),
            (ScriptBuildType)data[12],
            BinaryPrimitives.ReadInt32LittleEndian(data[14..]));

        if (header.BuildType is not (ScriptBuildType.Debug or ScriptBuildType.Release))
            throw Refused($"The build type {data[12]} is unknown.");
        if (header.SignatureLength is not (0 or ScriptSignature.SIZE))
            throw Refused($"A signature has {ScriptSignature.SIZE} bytes, not {header.SignatureLength}.");
        if (data.Length < header.ContentStart)
            throw Refused("The signature is not complete.");
        if (data[13] != 0)
            throw Refused("A reserved byte of the header is not zero.");

        return header;
    }

    private static MessagePackSerializationException Refused(string message) => new(message);
}
