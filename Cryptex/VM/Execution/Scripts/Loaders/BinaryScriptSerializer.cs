using System.Globalization;
using System.Numerics;
using Cryptex.VM.Execution;
using MessagePack;

// A file or code without nullable checks can put null where the annotations do not allow it.
// ReSharper disable NullCoalescingConditionIsAlwaysNotNullAccordingToAPIContract
// ReSharper disable ConditionalAccessQualifierIsNonNullableAccordingToAPIContract
namespace Cryptex.VM.Execution.Scripts.Loaders;

public static class BinaryScriptSerializer
{
    // Magic header "CRXB" distinguishes the extended format (with constants) from the legacy raw MessagePack.
    private static ReadOnlySpan<byte> Magic => [0x43, 0x52, 0x58, 0x42];

    public static byte[] Serialize(Script script)
    {
        var envelope = BuildEnvelope(script);
        var serialized = MessagePackSerializer.Serialize(envelope);
        var result = new byte[Magic.Length + serialized.Length];
        Magic.CopyTo(result);
        serialized.CopyTo(result, Magic.Length);
        return result;
    }

    /// <param name="data">The content of a script file, which may be damaged.</param>
    /// <param name="problem">Why the data could not be read, or <c>null</c> when it was.</param>
    /// <returns><c>null</c> when the data is damaged. Never throws because of the content.</returns>
    public static Script? Deserialize(byte[] data, out string? problem) => ScriptReader.TryRead(
        () => data.AsSpan().StartsWith(Magic)
            ? ReadEnvelope(data.AsMemory(Magic.Length))
            : ScriptReader.Read<Script?>(data),
        out problem);

    private static ScriptBinaryEnvelope BuildEnvelope(Script script)
    {
        var constantCount = script.ConstantsBlock.Count;
        var constants = new ScriptConstantEntry[constantCount];
        for (var i = 0; i < constantCount; i++)
        {
            var value = script.ConstantsBlock.Get(i);
            constants[i] = new ScriptConstantEntry { Kind = (byte)value.Kind, Value = value.ToString() };
        }
        return new ScriptBinaryEnvelope { Script = script, Constants = constants };
    }

    private static Script? ReadEnvelope(ReadOnlyMemory<byte> data)
    {
        var envelope = ScriptReader.Read<ScriptBinaryEnvelope?>(data);
        if (envelope?.Script is not { } script)
            return null;

        if (script.Chunks is null)
            throw new MessagePackSerializationException("The script has no list of chunks.");

        return new Script(script.ScriptName, script.VMVersion, script.EntryPointName, script.Chunks,
            ReconstructConstants(envelope.Constants ?? []));
    }

    private static VMValue[] ReconstructConstants(ScriptConstantEntry[] entries)
    {
        var result = new VMValue[entries.Length];
        for (var i = 0; i < entries.Length; i++)
        {
            var entry = entries[i];
            if (entry?.Value is null)
                throw new MessagePackSerializationException($"Constant {i} is null.");

            result[i] = (VMValueKind)entry.Kind switch
            {
                VMValueKind.Integer => VMValue.FromInteger(BigInteger.Parse(entry.Value, CultureInfo.InvariantCulture)),
                VMValueKind.Float   => VMValue.FromFloat(decimal.Parse(entry.Value, CultureInfo.InvariantCulture)),
                VMValueKind.String  => VMValue.FromString(entry.Value),
                VMValueKind.Undefined => VMValue.Undefined,
                _ => throw new MessagePackSerializationException($"Constant {i} has the unknown kind {entry.Kind}.")
            };
        }
        return result;
    }
}

[MessagePackObject(keyAsPropertyName: true, AllowPrivate = true)]
internal sealed class ScriptBinaryEnvelope
{
    public Script? Script { get; set; }
    public ScriptConstantEntry[] Constants { get; set; } = [];
}

[MessagePackObject(keyAsPropertyName: true, AllowPrivate = true)]
internal sealed class ScriptConstantEntry
{
    public byte Kind { get; set; }
    public string Value { get; set; } = "";
}


