using Cryptex.TranspilerTesting;
using Cryptex.VM.Execution.Scripts;
using LuaTranspiler.Compilation;

namespace LuaTranspiler.Tests;

/// <summary>Also compiled into Cryptex.AotTest.</summary>
public sealed class LuaFrontEnd : IFrontEnd
{
    public static string Name => "Lua";
    public static string Extension => ".lua";
    public static Script Compile(string source) => ScriptCompiler.Compile(source);
}
