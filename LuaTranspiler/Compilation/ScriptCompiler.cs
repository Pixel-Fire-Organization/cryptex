using Cryptex.Compiler;
using Cryptex.VM.Execution;
using Cryptex.VM.Execution.Scripts;

namespace LuaTranspiler.Compilation;

/// <summary>Compiles the supported subset of Lua 5.4 into a validated Cryptex <see cref="Script" />.</summary>
public static class ScriptCompiler
{
    /// <param name="source">The Lua code.</param>
    /// <param name="name">The name of the script.</param>
    /// <param name="limits">The limits of the executor that will run the script.</param>
    /// <exception cref="ScriptCompileException">The source is not valid Lua, or uses something outside the supported subset.</exception>
    public static Script Compile(string source, string name = "script", ExecutorLimits? limits = null)
        => ProgramCompiler.Compile(TreeBuilder.Build(SourceReader.Read(source), name), limits);
}
