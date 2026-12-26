using System.Text;
using Cryptex.Compiler;
using PythonTranspiler.Compilation;

namespace PythonTranspiler.Tests;

/// <summary>The parser is C code, where a mistake could end the process.</summary>
public sealed class NativeParserTest
{
    // The original of Native/tree-sitter-python/src/scanner.c writes behind its buffer here. See Native/README.md.
    [Theory]
    [InlineData(520, 1)]
    [InlineData(700, 3)]
    [InlineData(511, 0)]
    [InlineData(1_100, 200)]
    public void ManyBlocksAndOpenStrings_DoNotEndTheProcess(int blocks, int strings)
    {
        var source = new StringBuilder();
        for (var level = 0; level < blocks; level++)
            source.Append(' ', level).Append("if x:\n");
        source.Append(' ', blocks);
        for (var i = 0; i < strings; i++)
            source.Append(i % 2 == 0 ? "f\"{" : "f'{");

        for (var i = 0; i < 20; i++)
            Assert.Throws<ScriptCompileException>(() => ScriptCompiler.Compile(source.ToString()));
    }

    [Fact]
    public void AnyText_IsReadOrRefused()
    {
        string[] parts =
        [
            "(", ")", "[", "]", "{", "}", "f'", "f\"", "'", "\"", "\"\"\"", "{{", "\n", "\n    ", "\t", "\f", "\r", "\\", "\\\n", "#", "if x:", "else:", "for x in y",
            "def f(", "lambda:", "not ", "x", "1", "0x", "1.", "=", "==", ",", ":", ";", "*", "**", "@", "match x:", "class A:", "async ", "await ", "with ", "print ",
            "->", "!r", ":=", "`", "\uFEFF", "\u200B", "\u00E9", "\uD83D\uDE00", "\uD83D", "\uDE00", "\0"
        ];
        var random = new Random(57);
        for (var i = 0; i < 3_000; i++)
        {
            var source = string.Concat(Enumerable.Range(0, random.Next(1, 60)).Select(_ => parts[random.Next(parts.Length)]));
            var failure = Record.Exception(() => ScriptCompiler.Compile(source));
            Assert.True(failure is null or ScriptCompileException, $"{source}\n{failure}");
        }
    }

    [Fact]
    public void ManyThreads_CanCompile()
        => Parallel.For(0, 200, i =>
        {
            Assert.NotNull(ScriptCompiler.Compile($"def f(a):\n    return a * {i}\nprint(f'{{f(2)}}')\n"));
            Assert.Throws<ScriptCompileException>(() => ScriptCompiler.Compile($"x = ({i}"));
        });
}
