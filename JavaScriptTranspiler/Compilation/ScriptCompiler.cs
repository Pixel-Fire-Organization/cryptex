using Cryptex.Compiler;
using Cryptex.VM.Execution;
using Cryptex.VM.Execution.Scripts;

namespace JavaScriptTranspiler.Compilation;

/// <summary>
///     Compiles the supported JavaScript subset into a validated Cryptex <see cref="Script" />.
/// </summary>
public static class ScriptCompiler
{
    /// <exception cref="Exceptions.JavaScriptASTParseException">The source is not valid JavaScript.</exception>
    /// <exception cref="ScriptCompileException">The source uses something outside the supported subset.</exception>
    /// <param name="limits">The limits of the executor that will run the script.</param>
    public static Script Compile(string source, string name = "script", ExecutorLimits? limits = null)
        => ProgramCompiler.Compile(TreeBuilder.Build(Transpiler.Parse(source), name), limits);
}
