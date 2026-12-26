using System.Security.Cryptography;
using Cryptex.VM.Execution.Scripts.Validation;

namespace Cryptex.VM.Execution.Scripts.Loaders;

public static class BinaryScriptSerializer
{
    /// <param name="script">The script to write. It is not validated.</param>
    /// <param name="buildType">A release file contains no names and must be signed.</param>
    /// <param name="privateKey">An ECDSA key on the curve P-256.</param>
    /// <exception cref="ArgumentException">A release build has no key, or the key is on another curve.</exception>
    public static byte[] Serialize(Script script, ScriptBuildType buildType = ScriptBuildType.Debug, ECDsa? privateKey = null)
    {
        if (privateKey is not null)
            ScriptSignature.CheckCurve(privateKey);
        else if (buildType != ScriptBuildType.Debug)
            throw new ArgumentException("A release script has to be signed.", nameof(privateKey));

        var header = new ScriptHeader(script.VMVersion, buildType, privateKey is null ? 0 : ScriptSignature.SIZE);
        var content = ScriptMessagePack.Write(script, buildType);
        var file = new byte[header.ContentStart + content.Length];
        header.Write(file);
        content.CopyTo(file, header.ContentStart);
        if (privateKey is not null)
            ScriptSignature.Sign(file, privateKey);
        return file;
    }

    /// <param name="data">The content of a script file, which may be damaged.</param>
    /// <param name="problem">Why the data was not accepted, or <c>null</c> when it was.</param>
    /// <param name="options">Which files are accepted.</param>
    /// <returns><c>null</c> when the data is not accepted. Never throws because of the content.</returns>
    public static Script? Deserialize(byte[] data, out ScriptValidationError? problem, ScriptLoadOptions? options = null)
    {
        options ??= ScriptLoadOptions.Default;
        try
        {
            var header = ScriptHeader.Read(data);
            problem = ScriptValidator.CheckVersion(header.VMVersion)
                      ?? ScriptSignature.Check(data, header, options);
            if (problem is not null)
                return null;

            var script = ScriptMessagePack.Read(data.AsMemory(header.ContentStart), header, options.Limits);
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
