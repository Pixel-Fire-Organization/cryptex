using Cryptex.Compiler.Tree;
using Cryptex.VM.Execution;
using Cryptex.VM.Execution.Scripts;

namespace Cryptex.Compiler.Tests;

public sealed class ProgramCompilerTest
{
    private static Script Compile(string source, int highestSlot = 100)
        => ProgramCompiler.Compile(StepLanguage.Read(source), new ExecutorLimits { HighestSlot = highestSlot });

    private static (List<string> Output, Executor Executor, bool HasSucceeded) Run(string source)
    {
        List<string> output = [];
        var executor = new Executor(Compile(source), new ExecutorLimits { MaxInstructions = 100_000 })
        {
            Console = new ScriptConsole { Output = output.Add }
        };
        var hasSucceeded = executor.ExecuteScript();
        return (output, executor, hasSucceeded);
    }

    private static string Error(string source) => Assert.Throws<ScriptCompileException>(() => Compile(source)).Message;

    [Fact]
    public void SecondLanguage_Runs()
    {
        var (output, executor, _) = Run("""
                                        set total = 0
                                        set round = 0
                                        repeat 10
                                          set round = + round 1
                                          when = round 6
                                            leave
                                          end
                                          repeat 2
                                            set total = + total round
                                          end
                                        end
                                        show total
                                        show "done"
                                        stop 4
                                        show "never"
                                        """);

        Assert.Equal(["30", "done"], output);
        Assert.Equal(4, executor.GetExitCode());
    }

    [Fact]
    public void KindOfAVariable_CanComeFromALaterLine()
    {
        // In the source, "last" is used before the line that shows its kind, and "copy" even needs two steps.
        var (output, _, _) = Run("""
                                 set first = 1
                                 repeat 3
                                   when = first 0
                                     set copy = last
                                     show * copy 2
                                   end
                                   set last = 1.25
                                   set first = 0
                                 end
                                 """);

        Assert.Equal(["2.50", "2.50"], output);
    }

    [Fact]
    public void VariableWithoutValue_StopsTheScript()
    {
        // The slot must be empty, although the line before it used temporary slots.
        var (output, executor, hasSucceeded) = Run("""
                                                   show + 1 2
                                                   when < 2 1
                                                     set x = 5
                                                   end
                                                   show + x 1
                                                   """);

        Assert.False(hasSucceeded);
        Assert.Equal(["3"], output);
        Assert.Equal(5, executor.LastError!.Source!.Value.Line);
    }

    [Fact]
    public void UnknownKinds_AreRefused()
    {
        Assert.Equal("(1,1): The kind of 'x' is not known, because it never gets a value of a known kind.", Error("show x"));
        Assert.Equal("(1,1): The kind of 'y' is not known, because it never gets a value of a known kind.", Error("set x = y\nset y = x"));
    }

    [Fact]
    public void KindsThatDoNotFit_AreRefused()
    {
        Assert.Equal("(2,1): An Integer variable cannot take a String.", Error("set x = 1\nset x = \"a\""));
        Assert.Equal("(1,1): '+' is not supported between Integer and String.", Error("show + 1 \"a\""));
        // The kind comes from line 3, but the mistake is in line 2.
        Assert.Equal("(2,1): '*' is not supported between String and Integer.", Error("repeat 2\nshow * x 2\nset x = \"a\"\nend"));
    }

    [Fact]
    public void IntegerConstant_BecomesAFloatWhereOneIsNeeded()
    {
        Assert.Equal(["2.5", "3", "1"], Run("set x = 0.5\nshow + x 2\nset x = 3\nshow x\nwhen < 0.5 1\nshow 1\nend").Output);
        Assert.Equal("(2,1): '+' is not supported between Float and Integer.", Error("set i = 1\nshow + 0.5 i"));
    }

    [Fact]
    public void TemporarySlots_AreUsedAgain()
    {
        // Two temporary slots and one variable, however long the script is.
        var source = "set x = 1\n" + string.Concat(Enumerable.Repeat("set x = + x 1\n", 500));

        var executor = new Executor(Compile(source, highestSlot: 2));

        Assert.True(executor.ExecuteScript());
        Assert.Throws<ScriptCompileException>(() => Compile(source, highestSlot: 1));
        var variable = Assert.Single(Compile(source).Chunks[0].DebugData!.Variables);
        Assert.Equal("x", variable.Name);
        Assert.Equal(VMValue.FromInteger(501), executor.GetValueInMemory(variable.Number));
    }

    [Fact]
    public void VariableThatIsNotInTheSource_HasNoName()
        => Assert.Equal(["a"], Compile("repeat 2\nset a = 1\nend").Chunks[0].DebugData!.Variables.Select(v => v.Name));

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 0)]
    public void Loop_ChecksItsConditionBeforeOrAfterTheRound(bool checksFirst, int rounds)
    {
        var place = new CodeLocation(1, 1);
        var count = new Variable("count");
        Expression Zero() => new Constant(place, VMValue.FromInteger(0), ValueKind.Integer);
        var program = new Program("loop",
        [
            new Function("main")
            {
                Body =
                [
                new Evaluate(place, new Assignment(place, count, Zero())),
                new Loop(place, new Comparison(place, ComparisonOperator.NotEqual, "!=", Zero(), Zero()),
                    new Block(place, [new Evaluate(place, new Step(place, count, true, true, "++")), new Continue(place)]), ChecksFirst: checksFirst),
                new Print(place, new VariableValue(place, count))
                ]
            }
        ]);

        List<string> output = [];
        var executor = new Executor(ProgramCompiler.Compile(program)) { Console = new ScriptConsole { Output = output.Add } };

        Assert.True(executor.ExecuteScript());
        Assert.Equal([rounds.ToString()], output);
    }

    [Fact]
    public void VeryDeepTree_IsRefused()
    {
        var place = new CodeLocation(1, 1);
        Expression value = new Constant(place, VMValue.FromInteger(1), ValueKind.Integer);
        for (var i = 0; i < 200_000; i++)
            value = new Unary(place, UnaryOperator.Negate, "-", value);

        var error = Assert.Throws<ScriptCompileException>(() => ProgramCompiler.Compile(new Program("deep", [new Function("main") { Body = [new Print(place, value)] }])));
        Assert.Equal("(1,1): The code is nested too deeply.", error.Message);
    }
}
