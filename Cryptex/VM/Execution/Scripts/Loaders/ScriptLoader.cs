using Cryptex.VM.Execution.Scripts.Validation;

namespace Cryptex.VM.Execution.Scripts.Loaders;

public static class ScriptLoader
{
    private static readonly IScriptSerializer[] Serializers =
    [
        new JsonScriptSerializer(),
        new BinaryScriptSerializer(),
    ];

    public static Script? Load(byte[] data, ExecutorLimits? limits = null) => LoadAndValidate(data, out _, limits);

    public static Script? Load(string path, ExecutorLimits? limits = null) => LoadAndValidate(path, out _, limits);

    public static Script? LoadAndValidate(byte[] data, out ScriptValidationResult validationResult,
        ExecutorLimits? limits = null)
    {
        if (IsTooLarge(data.LongLength, limits, out validationResult))
            return null;

        if (Serializers.FirstOrDefault(x => x.CanDeserialize(data)) is not { } serializer)
        {
            validationResult = CouldNotLoad("The data is empty.");
            return null;
        }

        var script = serializer.Deserialize(data, out var problem);
        if (script is null)
        {
            validationResult = CouldNotLoad($"The script data could not be read: {problem}");
            return null;
        }

        validationResult = ScriptValidator.Validate(script, limits);
        return validationResult.IsValid ? script : null;
    }

    public static Script? LoadAndValidate(string path, out ScriptValidationResult validationResult,
        ExecutorLimits? limits = null)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
        {
            validationResult = CouldNotLoad($"The file '{path}' does not exist.");
            return null;
        }

        // Checked before reading, so that a huge file does not fill the memory first.
        return IsTooLarge(new FileInfo(path).Length, limits, out validationResult)
            ? null
            : LoadAndValidate(File.ReadAllBytes(path), out validationResult, limits);
    }

    private static bool IsTooLarge(long size, ExecutorLimits? limits, out ScriptValidationResult result)
    {
        var maximum = (limits ?? ExecutorLimits.Default).MaxFileSize;
        result = size > maximum
            ? ScriptValidationResult.Failed(ScriptValidationErrorCode.FileTooLarge,
                $"The script has {size} bytes, but at most {maximum} are allowed.")
            : ScriptValidationResult.Valid;
        return !result.IsValid;
    }

    private static ScriptValidationResult CouldNotLoad(string message) =>
        ScriptValidationResult.Failed(ScriptValidationErrorCode.CouldNotLoad, message);

    public static byte[] Save(Script script, ScriptFormat format = ScriptFormat.Binary)
        => GetSerializer(format).Serialize(script);

    public static void Save(Script script, string path, ScriptFormat format = ScriptFormat.Binary)
        => File.WriteAllBytes(path, Save(script, format));

    private static IScriptSerializer GetSerializer(ScriptFormat format) =>
        Serializers.FirstOrDefault(x => x.Format == format) ?? new BinaryScriptSerializer();
}