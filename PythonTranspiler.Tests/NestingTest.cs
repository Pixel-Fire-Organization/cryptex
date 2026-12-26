using Cryptex.Compiler;
using PythonTranspiler.Compilation;

namespace PythonTranspiler.Tests;

/// <summary>No source may end the process or take very long.</summary>
public sealed class NestingTest
{
    private static string Repeat(string text, int count) => string.Concat(Enumerable.Repeat(text, count));

    [Theory]
    [InlineData("x = ", "(", "", "")]
    [InlineData("x = ", "(-", "1", ")")]
    [InlineData("x = ", "[", "", "]")]
    [InlineData("x = ", "f(", "", ")")]
    [InlineData("x = ", "x[", "0", "]")]
    [InlineData("x = 1\ny = x", "[0]", "", "")]
    [InlineData("x = ", "not ", "1", "")]
    [InlineData("x = ", "- ", "1", "")]
    [InlineData("x = ", "2 ** ", "1", "")]
    [InlineData("x = ", "1 + ", "1", "")]
    [InlineData("x = ", "True and ", "True", "")]
    [InlineData("x = 1 ", "< 2 ", "", "")]
    [InlineData("x = ", "1 if True else ", "1", "")]
    [InlineData("x = ", "isawait ", "x", "lambda x::>}")]
    [InlineData("", "if True:\n    pass\nel", "", "")]
    [InlineData("if True:\n    pass\n", "elif True:\n    pass\n", "", "")]
    [InlineData("x = ", "f'{", "1", "}'")]
    [InlineData("", "'''", "'''", "")]
    [InlineData("", "'\n", "", "")]
    public void DeepNesting_DoesNotEndTheProcess(string start, string open, string middle, string close)
    {
        var failure = Record.Exception(() => ScriptCompiler.Compile(start + Repeat(open, 20_000) + middle + Repeat(close, 20_000)));

        // What fits depends on the size of the stack.
        Assert.True(failure is null or ScriptCompileException, failure?.ToString());
    }

    [Fact]
    public void Blocks_CanBeNested100LevelsDeep()
    {
        static string Blocks(int count)
            => string.Concat(Enumerable.Range(0, count).Select(level => new string(' ', level) + "if True:\n")) + new string(' ', count) + "pass\n";

        Assert.NotNull(ScriptCompiler.Compile(Blocks(99)));
        Assert.Contains("nested more than 100 levels deep", Assert.Throws<ScriptCompileException>(() => ScriptCompiler.Compile(Blocks(101))).Message);
    }

    [Theory]
    [InlineData("\\\n")]
    [InlineData("\n")]
    [InlineData("# a comment\n")]
    [InlineData("  \n")]
    public void ManyLinesWithoutCode_AreReadQuickly(string line)
        => Assert.NotNull(ScriptCompiler.Compile("x = 1 " + Repeat(line, 100_000) + "\nif x == 1:\n    x = 2\n" + Repeat("    # a comment\n", 100_000)));

    [Fact]
    public void LongScript_IsAccepted()
        => Assert.NotNull(ScriptCompiler.Compile(
            "x = " + Repeat("(", 100) + "1" + Repeat(")", 100) + "\n"
            // Many in a row are not nested.
            + Repeat("if x < 2 and x < 3:\n    x = -x - -2\nelif x == 4:\n    x = 1\nelse:\n    x = 2\n", 2_000)
            + Repeat("while x > 100:\n    x = x - 1\n", 300)));

    [Fact]
    public void SmallStack_IsEnough()
    {
        Exception? failure = null;
        var source = "x = " + Repeat("(", 190) + "1" + Repeat(")", 190);
        var thread = new Thread(() => failure = Record.Exception(() => ScriptCompiler.Compile(source)), 256 * 1024);
        thread.Start();
        thread.Join();

        // What does not fit is refused.
        Assert.True(failure is null or ScriptCompileException, failure?.ToString());
    }
}
