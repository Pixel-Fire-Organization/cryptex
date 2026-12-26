using System.Numerics;
using Cryptex.Compiler.Tree;
using Cryptex.VM.Execution;

namespace Cryptex.Compiler.Tests;

/// <summary>The parts of the shared form for languages that declare kinds, or have integers with a fixed size.</summary>
public sealed class TypedLanguageTest
{
    private static readonly CodeLocation s_place = new(1, 1);

    private static Constant Integer(BigInteger value) => new(s_place, VMValue.FromInteger(value), ValueKind.Integer);

    private static (List<string> Output, Executor Executor) Run(params Statement[] body) => Run(new Program("typed", [new Function("main") { Body = body }]));

    private static (List<string> Output, Executor Executor) Run(Program program)
    {
        List<string> output = [];
        var executor = new Executor(ProgramCompiler.Compile(program)) { Console = new ScriptConsole { Output = output.Add } };
        executor.ExecuteScript();
        return (output, executor);
    }

    private static string? Print(Expression value) => Run(new Print(s_place, value)).Output.SingleOrDefault();

    private static ErrorCodes? ErrorOf(Expression value) => Run(new Print(s_place, value)).Executor.LastError?.Code;

    [Theory]
    [InlineData("127", "127")]
    [InlineData("128", "-128")]
    [InlineData("-128", "-128")]
    [InlineData("-129", "127")]
    [InlineData("256", "0")]
    [InlineData("-100000000000000000000", "0")]
    public void Wrap_KeepsTheLowestBits(string value, string expected)
        => Assert.Equal(expected, Print(new Wrap(s_place, Integer(BigInteger.Parse(value)), 8)));

    [Theory]
    [InlineData(-3, null)]
    [InlineData(4, null)]
    [InlineData(-4, ErrorCodes.VM2041_NumberOutsideTypeRange)]
    [InlineData(5, ErrorCodes.VM2041_NumberOutsideTypeRange)]
    public void RangeCheck_StopsTheScriptOutside(int value, ErrorCodes? expected)
        => Assert.Equal(expected, ErrorOf(new RangeCheck(s_place, Integer(value), -3, 4)));

    [Fact]
    public void Conversion_WorksInBothDirections()
    {
        var third = new Binary(s_place, BinaryOperator.Divide, "/", new Conversion(s_place, Integer(7), ValueKind.Float), Integer(2));

        Assert.Equal("-3", Print(new Conversion(s_place, new Unary(s_place, UnaryOperator.Negate, "-", third), ValueKind.Integer)));
        Assert.Equal(ErrorCodes.VM2040_IntegerOutsideFloatRange, ErrorOf(new Conversion(s_place, Integer(BigInteger.Pow(10, 30)), ValueKind.Float)));
    }

    [Fact]
    public void DeclaredKinds_AreEnoughWithoutAnyUse()
    {
        var list = new Variable("list", ValueKind.ListOf(ValueKind.String));
        var unused = new Function("unused", s_place, ValueKind.String) { Parameters = [list] };
        unused.Body = [new Return(s_place, new Element(s_place, new VariableValue(s_place, list), Integer(0)))];

        Assert.NotNull(ProgramCompiler.Compile(new Program("typed", [new Function("main"), unused])));
    }

    [Fact]
    public void FunctionWithADeclaredResult_NeedsNoReturnIfItNeverEnds()
    {
        var endless = new Function("endless", s_place, ValueKind.Integer) { Body = [new Loop(s_place, null, new Block(s_place, []))] };
        var empty = new Function("empty", s_place, ValueKind.Integer);

        Assert.NotNull(ProgramCompiler.Compile(new Program("typed", [new Function("main"), endless])));
        Assert.Throws<ScriptCompileException>(() => ProgramCompiler.Compile(new Program("typed", [new Function("main"), empty])));
    }

    [Fact]
    public void RemoveAt_GivesTheElementAndMovesTheOthers()
    {
        var list = new Variable("list");
        VariableValue Read() => new(s_place, list);
        var (output, _) = Run(
            new Evaluate(s_place, new Assignment(s_place, list, new NewList(s_place, [Integer(5), Integer(6), Integer(7)]))),
            new Print(s_place, new RemoveAt(s_place, Read(), Integer(1))),
            new Print(s_place, new Length(s_place, Read())),
            new Print(s_place, new Element(s_place, Read(), Integer(1))),
            new Print(s_place, new Element(s_place, Read(), Integer(2))));

        Assert.Equal(["6", "2", "7"], output);
    }

    [Theory]
    [InlineData(0, "0")]
    [InlineData(20, "20")]
    [InlineData(-1, null)]
    public void FilledList_HasTheLength(int count, string? expected)
        => Assert.Equal(expected, Print(new Length(s_place, new FilledList(s_place, Integer(count), Integer(1)))));

    [Fact]
    public void Fail_StopsTheScript()
        => Assert.Equal(ErrorCodes.VM2042_ListChangedInLoop, Run(new Fail(s_place, ErrorCodes.VM2042_ListChangedInLoop)).Executor.LastError!.Code);

    // "do { ... } while (0 != 0)" and the same as "while": whether the end can be reached.
    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, true, true)]
    [InlineData(true, false, true)]
    public void LoopWithAReturn_ReachesItsEnd(bool checksFirst, bool hasContinue, bool expected)
    {
        var condition = new Comparison(s_place, ComparisonOperator.NotEqual, "!=", Integer(0), Integer(0));
        Statement returns = new Return(s_place, null);
        var body = hasContinue ? new If(s_place, condition, new Continue(s_place), returns) : returns;

        Assert.Equal(expected, Reachability.ReachesEnd([new Loop(s_place, condition, body, ChecksFirst: checksFirst)]));
    }
}
