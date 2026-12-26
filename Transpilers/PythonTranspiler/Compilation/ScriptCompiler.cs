using Cryptex.Compiler;
using Cryptex.VM.Execution;
using Cryptex.VM.Execution.Scripts;

namespace PythonTranspiler.Compilation;

/// <summary>Compiles the supported subset of Python 3 into a validated Cryptex <see cref="Script" />.</summary>
public static class ScriptCompiler
{
    /// <param name="source">The Python code.</param>
    /// <param name="name">The name of the script.</param>
    /// <param name="limits">The limits of the executor that will run the script.</param>
    /// <exception cref="ScriptCompileException">The source is not valid Python, or uses something outside the supported subset.</exception>
    /// <exception cref="PlatformNotSupportedException">The parser is not available for this platform.</exception>
    public static Script Compile(string source, string name = "script", ExecutorLimits? limits = null)
        => ProgramCompiler.Compile(TreeBuilder.Build(SourceReader.Read(source, out var comments), comments, name), limits);
}
