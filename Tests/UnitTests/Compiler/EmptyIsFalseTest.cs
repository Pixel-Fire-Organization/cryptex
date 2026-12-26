using System.Globalization;
using System.Numerics;
using Cryptex.Compiler.Tree;
using Cryptex.VM.Execution;

namespace Cryptex.Compiler.Tests;

/// <summary>The parts of the shared form for languages such as Python, where 0 and everything empty is false.</summary>
public sealed class EmptyIsFalseTest
{
    private static readonly CodeLocation s_place = new(1, 1);
    private static readonly TextStyle s_style = new("yes", "no", "none", 6, 8);

    private static Constant Integer(BigInteger value) => new(s_place, VMValue.FromInteger(value), ValueKind.Integer);

    private static Constant Float(string value) => new(s_place, VMValue.FromFloat(decimal.Parse(value, CultureInfo.InvariantCulture)), ValueKind.Float);

    private static Constant String(string value) => new(s_place, VMValue.FromString(value), ValueKind.String);

    private static Constant Boolean(bool value) => new(s_place, VMValue.FromInteger(value ? 1 : 0), ValueKind.Boolean);

    private static Nil Nil() => new(s_place);

    private static Evaluate Assign(Variable variable, Expression value) => new(s_place, new Assignment(s_place, variable, value));

    private static VariableValue Value(Variable variable) => new(s_place, variable);

    private static NewList List(params Expression[] elements) => new(s_place, elements);

    private static (Executor Executor, string? Output) Run(Expression value, params Statement[] before)
    {
        List<string> output = [];
        var print = new Print(s_place, new Text(s_place, value, s_style, false));
        var executor = new Executor(ProgramCompiler.Compile(new Program("empty", [new Function("main") { Body = [.. before, print] }]) { MixesNumbers = true }))
        {
            Console = new ScriptConsole { Output = output.Add }
        };
        executor.ExecuteScript();
        return (executor, output.SingleOrDefault());
    }

    private static string? Print(Expression value, params Statement[] before) => Run(value, before).Output;

    [Fact]
    public void Truth_LooksAtTheValue()
    {
        (Expression Value, string Expected)[] cases =
        [
            (Integer(0), "no"), (Integer(-1), "yes"), (Float("0.0"), "no"), (Float("0.5"), "yes"), (String(""), "no"), (String("0"), "yes"), (Nil(), "no"),
            (Boolean(false), "no"), (Boolean(true), "yes"), (List(Integer(0)), "yes"), (new Slice(s_place, List(Integer(0)), Integer(1), Nil()), "no")
        ];

        foreach (var (value, expected) in cases)
        {
            var variable = new Variable("value");
            Assert.Equal(expected, Print(new IsTruthy(s_place, value) { IsEmptyFalse = true }));
            Assert.Equal(expected, Print(new IsTruthy(s_place, Value(variable)) { IsEmptyFalse = true }, Assign(variable, value)));
        }
    }

    [Fact]
    public void Choice_GivesOneOfItsSides()
    {
        Choice Choose(bool isAnd, Expression left, Expression right) => new(s_place, isAnd, left, right) { IsEmptyFalse = true };

        Assert.Equal("5", Print(Choose(false, Integer(0), Integer(5))));
        Assert.Equal("3", Print(Choose(false, Integer(3), Integer(5))));
        Assert.Equal("0", Print(Choose(true, Integer(0), Integer(5))));
        Assert.Equal("5", Print(Choose(true, Integer(3), Integer(5))));
        Assert.Equal("b", Print(Choose(false, String(""), String("b"))));
        Assert.Equal("none", Print(Choose(true, Nil(), Integer(5))));
        Assert.Throws<ScriptCompileException>(() => Print(Choose(true, Integer(0), String("a"))));
    }

