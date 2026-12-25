using MessagePack;

namespace Cryptex.VM.Execution.Scripts.Loaders;

/// <summary>Reads MessagePack data that may be damaged or come from an attacker.</summary>
internal static class ScriptReader
{
    private static readonly MessagePackSerializerOptions Options =
        MessagePackSerializerOptions.Standard.WithSecurity(MessagePackSecurity.UntrustedData);

    /// <exception cref="MessagePackSerializationException">The data is not exactly one <typeparamref name="T" />.</exception>
    internal static T Read<T>(ReadOnlyMemory<byte> data)
    {
        var value = MessagePackSerializer.Deserialize<T>(data, Options, out var bytesRead);
        return bytesRead == data.Length
            ? value
            : throw new MessagePackSerializationException(
                $"{data.Length - bytesRead} unexpected byte(s) follow the script.");
    }

    /// <summary>Turns every failure while reading into a <paramref name="problem" /> for the caller.</summary>
    internal static Script? TryRead(Func<Script?> read, out string? problem)
    {
        try
        {
            var script = read();
            problem = script is null ? "The data does not contain a script." : null;
            return script;
        }
        catch (Exception ex)
        {
            PrintingDelegates.WriteException(ex);
            // The outer message of MessagePack only says that reading failed; the cause is inside.
            problem = ex.GetBaseException().Message;
            return null;
        }
    }
}
