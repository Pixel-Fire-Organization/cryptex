using System.Globalization;
using System.Numerics;
using Cryptex.Compiler.Tree;
using Cryptex.VM.Execution;

namespace Cryptex.Compiler.Tests;

/// <summary>The parts of the shared form for languages such as Lua, with nil and mixed numbers.</summary>
public sealed class LooseLanguageTest
{
    private static readonly CodeLocation s_place = new(1, 1);
    private static readonly TextStyle s_style = new("yes", "no", "none", 6, 8);

    private static Constant Integer(BigInteger value) => new(s_place, VMValue.FromInteger(value), ValueKind.Integer);

    private static Constant Float(string value) => new(s_place, VMValue.FromFloat(decimal.Parse(value, CultureInfo.InvariantCulture)), ValueKind.Float);

    private static Constant String(string value) => new(s_place, VMValue.FromString(value), ValueKind.String);

    private static Constant Boolean(bool value) => new(s_place, VMValue.FromInteger(value ? 1 : 0), ValueKind.Boolean);

    private static Nil Nil() => new(s_place);

    private static Text TextOf(Expression value) => new(s_place, value, s_style, false);

    private static Evaluate Assign(Variable variable, Expression value) => new(s_place, new Assignment(s_place, variable, value));

    private static string? Print(Expression value, params Statement[] before)
    {
        List<string> output = [];
        var program = new Program("loose", [new Function("main") { Body = [.. before, new Print(s_place, TextOf(value))] }]) { MixesNumbers = true };
        var executor = new Executor(ProgramCompiler.Compile(program)) { Console = new ScriptConsole { Output = output.Add } };
        executor.ExecuteScript();
        return output.SingleOrDefault();
    }

    [Theory]
    [InlineData("0", "0.0")]
    [InlineData("3.00", "3.0")]
    [InlineData("-2.50", "-2.5")]
    [InlineData("1234567.8", "1234570.0")]
    [InlineData("99999.95", "100000.0")]
    [InlineData("99999999.6", "1e+08")]
    [InlineData("99999949", "99999900.0")]
    [InlineData("123456789", "1.23457e+08")]
    [InlineData("0.1234565", "0.123456")]
    [InlineData("0.1234575", "0.123458")]
    [InlineData("0.0001", "0.0001")]
    [InlineData("0.00001", "1e-05")]
    [InlineData("0.0000000000125", "1.25e-11")]
    [InlineData("79228162514264337593543950335", "7.92282e+28")]
    [InlineData("0.0000000000000000000000000001", "1e-28")]
    public void FloatText_HasTheDigitsOfTheStyle(string value, string expected) => Assert.Equal(expected, Print(Float(value)));

    [Fact]
    public void Text_NamesTheOtherValues()
    {
        Assert.Equal("yes", Print(Boolean(true)));
        Assert.Equal("no", Print(Boolean(false)));
        Assert.Equal("none", Print(Nil()));
        Assert.Equal("-5", Print(Integer(-5)));
    }

    [Theory]
    [InlineData(7, 2, 3, 1)]
    [InlineData(-7, 2, -4, 1)]
    [InlineData(7, -2, -4, -1)]
    [InlineData(-7, -2, 3, -1)]
    [InlineData(-6, 2, -3, 0)]
    public void FloorDivision_RoundsDown(int left, int right, int quotient, int remainder)
    {
        // Through a variable as well, because a constant divisor has a shorter form.
        var divisor = new Variable("divisor");
        foreach (var isConstant in new[] { true, false })
        {
            Expression Right() => isConstant ? Integer(right) : new VariableValue(s_place, divisor);
            Assert.Equal($"{quotient}", Print(new Binary(s_place, BinaryOperator.FloorDivide, "//", Integer(left), Right()), Assign(divisor, Integer(right))));
            Assert.Equal($"{remainder}", Print(new Binary(s_place, BinaryOperator.FloorRemainder, "%", Integer(left), Right()), Assign(divisor, Integer(right))));
        }

        Assert.Equal($"{quotient}.0", Print(new Binary(s_place, BinaryOperator.FloorDivide, "//", Float($"{left}"), Integer(right))));
        Assert.Equal($"{remainder}.0", Print(new Binary(s_place, BinaryOperator.FloorRemainder, "%", Integer(left), Float($"{right}"))));
    }

    [Fact]
    public void Choice_GivesOneOfItsSides()
    {
        Assert.Equal("0", Print(new Choice(s_place, false, Integer(0), Integer(5))));
        Assert.Equal("5", Print(new Choice(s_place, false, Nil(), Integer(5))));
        Assert.Equal("none", Print(new Choice(s_place, true, Nil(), Integer(5))));
        Assert.Equal("no", Print(new Choice(s_place, true, Boolean(false), Boolean(true))));
        // The kind of the condition does not matter here, although "and" alone could give it.
        Assert.Equal("b", Print(new Choice(s_place, false, new Choice(s_place, true, Boolean(false), String("a")), String("b"))));
        Assert.Throws<ScriptCompileException>(() => Print(new Choice(s_place, true, Boolean(false), String("a"))));
    }

    [Fact]
    public void VariableThatIsAlwaysNil_NeedsNoKind()
    {
        var first = new Variable("first");
        var second = new Variable("second");

        Assert.Equal("none", Print(new VariableValue(s_place, second), Assign(first, Nil()), Assign(second, new VariableValue(s_place, first))));
        // The kind that is found later wins.
        Assert.Equal("4", Print(new VariableValue(s_place, second), Assign(first, Nil()), Assign(second, new VariableValue(s_place, first)),
            Assign(second, new Choice(s_place, false, new VariableValue(s_place, first), Integer(4)))));
    }

    [Theory]
    [InlineData(1, 1, "2")]
    [InlineData(1, 62, "4611686018427387904")]
    [InlineData(1, 63, "-9223372036854775808")]
    [InlineData(1, 64, "0")]
    [InlineData(-1, -1, "9223372036854775807")]
    [InlineData(-1, -63, "1")]
    [InlineData(-1, -64, "0")]
    [InlineData(-5, 0, "-5")]
    public void Shift64_FillsWithZeros(int value, int count, string expected)
        => Assert.Equal(expected, Print(new Shift64(s_place, Integer(value), Integer(count))));

    [Fact]
    public void IntegerVariable_DoesNotTakeAFloat()
    {
        var number = new Variable("number");

        var error = Assert.Throws<ScriptCompileException>(() => Print(new VariableValue(s_place, number), Assign(number, Float("0.5")), Assign(number, Integer(1))));

        Assert.StartsWith("(1,1): A Float variable cannot take an Integer.", error.Message);
    }
}