    [Theory]
    [InlineData(null, null, "abcd")]
    [InlineData(1, null, "bcd")]
    [InlineData(null, 3, "abc")]
    [InlineData(1, 3, "bc")]
    [InlineData(-3, -1, "bc")]
    [InlineData(-9, 9, "abcd")]
    [InlineData(3, 1, "")]
    [InlineData(4, null, "")]
    [InlineData(9, 12, "")]
    [InlineData(null, -9, "")]
    public void Slice_IsAPartOfAStringOrList(int? first, int? last, string expected)
    {
        Expression Bound(int? position) => position is { } known ? Integer(known) : Nil();
        Slice Part(Expression value) => new(s_place, value, Bound(first), Bound(last));

        Assert.Equal(expected, Print(Part(String("abcd"))));

        var list = new Variable("list");
        var length = new Length(s_place, Part(Value(list)));
        Assert.Equal($"{expected.Length}", Print(length, Assign(list, List(Integer(97), Integer(98), Integer(99), Integer(100)))));
        if (expected != "")
            Assert.Equal($"{(int)expected[0]}",
                Print(new Element(s_place, Part(Value(list)), Integer(0)), Assign(list, List(Integer(97), Integer(98), Integer(99), Integer(100)))));
    }

    [Fact]
    public void Slice_IsANewList()
    {
        var list = new Variable("list");
        var part = new Variable("part");

        Assert.Equal("1", Print(new Element(s_place, Value(list), Integer(0)), Assign(list, List(Integer(1), Integer(2))),
            Assign(part, new Slice(s_place, Value(list), Nil(), Nil())),
            new Evaluate(s_place, new SetElement(s_place, Value(part), Integer(0), Integer(5)))));
    }

    [Fact]
    public void Slice_NeedsAStringOrListAndIntegers()
    {
        Assert.Throws<ScriptCompileException>(() => Print(new Slice(s_place, Integer(5), Nil(), Nil())));
        Assert.Throws<ScriptCompileException>(() => Print(new Slice(s_place, String("a"), String("b"), Nil())));
    }

    [Fact]
    public void Addition_JoinsOnlyTwoStrings()
    {
        Binary Add(Expression left, Expression right) => new(s_place, BinaryOperator.AddOrConcatenate, "+", left, right);

        Assert.Equal("ab", Print(Add(String("a"), String("b"))));
        Assert.Equal("3", Print(Add(Integer(1), Integer(2))));
        Assert.Equal("1.5", Print(Add(Integer(1), Float("0.5"))));
        Assert.Throws<ScriptCompileException>(() => Print(Add(String("a"), Integer(1))));
    }

    [Fact]
    public void Power_IsOnlyForIntegers()
    {
        Binary Power(Expression left, Expression right) => new(s_place, BinaryOperator.Power, "**", left, right);

        Assert.Equal("1024", Print(Power(Integer(2), Integer(10))));
        Assert.Throws<ScriptCompileException>(() => Print(Power(Float("0.5"), Integer(10))));
        Assert.Equal(ErrorCodes.VM2012_InstructionArgumentIsOutOfRange, Run(Power(Integer(2), Integer(-1))).Executor.LastError!.Code);
    }

    [Fact]
    public void Compound_RunsStatementsBeforeItsValue()
    {
        var sum = new Variable("sum");
        var counter = new Variable("counter");
        var loop = new Loop(s_place, new Comparison(s_place, ComparisonOperator.Less, "<", Value(counter), Integer(4)),
            Assign(sum, new Binary(s_place, BinaryOperator.Add, "+", Value(sum), Value(counter))),
            new Evaluate(s_place, new Step(s_place, counter, true, true, "++")));
        var compound = new Compound(s_place, [Assign(sum, Integer(0)), Assign(counter, Integer(0)), loop], Value(sum));

        // The value on the left has to survive the statements.
        Assert.Equal("106", Print(new Binary(s_place, BinaryOperator.Add, "+", Integer(100), compound)));
    }

    [Fact]
    public void ListWithNil_GivesValuesThatCanBeNil()
    {
        var list = new Variable("list");
        var item = new Variable("item");
        Statement[] fill = [Assign(list, List(Integer(1), Nil())), new Evaluate(s_place, new Append(s_place, Value(list), Nil()))];

        Assert.Equal("none", Print(new Element(s_place, Value(list), Integer(1)), fill));
        Assert.Equal("7", Print(new Choice(s_place, false, Value(item), Integer(7)), [.. fill, Assign(item, new RemoveLast(s_place, Value(list)))]));
        Assert.Equal("yes", Print(new IsNil(s_place, new RemoveAt(s_place, Value(list), Integer(1))), fill));
    }
}
