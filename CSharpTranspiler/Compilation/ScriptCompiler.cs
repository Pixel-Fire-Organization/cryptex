using Cryptex.Compiler;
using Cryptex.VM.Execution;
using Cryptex.VM.Execution.Scripts;

namespace CSharpTranspiler.Compilation;

/// <summary>
///     Compiles the supported C# subset into a validated Cryptex <see cref="Script" />.
/// </summary>
public static class ScriptCompiler
{
    /// <exception cref="ScriptCompileException">The source is not valid C#, or uses something outside the supported subset.</exception>
    /// <param name="limits">The limits of the executor that will run the script.</param>
    public static Script Compile(string source, string name = "script", ExecutorLimits? limits = null)
        => ProgramCompiler.Compile(ProgramBinder.Bind(SourceReader.Read(source), name), limits);
}
