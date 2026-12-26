namespace Cryptex.VM.Execution.Scripts.Loaders;

public interface IScriptSerializer
{
    ScriptFormat Format { get; }

    bool CanDeserialize(ReadOnlySpan<byte> data);

    byte[] Serialize(Script script);

    /// <param name="data">The content of the file.</param>
    /// <param name="problem">Why the data could not be read, or <c>null</c> when it was.</param>
    /// <returns><c>null</c> when the data is damaged. Never throws because of the content.</returns>
    Script? Deserialize(byte[] data, out string? problem);
}

