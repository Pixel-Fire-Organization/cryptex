namespace Cryptex.VM.Execution.Scripts.Loaders;

public static class BinaryScriptSerializer
{
    // Magic header "CRXB" distinguishes the extended format (with constants) from the legacy raw MessagePack.
    private static ReadOnlySpan<byte> Magic => "CRXB"u8;

    public static byte[] Serialize(Script script) => [.. Magic, .. ScriptMessagePack.Write(script)];

    /// <param name="data">The content of a script file, which may be damaged.</param>
    /// <param name="problem">Why the data could not be read, or <c>null</c> when it was.</param>
    /// <returns><c>null</c> when the data is damaged. Never throws because of the content.</returns>
    public static Script? Deserialize(byte[] data, out string? problem)
    {
        try
        {
            var script = data.AsSpan().StartsWith(Magic)
                ? ScriptMessagePack.Read(data.AsMemory(Magic.Length))
                : ScriptMessagePack.ReadOldForm(data);
            problem = script is null ? "The data does not contain a script." : null;
            return script;
        }
        catch (Exception ex)
        {
            PrintingDelegates.WriteException(ex);
            problem = ex.Message;
            return null;
        }
    }
}
