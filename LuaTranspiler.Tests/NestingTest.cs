using Cryptex.Compiler;
using LuaTranspiler.Compilation;

namespace LuaTranspiler.Tests;

/// <summary>Loretta fails with an internal error when it runs out of stack, so deep nesting must not reach it.</summary>
public sealed class NestingTest
{
    private static string Repeat(string text, int count) => string.Concat(Enumerable.Repeat(text, count));

    [Theory]
    [InlineData("x = ", "(", "1", ")")]
    [InlineData("x = ", "(", "", "")]
    [InlineData("x = ", "{", "", "}")]
    [InlineData("x = ", "a[", "1", "]")]
    [InlineData("x = ", "f(", "", ")")]
    [InlineData("x = ", "not ", "a", "")]
    [InlineData("x = ", "- ", "1", "")]
    [InlineData("x = ", "-(", "1", ")")]
    [InlineData("x = ", "2^", "1", "")]
    [InlineData("x = ", "2^-", "1", "")]
    [InlineData("", "do ", "", " end")]
    [InlineData("", "if a then ", "", " end")]
    [InlineData("", "while a do ", "", " end")]
    [InlineData("", "repeat ", "", " until a")]
    [InlineData("", "function f() ", "", " end")]
    // Words in a text or a comment close nothing.
    [InlineData("", "do --[[ end ]] ", "", " end")]
    [InlineData("x = ", "f(\")\", ", "1", ")")]
    // Neither does a bracket that does not fit.
    [InlineData("", "( end ", "", "")]
    public void DeepNesting_IsRefused(string start, string open, string middle, string close)
    {
        var error = Assert.Throws<ScriptCompileException>(() => ScriptCompiler.Compile(start + Repeat(open, 20_000) + middle + Repeat(close, 20_000)));

        Assert.Contains("nested more than 200 levels deep", error.Message);
    }

    [Theory]
    [InlineData("1 + ")]
    [InlineData("true and ")]
    public void LongChain_IsRefused(string part)
        => Assert.Throws<ScriptCompileException>(() => ScriptCompiler.Compile("x = " + Repeat(part, 100_000) + "1"));

    [Fact]
    public void UsualNesting_IsAccepted()
        => Assert.NotNull(ScriptCompiler.Compile(
            "local x = " + Repeat("(", 100) + "1" + Repeat(")", 100) + "\n"
            // Many in a row are not nested.
            + Repeat("if x < 2 and x < 3 then x = -x - -2 elseif x == 4 then x = 1 else x = 2 end\n", 2_000)
            + Repeat("while x > 100 do x = x - 1 end repeat x = x + 1 until x > 5\n", 300)));

    [Fact]
    public void SmallStack_IsEnough()
    {
        Exception? failure = null;
        var source = "x = " + Repeat("(", 190) + "1" + Repeat(")", 190);
        var thread = new Thread(() => failure = Record.Exception(() => ScriptCompiler.Compile(source)), 256 * 1024);
        thread.Start();
        thread.Join();

        // The rest of the compiler still uses the stack of the caller, and refuses what does not fit.
        Assert.True(failure is null or ScriptCompileException, failure?.ToString());
    }
}
