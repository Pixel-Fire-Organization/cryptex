using Cryptex.TranspilerTesting;
using Cryptex.VM.Execution.Scripts;
using JavaScriptTranspiler.Compilation;

namespace JavaScriptTranspiler.Tests;

/// <summary>Also compiled into Cryptex.AotTest.</summary>
public sealed class JavaScriptFrontEnd : IFrontEnd
{
    public static string Name => "JavaScript";
    public static string Extension => ".js";
    public static Script Compile(string source) => ScriptCompiler.Compile(source);
}
