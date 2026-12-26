using Cryptex.TranspilerTesting;
using Cryptex.VM.Execution.Scripts;
using PythonTranspiler.Compilation;

namespace PythonTranspiler.Tests;

/// <summary>Also compiled into Cryptex.AotTest.</summary>
public sealed class PythonFrontEnd : IFrontEnd
{
    public static string Name => "Python";
    public static string Extension => ".py";
    public static Script Compile(string source) => ScriptCompiler.Compile(source);
}
