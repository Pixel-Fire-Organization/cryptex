using Cryptex.TranspilerTesting;
using Cryptex.VM.Assembler;
using Cryptex.VM.Execution.Scripts;

namespace Cryptex.Test.AssemblerTests;

/// <summary>Text assembly is no transpiler, but it can express everything, so it shows what the scenarios need.</summary>
public sealed class AssemblyFrontEnd : IFrontEnd
{
    public static string Name => "Assembly";
    public static string Extension => ".casm";
    public static bool NamesVariables => false;

    public static Script Compile(string source) => ScriptAssembler.TryAssemble(source, out var script, out var errors)
        ? script
        : throw new FormatException(string.Join("\n", errors));
}

public sealed class AssemblyFrontEndTest : FrontEndTest<AssemblyFrontEnd>;
