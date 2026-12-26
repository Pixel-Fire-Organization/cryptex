using System.Numerics;
using Cryptex;
using Cryptex.Compiler;
using Cryptex.VM.Execution;
using Cryptex.VM.Hooks;
using PythonTranspiler.Compilation;

namespace PythonTranspiler.Tests;

/// <summary>What the shared scenarios cannot show: failures, differences from Python, and what goes to the application.</summary>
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
    [InlineData("print(missing < 1)", ErrorCodes.VM2011_InvalidDataTypeAtSpecifiedLocation)]
    [InlineData("print(items[missing])", ErrorCodes.VM2011_InvalidDataTypeAtSpecifiedLocation)]
    [InlineData("for i in range(missing): pass", ErrorCodes.VM2011_InvalidDataTypeAtSpecifiedLocation)]
    [InlineData("print(1 // zero)", ErrorCodes.VM2015_DivisionByZero)]
    [InlineData("print(1 % zero)", ErrorCodes.VM2015_DivisionByZero)]
    [InlineData("print(1 / zero)", ErrorCodes.VM2015_DivisionByZero)]
    [InlineData("print(10.0 ** 30)", ErrorCodes.VM2016_FloatOverflow)]
    [InlineData("print(items[2])", ErrorCodes.VM2030_ArrayIndexOutOfRange)]
    [InlineData("print(items[-3])", ErrorCodes.VM2030_ArrayIndexOutOfRange)]
    [InlineData("items[2] = 1", ErrorCodes.VM2030_ArrayIndexOutOfRange)]
    [InlineData("items.pop(2)", ErrorCodes.VM2030_ArrayIndexOutOfRange)]
    [InlineData("print('ab'[2])", ErrorCodes.VM2031_StringPositionOutOfRange)]
    [InlineData("for i in range(0, 5, zero): pass", ErrorCodes.VM2043_LoopStepIsZero)]
    public void WrongValue_StopsTheScriptAtItsPlace(string statement, ErrorCodes code)
    {
        var (executor, _, hasSucceeded) = Run($"""
                                               zero, items = 0, [1, 2]
                                               missing: int | None = None
                                               if zero == 0:
                                                 {statement}
                                               """);

        Assert.False(hasSucceeded);
        Assert.Equal(code, executor.LastError!.Code);
        Assert.Equal(4, executor.LastError.Source!.Value.Line);
    }

    [Fact]
    public void Float_IsADecimal()
        => Assert.Equal(["True", "0.3"], Run("print(0.1 + 0.2 == 0.3)\nprint(0.1 + 0.2)").Output);

    [Fact]
    public void Print_WritesTextsAsTheyAre()
        => Assert.Equal(["", "a ", "b\nc"], Run("print()\nprint('a', '')\nprint('b\\nc')").Output);

    [Fact]
    public void Hook_GetsAListAndGivesAnInteger()
        => Assert.Equal(["6"], Run("# hook Test::Sum(array) -> int\nprint(Test.Sum([1, 2, 3]))", new SumHook()).Output);

    [Theory]
    [InlineData("exit()", 0)]
    [InlineData("exit(-1)", -1)]
    [InlineData("exit(3)", 3)]
    [InlineData("import sys\nsys.exit(7)", 7)]
    [InlineData("def f():\n    exit(4)\nf()", 4)]
    public void Exit_TakesAWholeNumber(string source, int expected) => Assert.Equal(expected, Run(source).Executor.GetExitCode());

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    [InlineData("\r")]
    public void EveryLineBreak_IsOneCharacter(string lineBreak)
        => Assert.Equal(["3", "2"], Run($"print(len(\"\"\"a{lineBreak}b\"\"\"))  # a comment{lineBreak}if True:{lineBreak}\tprint(2)").Output);

    // Since Python 3.12, which the scenarios do not need.
    [Theory]
    [InlineData("""print(f"{"#"}{"("} {f"{"}"}"}")""", "#( }")]
    [InlineData("""print(f"{len("a#b")}#{{{1}}}")  # f"{""", "3#{1}")]
    [InlineData("""
                print(f"{1 +  # not a "text"
                2}")
                """, "3")]
    [InlineData("""print(rf"\{1}\\", f"\\{2}")""", @"\1\\ \2")]
    public void StringInAString_CanHaveTheSameQuotes(string source, string expected) => Assert.Equal([expected], Run(source + "\nx = 1\n").Output);

    [Theory]
    [InlineData("if\"{\" == \"{\": print(1)")]
    [InlineData("print(1 if\"{\"else 2)")]
    [InlineData("print(1 if 0 or\"\\{\" else 2)")]
    public void KeywordInFrontOfAString_IsNoPrefix(string source) => Assert.Equal(["1"], Run(source + "  # it's\n").Output);

    [Fact]
    public void ByteOrderMark_IsNotCode()
    {
        Assert.Equal(["1"], Run("\uFEFFprint(1)").Output);
        Assert.StartsWith("(1,2): ", Assert.Throws<ScriptCompileException>(() => Run("\uFEFF1x")).Message[..7]);
    }

    [Fact]
    public void LinesInBrackets_CanHaveAnyIndentation()
        => Assert.Equal(["6 3"], Run("if True:\n    if True:\n        print(1 +\n 5  # why\n, 7 %\n4)").Output);
}
