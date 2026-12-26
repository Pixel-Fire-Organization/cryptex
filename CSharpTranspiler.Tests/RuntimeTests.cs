using Cryptex;
using Cryptex.Compiler;
using Cryptex.VM.Execution;
using Cryptex.VM.Hooks;
using CSharpTranspiler.Compilation;

namespace CSharpTranspiler.Tests;

/// <summary>What the shared scenarios cannot show: failures, and what goes to the application.</summary>
public sealed class RuntimeTests
{
    private sealed class LargeHook() : Hook<VMValue[], System.Numerics.BigInteger>("Test::Sum")
    {
        protected override System.Numerics.BigInteger Execute(VMValue[] argument1, CancellationToken cancellationToken)
            => argument1.Aggregate(System.Numerics.BigInteger.Zero, (sum, value) => sum + value.AsInteger());
    }

    private static (Executor Executor, List<string> Output, bool HasSucceeded) Run(string source, params Hook[] hooks)
    {
        List<string> output = [];
        var executor = new Executor(ScriptCompiler.Compile(source)) { Console = new ScriptConsole { Output = output.Add } };
        var registry = new HookRegistry();
        foreach (var hook in hooks)
            registry.Register(hook);
        Assert.Empty(executor.Attach(registry));
        return (executor, output, executor.ExecuteScript());
    }

    [Theory]
    [InlineData("a[2]++;", ErrorCodes.VM2030_ArrayIndexOutOfRange)]
    [InlineData("a[-1] = 1;", ErrorCodes.VM2030_ArrayIndexOutOfRange)]
    [InlineData("list.RemoveAt(1);", ErrorCodes.VM2030_ArrayIndexOutOfRange)]
    [InlineData("list.RemoveAt(-1);", ErrorCodes.VM2030_ArrayIndexOutOfRange)]
    [InlineData("Console.WriteLine(\"ab\"[zero + 2]);", ErrorCodes.VM2031_StringPositionOutOfRange)]
    [InlineData("a[0] = 1 / zero;", ErrorCodes.VM2015_DivisionByZero)]
    [InlineData("a[0] = int.MinValue / (zero - 1);", ErrorCodes.VM2041_NumberOutsideTypeRange)]
    [InlineData("a[0] = (int)large;", ErrorCodes.VM2041_NumberOutsideTypeRange)]
    [InlineData("a[0] = (int)(large * large);", ErrorCodes.VM2041_NumberOutsideTypeRange)]
    [InlineData("large *= decimal.MaxValue;", ErrorCodes.VM2016_FloatOverflow)]
    [InlineData("foreach (int n in list) list.Add(n);", ErrorCodes.VM2042_ListChangedInLoop)]
    [InlineData("foreach (int n in list) list.RemoveAt(0);", ErrorCodes.VM2042_ListChangedInLoop)]
    public void WhereCSharpThrows_TheScriptStopsAtItsPlace(string statement, ErrorCodes code)
    {
        var (executor, _, hasSucceeded) = Run($$"""
                                                int zero = 0;
                                                decimal large = 3000000000m;
                                                int[] a = [1, 2];
                                                List<int> list = [1];
                                                  {{statement}}
                                                """);

        Assert.False(hasSucceeded);
        Assert.Equal(code, executor.LastError!.Code);
        Assert.Equal(5, executor.LastError.Source!.Value.Line);
    }

    [Fact]
    public void Hook_UsesTheTypesOfItsDeclaration()
    {
        var (_, output, hasSucceeded) = Run("""
                                            // hook Test::Sum(long[]) -> long
                                            Console.WriteLine(Test.Sum([1, long.MaxValue - 1]) - 1);
                                            """, new LargeHook());

        Assert.True(hasSucceeded);
        Assert.Equal(["9223372036854775806"], output);
    }

    [Fact]
    public void Hook_WithAResultOutsideOfItsType_StopsTheScript()
    {
        var (executor, _, hasSucceeded) = Run("""
                                              // hook Test::Sum(int[]) -> int
                                              Console.WriteLine(Test.Sum([1, int.MaxValue]));
                                              """, new LargeHook());

        Assert.False(hasSucceeded);
        Assert.Equal(ErrorCodes.VM2041_NumberOutsideTypeRange, executor.LastError!.Code);
    }

    [Fact]
    public void WriteLine_WithoutAValue_PrintsAnEmptyLine() => Assert.Equal(["a", "", "b"], Run("Console.WriteLine('a'); Console.WriteLine(); Console.WriteLine('b');").Output);

    [Fact]
    public void ExitCode_CanBeNegative()
    {
        var (executor, _, hasSucceeded) = Run("const int FAILED = -1; return FAILED;");

        Assert.True(hasSucceeded);
        Assert.Equal(-1, executor.GetExitCode());
    }

    [Fact]
    public void Lines_AreCountedAsInTheParser()
    {
        var error = Assert.Throws<ScriptCompileException>(() => ScriptCompiler.Compile("int a = 1;\r\n\r\n\n  #if A"));

        Assert.Equal((4, 3), (error.Line, error.Column));
    }
}
