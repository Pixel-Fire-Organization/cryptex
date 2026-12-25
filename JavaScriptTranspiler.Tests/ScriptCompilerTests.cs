using Cryptex;
using Cryptex.Compiler;
using Cryptex.VM.Assembler;
using Cryptex.VM.Execution;
using Cryptex.VM.Execution.Scripts;
using Cryptex.VM.Execution.Scripts.Loaders;
using JavaScriptTranspiler.Compilation;

namespace JavaScriptTranspiler.Tests;

public class ScriptCompilerTests
{
    private static (List<string> Output, int ExitCode) Run(string source)
    {
        var bytes = ScriptLoader.Save(ScriptCompiler.Compile(source));
        var script = ScriptLoader.LoadAndValidate(bytes, out var validation, new ScriptLoadOptions { AllowDebugScripts = true });
        Assert.True(validation.IsValid);

        var result = Run(script!);
        // Printed as text assembly and assembled again, the script must do the same.
        Assert.True(ScriptAssembler.TryAssemble(ScriptDisassembler.Disassemble(script!), out var again, out _));
        var second = Run(again);
        Assert.Equal(result.Output, second.Output);
        Assert.Equal(result.ExitCode, second.ExitCode);
        return result;
    }

    private static (List<string> Output, int ExitCode) Run(Script script)
    {
        var output = new List<string>();
        var executor = new Executor(script) { Console = new ScriptConsole { Output = output.Add } };
        Assert.True(executor.ExecuteScript());
        return (output, (int)executor.GetExitCode());
    }

    [Theory]
    [InlineData("console.log(2 + 3 * 4 - 1);", "13")]
    [InlineData("console.log(17 % 5);", "2")]
    [InlineData("console.log(-7 % 3);", "-1")]
    [InlineData("console.log((6 & 3) | (8 ^ 1));", "11")]
    [InlineData("console.log(~5);", "-6")]
    [InlineData("console.log(5 << 3);", "40")]
    [InlineData("console.log(-7 >> 1);", "-4")]
    [InlineData("let x = 3; let y = 4; console.log(x << y);", "48")]
    [InlineData("let x = 48; let y = 4; console.log(x >> y);", "3")]
    [InlineData("let x = 1; x <<= 5; x >>= 2; console.log(x);", "8")]
    [InlineData("let x = 2; console.log(x << x);", "8")]
    [InlineData("console.log(1 << 40);", "1099511627776")]
    [InlineData("let a = 4; console.log(-a);", "-4")]
    [InlineData("console.log(10.0 / 4);", "2.5")]
    [InlineData("console.log(1 + 2.5);", "3.5")]
    [InlineData("let f = 1.5; f += 1; f++; console.log(f);", "3.5")]
    [InlineData("console.log(100000000000000000000n * 10);", "1000000000000000000000")]
    [InlineData("console.log('it\\'s');", "it's")]
    [InlineData("\"use strict\"; let s = \"hi\"; s = \"bye\"; console.log(s);", "bye")]
    [InlineData("let i = 1; console.log(i + i++);", "2")]
    [InlineData("let i = 1; console.log(i++ + ++i);", "4")]
    [InlineData("let i = 10; i -= 3; i *= 2; console.log(i);", "14")]
    [InlineData("let a = 1; let b = a = 5; console.log(a + b);", "10")]
    public void Expressions(string source, string expected)
    {
        Assert.Equal([expected], Run(source).Output);
    }

    [Theory]
    [InlineData("1 < 2", true)]
    [InlineData("2 <= 1", false)]
    [InlineData("2 > 1", true)]
    [InlineData("1 >= 2", false)]
    [InlineData("1 === 1", true)]
    [InlineData("1 !== 1", false)]
    [InlineData("1.5 < 2", true)]
    [InlineData("!(1 < 2)", false)]
    [InlineData("1 < 2 && 2 < 3", true)]
    [InlineData("1 < 2 && 3 < 2", false)]
    [InlineData("2 < 1 || 1 < 2", true)]
    [InlineData("2 < 1 || 3 < 2", false)]
    [InlineData("!0", true)]
    [InlineData("!!5", true)]
    public void Conditions(string condition, bool expected)
    {
        var source = $"let r = {condition}; if (r) console.log(1); else console.log(0);";
        Assert.Equal([expected ? "1" : "0"], Run(source).Output);
    }

    [Fact]
    public void LoopsWithBreakAndContinue()
    {
        var (output, _) = Run("""
                              let total = 0;
                              for (let i = 0; i < 10; i++) {
                                  if (i === 2) continue;
                                  if (i === 5) break;
                                  let j = 0;
                                  while (true) {
                                      j++;
                                      if (j < 3) continue;
                                      break;
                                  }
                                  total += i * j;
                              }
                              console.log(total);
                              let k = 0;
                              do { k++; if (k < 5) continue; } while (k < 3);
                              console.log(k);
                              """);

        Assert.Equal(["24", "3"], output);
    }

    [Fact]
    public void ElseIfAsLastStatement()
    {
        var (output, _) = Run("let x = 2; if (x == 1) console.log('a'); else if (x == 2) console.log('b'); else {}");
        Assert.Equal(["b"], output);
    }

    [Fact]
    public void BlocksShadowVariables()
    {
        var (output, _) = Run("let x = 1; { let x = 'inner'; console.log(x); } console.log(x);");
        Assert.Equal(["inner", "1"], output);
    }

    [Theory]
    [InlineData("return 3; console.log(1);", 3)]
    [InlineData("return; console.log(1);", 0)]
    public void ReturnEndsTheScript(string source, int exitCode)
    {
        var result = Run(source);
        Assert.Empty(result.Output);
        Assert.Equal(exitCode, result.ExitCode);
    }

    [Fact]
    public void TooManySlotsAreRejectedAtTheStatement()
    {
        const string SOURCE = "let a = 1;\nlet b = 2;"; // One slot for each variable, and one for the values.

        Assert.NotNull(ScriptCompiler.Compile(SOURCE, limits: new ExecutorLimits { HighestSlot = 2 }));
        var error = Assert.Throws<ScriptCompileException>(() =>
            ScriptCompiler.Compile(SOURCE, limits: new ExecutorLimits { HighestSlot = 1 }));
        Assert.Equal((2, 1), (error.Line, error.Column));
    }

    [Fact]
    public void DebugData_NamesVariablesAndPositions()
    {
        var script = ScriptCompiler.Compile("let a = 1;\nwhile (a < 3) {\n  a++;\n}\nlet b = 2;");

        var data = script.Chunks[0].DebugData!;
        Assert.Equal(["a", "b"], data.Variables.Select(v => v.Name));
        // The jump back to the start of the loop belongs to the loop again.
        Assert.Equal([(1, 1), (2, 1), (3, 3), (2, 1), (5, 1)], data.Positions.Select(p => (p.Line, p.Column)));
        Assert.Equal(data.Positions.OrderBy(p => p.Instruction), data.Positions);
    }

    [Theory]
    [InlineData("1+", "1")]
    [InlineData("!", "true")]
    [InlineData("true||", "true")]
    public void VeryLongExpressionsAreRefused(string repeated, string end)
    {
        var source = "let x = " + string.Concat(Enumerable.Repeat(repeated, 200_000)) + end + ";";
        var limits = new ExecutorLimits { HighestSlot = int.MaxValue };

        var error = Assert.ThrowsAny<Exception>(() => ScriptCompiler.Compile(source, limits: limits));
        Assert.Contains("nested too deeply", error.Message);
    }
}
