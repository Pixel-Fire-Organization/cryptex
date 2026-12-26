using System.Numerics;
using Cryptex;
using Cryptex.Compiler;
using Cryptex.VM.Execution;
using Cryptex.VM.Hooks;
using LuaTranspiler.Compilation;

namespace LuaTranspiler.Tests;

/// <summary>What the shared scenarios cannot show: failures, differences from Lua, and what goes to the application.</summary>
public sealed class RuntimeTests
{
    private sealed class SumHook() : Hook<VMValue[], BigInteger>("Test::Sum")
    {
        protected override BigInteger Execute(VMValue[] argument1, CancellationToken cancellationToken)
            => argument1.Aggregate(BigInteger.Zero, (sum, value) => sum + value.AsInteger());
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
    [InlineData("print(missing + 1)", ErrorCodes.VM2011_InvalidDataTypeAtSpecifiedLocation)]
    [InlineData("print(missing + 0.5)", ErrorCodes.VM2011_InvalidDataTypeAtSpecifiedLocation)]
    [InlineData("print(missing < 1)", ErrorCodes.VM2011_InvalidDataTypeAtSpecifiedLocation)]
    [InlineData("print('a' .. missing)", ErrorCodes.VM2011_InvalidDataTypeAtSpecifiedLocation)]
    [InlineData("print(missing << 1)", ErrorCodes.VM2011_InvalidDataTypeAtSpecifiedLocation)]
    [InlineData("print(small ^ 1)", ErrorCodes.VM2011_InvalidDataTypeAtSpecifiedLocation)]
    [InlineData("print(math.floor(small))", ErrorCodes.VM2011_InvalidDataTypeAtSpecifiedLocation)]
    [InlineData("print(list[missing])", ErrorCodes.VM2011_InvalidDataTypeAtSpecifiedLocation)]
    [InlineData("print(1 // zero)", ErrorCodes.VM2015_DivisionByZero)]
    [InlineData("print(1 % zero)", ErrorCodes.VM2015_DivisionByZero)]
    [InlineData("print(1 / zero)", ErrorCodes.VM2015_DivisionByZero)]
    [InlineData("print(10.0 ^ 30)", ErrorCodes.VM2016_FloatOverflow)]
    [InlineData("print(math.floor(10.0 ^ 20))", ErrorCodes.VM2041_NumberOutsideTypeRange)]
    [InlineData("list[4] = 1", ErrorCodes.VM2030_ArrayIndexOutOfRange)]
    [InlineData("list[0] = 1", ErrorCodes.VM2030_ArrayIndexOutOfRange)]
    [InlineData("table.insert(list, 4, 1)", ErrorCodes.VM2030_ArrayIndexOutOfRange)]
    [InlineData("table.remove(list, 4)", ErrorCodes.VM2030_ArrayIndexOutOfRange)]
    [InlineData("for i = 1, 2, zero do end", ErrorCodes.VM2043_LoopStepIsZero)]
    public void WrongValue_StopsTheScriptAtItsPlace(string statement, ErrorCodes code)
    {
        var (executor, _, hasSucceeded) = Run($"""
                                               local zero, list = 0, [[1, 2]]
                                               local missing, small
                                               if zero == 1 then missing, small = 1, 0.5 end
                                                 {statement}
                                               """.Replace("[[1, 2]]", "{1, 2}"));

        Assert.False(hasSucceeded);
        Assert.Equal(code, executor.LastError!.Code);
        Assert.Equal(4, executor.LastError.Source!.Value.Line);
    }

    [Fact]
    public void ListWithHoles_EndsWithAValue()
    {
        var (_, output, _) = Run("""
                                 local list = {1, nil, 3, nil}
                                 print(#list, list[2])
                                 for _, value in ipairs(list) do print(value) end
                                 list[3] = nil
                                 print(#list)
                                 """);

        Assert.Equal(["3\tnil", "1", "1"], output);
    }

    [Fact]
    public void FunctionWithoutAResult_GivesNil()
        => Assert.Equal(["1", "nil"], Run("function f(n) if n > 0 then return n end end print(f(1)) print(f(0))").Output);

    [Fact]
    public void Float_IsADecimal()
        => Assert.Equal(["true"], Run("print(0.1 + 0.2 == 0.3)").Output);

    [Fact]
    public void Hook_GetsAListAndGivesAnInteger()
    {
        const string DECLARATION = "-- hook Test::Sum(array) -> int\n";

        Assert.Equal(["6"], Run(DECLARATION + "print(Test.Sum({1, 2, 3}))", new SumHook()).Output);
        var (executor, _, hasSucceeded) = Run(DECLARATION + "print(Test.Sum({math.maxinteger, 1}))", new SumHook());
        Assert.False(hasSucceeded);
        Assert.Equal(ErrorCodes.VM2041_NumberOutsideTypeRange, executor.LastError!.Code);
    }

    [Theory]
    [InlineData("os.exit()", 0)]
    [InlineData("os.exit(-1)", -1)]
    [InlineData("os.exit(true)", 0)]
    [InlineData("os.exit(false)", 1)]
    public void Exit_TakesANumberOrABoolean(string source, int expected) => Assert.Equal(expected, Run(source).Executor.GetExitCode());

    [Fact]
    public void WindowsLineBreak_IsOneCharacter() => Assert.Equal(["3"], Run("print(#[[a\r\nb]])").Output);

    [Theory]
    [InlineData("return")]
    [InlineData("print(1)\nreturn -- the end")]
    [InlineData("return;")]
    public void Return_CanEndTheScript(string source) => Assert.True(Run(source).HasSucceeded);
}
