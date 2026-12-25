using Cryptex.Compiler;
using Cryptex.VM.Execution;
using Cryptex.VM.Execution.Scripts;
using JavaScriptTranspiler.Compilation;
using JavaScriptTranspiler.Exceptions;

namespace JavaScriptTranspiler;

public class Program
{
    public const int WRONG_ARGUMENTS = 1;
    public const int UNREADABLE_FILE = 2;
    public const int COMPILE_ERROR = 3;
    public const int RUNTIME_ERROR = 4;
    public const int RESULT_OUT_OF_RANGE = 5;

    /// <returns>The value that the script returns, or one of the constants above.</returns>
    public static int Main(string[] args)
    {
        if (args.Length != 1)
            return Fail(WRONG_ARGUMENTS, "Usage: JavaScriptTranspiler <script.js>");

        var path = args[0];
        string source;
        try
        {
            source = File.ReadAllText(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return Fail(UNREADABLE_FILE, $"{path}: {ex.Message}");
        }

        Script script;
        try
        {
            script = ScriptCompiler.Compile(source, Path.GetFileNameWithoutExtension(path));
        }
        catch (Exception ex) when (ex is JavaScriptASTParseException or ScriptCompileException)
        {
            // The message starts with "(line,column): ".
            return Fail(COMPILE_ERROR, path + ex.Message);
        }

        var executor = new Executor(script) { Console = ScriptConsole.SystemConsole };
        if (!executor.ExecuteScript())
        {
            var error = executor.LastError!;
            var position = error.Source is { } place ? $"({place.Line},{place.Column})" : "";
            return Fail(RUNTIME_ERROR, $"{path}{position}: {error.Message}");
        }

        var result = executor.GetExitCode();
        return result >= int.MinValue && result <= int.MaxValue
            ? (int)result
            : Fail(RESULT_OUT_OF_RANGE, $"{path}: The script returned {result}, which does not fit in an exit code of 32 bits.");
    }

    private static int Fail(int exitCode, string message)
    {
        Console.Error.WriteLine(message);
        return exitCode;
    }
}
