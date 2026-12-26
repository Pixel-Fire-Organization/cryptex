using System.Security.Cryptography;
using Cryptex.Compiler;
using Cryptex.VM.Assembler;
using Cryptex.VM.Execution;
using Cryptex.VM.Execution.Scripts;
using Cryptex.VM.Execution.Scripts.Loaders;
using JavaScriptTranspiler.Exceptions;

namespace Cryptex.Cli;

/// <summary>Gets valid scripts from script files and source files.</summary>
internal static class ScriptFiles
{
    internal const string EXTENSION = ".crx";

    private delegate Script Compiler(string source, string path, ExecutorLimits limits);

    private static readonly Dictionary<string, Compiler> s_compilers = new(StringComparer.OrdinalIgnoreCase)
    {
        [".casm"] = Assemble,
        [".cs"] = CompileCSharp,
        [".js"] = CompileJavaScript,
        [".lua"] = CompileLua,
        [".py"] = CompilePython
    };

    internal static bool IsSource(string path) => s_compilers.ContainsKey(Path.GetExtension(path));

    /// <exception cref="ToolException">The file cannot be read, or its source has errors.</exception>
    internal static Script Compile(string path, ExecutorLimits limits)
    {
        if (!s_compilers.TryGetValue(Path.GetExtension(path), out var compiler))
            throw new ToolException(ExitCodes.WRONG_ARGUMENTS,
                $"{path}: This is not a source file. The extension must be {string.Join(" or ", s_compilers.Keys)}.");

        return compiler(Files.ReadText(path), path, limits);
    }

    /// <exception cref="ToolException">The file cannot be read, or the script is not accepted.</exception>
    internal static Script Load(string path, ExecutorLimits limits, IReadOnlyList<string> publicKeys, bool allowDebug)
    {
        var options = new ScriptLoadOptions
        {
            Limits = limits, AllowDebugScripts = allowDebug, PublicKeys = [.. publicKeys.Select(ReadPublicKey)]
        };

        // Before reading, so that a huge file does not fill the memory first. The loader makes the message.
        byte[] data = Files.GetSize(path) > limits.MaxFileSize ? [] : Files.ReadBytes(path);
        Script? script;
        if (data.Length == 0)
        {
            script = ScriptLoader.LoadAndValidate(path, out var result, options);
            return script ?? throw Refused(path, result);
        }

        if (publicKeys.Count == 0 && ScriptLoader.ReadBuildType(data) is ScriptBuildType.Release)
            throw new ToolException(ExitCodes.REFUSED,
                $"{path}: This is a release script. Give the key of its publisher with --public-key.");

        script = ScriptLoader.LoadAndValidate(data, out var validation, options);
        return script ?? throw Refused(path, validation);
    }

    internal static ECDsa ReadPrivateKey(string path)
    {
        var pem = Files.ReadText(path);
        var key = ECDsa.Create();
        try
        {
            key.ImportFromPem(pem);
            // Fails for a public key.
            key.ExportParameters(true);
            return key;
        }
        catch (Exception ex) when (ex is CryptographicException or ArgumentException)
        {
            key.Dispose();
            throw new ToolException(ExitCodes.FILE_ERROR, $"{path}: This is not an unencrypted ECDSA private key in the PEM format.");
        }
    }

    private static ScriptPublicKey ReadPublicKey(string path)
    {
        var pem = Files.ReadText(path);
        using var key = ECDsa.Create();
        try
        {
            key.ImportFromPem(pem);
            return ScriptPublicKey.FromKey(key);
        }
        catch (Exception ex) when (ex is CryptographicException or ArgumentException)
        {
            throw new ToolException(ExitCodes.FILE_ERROR, $"{path}: This is not an ECDSA P-256 key in the PEM format.");
        }
    }

    private static Script Assemble(string source, string path, ExecutorLimits limits)
        => ScriptAssembler.TryAssemble(source, out var script, out var errors, Path.GetFileNameWithoutExtension(path), limits)
            ? script
            // A message with a place starts with "(line,column): ", any other one with ": ".
            : throw new ToolException(ExitCodes.REFUSED, [.. errors.Select(error => path + error)]);

    private static Script CompileCSharp(string source, string path, ExecutorLimits limits)
        => CompileWith(CSharpTranspiler.Compilation.ScriptCompiler.Compile, source, path, limits);

    private static Script CompileJavaScript(string source, string path, ExecutorLimits limits)
        => CompileWith(JavaScriptTranspiler.Compilation.ScriptCompiler.Compile, source, path, limits);

    private static Script CompileLua(string source, string path, ExecutorLimits limits)
        => CompileWith(LuaTranspiler.Compilation.ScriptCompiler.Compile, source, path, limits);

    private static Script CompilePython(string source, string path, ExecutorLimits limits)
        => CompileWith(PythonTranspiler.Compilation.ScriptCompiler.Compile, source, path, limits);

    private static Script CompileWith(Func<string, string, ExecutorLimits?, Script> compile, string source, string path, ExecutorLimits limits)
    {
        try
        {
            return compile(source, Path.GetFileNameWithoutExtension(path), limits);
        }
        catch (Exception ex) when (ex is JavaScriptASTParseException or ScriptCompileException)
        {
            // The message starts with "(line,column): ".
            throw new ToolException(ExitCodes.REFUSED, path + ex.Message);
        }
        catch (PlatformNotSupportedException ex)
        {
            throw new ToolException(ExitCodes.REFUSED, $"{path}: {ex.Message}");
        }
        catch (InvalidOperationException ex)
        {
            // Limits that are smaller than usual can make the validator refuse the result.
            throw new ToolException(ExitCodes.REFUSED, $"{path}: {ex.Message}");
        }
    }

    private static ToolException Refused(string path, VM.Execution.Scripts.Validation.ScriptValidationResult result)
        => new(ExitCodes.REFUSED, [.. result.Errors.Select(error => $"{path}: {error.Message}")]);
}
