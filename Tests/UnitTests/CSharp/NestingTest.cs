using Cryptex.Compiler;
using CSharpTranspiler.Compilation;

namespace CSharpTranspiler.Tests;

/// <summary>The parser ends the whole process when it runs out of stack, so deep nesting must not reach it.</summary>
public sealed class NestingTest
{
    private static string Repeat(string text, int count) => string.Concat(Enumerable.Repeat(text, count));

    [Theory]
    [InlineData("int x = ", "(", "1", ")", ";")]
    [InlineData("int x = ", "(", "", "", "")]
    [InlineData("", "A<", "int", ">", " x;")]
    [InlineData("", "A<", "", "", "")]
    [InlineData("string x = ", "$\"{", "1", "}\"", ";")]
    [InlineData("string x = ", "$@\"{", "1", "}\"", ";")]
    [InlineData("string x = ", "$\"\"\"{", "1", "}\"\"\"", ";")]
    [InlineData("string x = $\"{", "(", "1", ")", "}\";")]
    [InlineData("bool x = a is ", "not ", "b", "", ";")]
    [InlineData("bool x = a is ", "{P:", "1", "}", ";")]
    [InlineData("var x = a", "?.b", "", "", ";")]
    [InlineData("bool x = a", "<b", "", "", ";")]
    [InlineData("var x = from a in b ", "select a into c ", "select c", "", ";")]
    [InlineData("", "{", "", "}", "")]
    // Closing brackets that are no code must not hide the open ones.
    [InlineData("int x = ", "(/*)*/", "1", ")", ";")]
    [InlineData("int x = ", "(//)\n", "1", ")", ";")]
    [InlineData("var x = ", "F(')', ", "1", ")", ";")]
    [InlineData("var x = ", "F(\"\\\")\", ", "1", ")", ";")]
    [InlineData("var x = ", "F(@\"\"\")\", ", "1", ")", ";")]
    [InlineData("var x = ", "F(\"\"\"a)\"\"\", ", "1", ")", ";")]
    [InlineData("var x = ", "F($\"){0}\", ", "1", ")", ";")]
    [InlineData("var x = ", "F($$\"\"\"){{0}}\"\"\", ", "1", ")", ";")]
    public void DeepNesting_IsRefused(string start, string open, string middle, string close, string end)
    {
        var error = Assert.Throws<ScriptCompileException>(() => ScriptCompiler.Compile(start + Repeat(open, 100_000) + middle + Repeat(close, 100_000) + end));

        Assert.Contains("nested too deeply", error.Message);
    }

    [Theory]
    [InlineData("1 + ", "1", "")]
    [InlineData("-", "1", "")]
    [InlineData("true ? 1 : ", "1", "")]
    public void LongChain_IsRefusedOrCompiled(string open, string middle, string close)
    {
        var source = "int x = " + Repeat(open, 100_000) + middle + Repeat(close, 100_000) + ";";

        Assert.Throws<ScriptCompileException>(() => ScriptCompiler.Compile(source));
    }

    [Fact]
    public void UsualNesting_IsAccepted()
    {
        var source = "int x = " + Repeat("(", 100) + "1" + Repeat(")", 100) + ";\n"
                     // Many in a row are not nested.
                     + Repeat("if (x < 2 && x < 3) { x = x < 4 ? 1 : 2; }\n", 2_000)
                     + "string s = \"((((<<<<\" + '(' + @\"{{\"\"{{\" + $\"{{{x}}}({(x < 2 ? \"(\" : \")\")}\";";

        Assert.NotNull(ScriptCompiler.Compile(source));
    }

    [Fact]
    public void SmallStack_IsEnough()
    {
        Exception? failure = null;
        var source = "int x = " + Repeat("(", 190) + "1" + Repeat(")", 190) + ";";
        var thread = new Thread(() => failure = Record.Exception(() => ScriptCompiler.Compile(source)), 256 * 1024);
        thread.Start();
        thread.Join();

        // The rest of the compiler still uses the stack of the caller, and refuses what does not fit.
        Assert.True(failure is null or ScriptCompileException, failure?.ToString());
    }
}
