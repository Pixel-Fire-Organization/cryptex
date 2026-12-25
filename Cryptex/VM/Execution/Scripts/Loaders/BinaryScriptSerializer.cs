using Cryptex.VM.Execution.Scripts.Validation;

namespace Cryptex.VM.Execution.Scripts.Loaders;

public static class BinaryScriptSerializer
{
    public static byte[] Serialize(Script script)
    {
        var content = ScriptMessagePack.Write(script);
        var file = new byte[ScriptHeader.SIZE + content.Length];
        new ScriptHeader(script.VMVersion, ScriptBuildType.Debug, 0).Write(file);
        content.CopyTo(file, ScriptHeader.SIZE);
        return file;
    }

    /// <param name="data">The content of a script file, which may be damaged.</param>
    /// <param name="problem">Why the data could not be read, or <c>null</c> when it was.</param>
    /// <returns><c>null</c> when the data is damaged. Never throws because of the content.</returns>
    public static Script? Deserialize(byte[] data, out ScriptValidationError? problem)
    {
        try
        {
            var header = ScriptHeader.Read(data);
            problem = ScriptValidator.CheckVersion(header.VMVersion);
            if (problem is not null)
                return null;

            var script = ScriptMessagePack.Read(data.AsMemory(ScriptHeader.SIZE), header.VMVersion);
            if (script is null)
                problem = Unreadable("The data does not contain a script.");
            return script;
        }
        catch (Exception ex)
        {
            PrintingDelegates.WriteException(ex);
            problem = Unreadable(ex.Message);
            return null;
        }
    }

    private static ScriptValidationError Unreadable(string reason) =>
        new(ScriptValidationErrorCode.CouldNotLoad, $"The script data could not be read: {reason}");
}
