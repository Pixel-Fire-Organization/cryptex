using Cryptex.VM.Execution;
using JavaScriptTranspiler.Compilation;

namespace JavaScriptTranspiler;

public class Program
{
    public static int Main(string[] args)
    {
        if (args.Length != 1)
        {
            Console.Error.WriteLine("Usage: JavaScriptTranspiler <script.js>");
            return 2;
        }

        var script = ScriptCompiler.Compile(File.ReadAllText(args[0]), Path.GetFileNameWithoutExtension(args[0]));

        var executor = new Executor(script);
        return executor.ExecuteScript() ? (int)executor.GetExitCode() : 1;
    }
}
