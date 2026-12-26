using Cryptex.VM.Execution.Scripts.Validation;

namespace Cryptex.VM.Execution.Scripts.Loaders;

public static class ScriptLoader
{
    private static readonly IScriptSerializer[] Serializers =
    [
        new JsonScriptSerializer(),
        new BinaryScriptSerializer(),
    ];

    public static Script? Load(byte[] data, ExecutorLimits? limits = null)
    {
        var script = Deserialize(data);
        if (script is null)
            return null;

        var result = ScriptValidator.Validate(script, limits);
        return result.IsValid ? script : null;
    }

    public static Script? Load(string path, ExecutorLimits? limits = null)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
            return null;
        return Load(File.ReadAllBytes(path), limits);
    }

    public static Script? LoadAndValidate(byte[] data, out ScriptValidationResult validationResult,
        ExecutorLimits? limits = null)
    {
        var script = Deserialize(data);
        if (script is null)
        {
            validationResult = ScriptValidationResult.Unloadable;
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
            validationResult = ScriptValidationResult.Unloadable;
            return null;
        }

        return LoadAndValidate(File.ReadAllBytes(path), out validationResult, limits);
    }

    private static Script? Deserialize(byte[] data) =>
        Serializers.FirstOrDefault(x => x.CanDeserialize(data.AsSpan()))?.Deserialize(data) ?? null;

    public static byte[] Save(Script script, ScriptFormat format = ScriptFormat.Binary)
        => GetSerializer(format).Serialize(script);

    public static void Save(Script script, string path, ScriptFormat format = ScriptFormat.Binary)
        => File.WriteAllBytes(path, Save(script, format));

    private static IScriptSerializer GetSerializer(ScriptFormat format) =>
        Serializers.FirstOrDefault(x => x.Format == format) ?? new BinaryScriptSerializer();
}