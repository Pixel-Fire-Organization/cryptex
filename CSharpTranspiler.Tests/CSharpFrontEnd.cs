using Cryptex.TranspilerTesting;
using Cryptex.VM.Execution.Scripts;
using CSharpTranspiler.Compilation;

namespace CSharpTranspiler.Tests;

/// <summary>Also compiled into Cryptex.AotTest.</summary>
public sealed class CSharpFrontEnd : IFrontEnd
{
    public static string Name => "CSharp";
    public static string Extension => ".cs";
    public static Script Compile(string source) => ScriptCompiler.Compile(source);
}
