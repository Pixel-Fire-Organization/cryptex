using System.Security.Cryptography;
using Cryptex.VM.Execution.Scripts.Validation;

namespace Cryptex.VM.Execution.Scripts.Loaders;

public static class ScriptLoader
{
    public static Script? Load(byte[] data, ScriptLoadOptions? options = null) => LoadAndValidate(data, out _, options);

    public static Script? Load(string path, ScriptLoadOptions? options = null) => LoadAndValidate(path, out _, options);

    public static Script? LoadAndValidate(byte[] data, out ScriptValidationResult validationResult,
        ScriptLoadOptions? options = null)
    {
        if (IsTooLarge(data.LongLength, options, out validationResult))
            return null;

        var script = BinaryScriptSerializer.Deserialize(data, out var problem, options);
        if (script is null)
        {
            validationResult = new ScriptValidationResult([problem!.Value], []);
            return null;
        }

        validationResult = ScriptValidator.Validate(script, options?.Limits);
        return validationResult.IsValid ? script : null;
    }

    public static Script? LoadAndValidate(string path, out ScriptValidationResult validationResult,
        ScriptLoadOptions? options = null)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
        {
            validationResult = CouldNotLoad($"The file '{path}' does not exist.");
            return null;
        }

        // Checked before reading, so that a huge file does not fill the memory first.
        return IsTooLarge(new FileInfo(path).Length, options, out validationResult)
            ? null
            : LoadAndValidate(File.ReadAllBytes(path), out validationResult, options);
    }

    private static bool IsTooLarge(long size, ScriptLoadOptions? options, out ScriptValidationResult result)
    {
        var maximum = (options ?? ScriptLoadOptions.Default).Limits.MaxFileSize;
        result = size > maximum
            ? ScriptValidationResult.Failed(ScriptValidationErrorCode.FileTooLarge,
                $"The script has {size} bytes, but at most {maximum} are allowed.")
            : ScriptValidationResult.Valid;
        return !result.IsValid;
    }

    private static ScriptValidationResult CouldNotLoad(string message) =>
        ScriptValidationResult.Failed(ScriptValidationErrorCode.CouldNotLoad, message);

    /// <summary>Makes a debug file.</summary>
    /// <param name="script">The script to save. It is not validated.</param>
    /// <param name="privateKey">Signs the file. Optional in a debug file.</param>
    public static byte[] Save(Script script, ECDsa? privateKey = null)
        => BinaryScriptSerializer.Serialize(script, ScriptBuildType.Debug, privateKey);

    public static void Save(Script script, string path, ECDsa? privateKey = null)
        => File.WriteAllBytes(path, Save(script, privateKey));

    /// <summary>Makes a file for distribution, signed and without names.</summary>
    /// <param name="script">The script to save. It is not validated.</param>
    /// <param name="privateKey">An ECDSA key on the curve P-256.</param>
    /// <exception cref="ArgumentException">The key is on another curve.</exception>
    public static byte[] SaveRelease(Script script, ECDsa privateKey)
        => BinaryScriptSerializer.Serialize(script, ScriptBuildType.Release, privateKey);

    public static void SaveRelease(Script script, string path, ECDsa privateKey)
        => File.WriteAllBytes(path, SaveRelease(script, privateKey));
}
