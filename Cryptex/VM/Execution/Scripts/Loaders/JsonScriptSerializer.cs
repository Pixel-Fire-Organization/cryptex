using System.Text;
using MessagePack;

namespace Cryptex.VM.Execution.Scripts.Loaders;

public sealed class JsonScriptSerializer : IScriptSerializer
{
    public ScriptFormat Format => ScriptFormat.Json;

    public bool CanDeserialize(ReadOnlySpan<byte> data)
        => data.Length > 0 && data[0] == (byte)'{';

    public byte[] Serialize(Script script)
    {
        var msgpackBytes = MessagePackSerializer.Serialize(script);
        return Encoding.UTF8.GetBytes(MessagePackSerializer.ConvertToJson(msgpackBytes));
    }

    public Script? Deserialize(byte[] data, out string? problem) => ScriptReader.TryRead(
        () => ScriptReader.Read<Script?>(MessagePackSerializer.ConvertFromJson(Encoding.UTF8.GetString(data))),
        out problem);
}
