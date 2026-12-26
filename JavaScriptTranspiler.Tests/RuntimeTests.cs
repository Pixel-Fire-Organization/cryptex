using Cryptex;
using Cryptex.VM.Execution;
using Cryptex.VM.Hooks;
using JavaScriptTranspiler.Compilation;

namespace JavaScriptTranspiler.Tests;

/// <summary>What the shared scenarios cannot show: failures, and arrays that go to the application.</summary>
public sealed class RuntimeTests
{
    private sealed class DoubleHook() : Hook<VMValue[], VMValue[]>("Test::Double")
    {
        internal int Received { get; private set; }

        protected override VMValue[] Execute(VMValue[] argument1, CancellationToken cancellationToken)
        {
            Received = argument1.Length;
            return [.. argument1, .. argument1];
        }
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
    [InlineData("a[2]")]
    [InlineData("a[-1]")]
    [InlineData("a[2] = 5")]
    [InlineData("a[2]++")]
    [InlineData("empty.pop()")]
    public void WrongIndex_StopsAtItsPlace(string expression)
    {
        // The array has room for more elements after "push", which must not be visible.
        var (executor, _, hasSucceeded) = Run($"let a = [1];\na.push(2);\nlet empty = [1];\nempty.pop();\n  {expression};");

        Assert.False(hasSucceeded);
        Assert.Equal(ErrorCodes.VM2030_ArrayIndexOutOfRange, executor.LastError!.Code);
        Assert.Equal((5, 3), (executor.LastError.Source!.Value.Line, executor.LastError.Source.Value.Column));
    }

    [Theory]
    [InlineData("s[3]")]
    [InlineData("s[-1]")]
    [InlineData("s.charCodeAt(3)")]
    public void WrongCharacter_StopsAtItsPlace(string expression)
    {
        var (executor, _, hasSucceeded) = Run($"let s = 'abc';\n{expression};");

        Assert.False(hasSucceeded);
        Assert.Equal(ErrorCodes.VM2031_StringPositionOutOfRange, executor.LastError!.Code);
        Assert.Equal(2, executor.LastError.Source!.Value.Line);
    }

    [Fact]
    public void Arrays_GoToTheApplicationAndBack()
    {
        var hook = new DoubleHook();

        var (_, output, hasSucceeded) = Run("""
                                            // hook Test::Double(array) -> array
                                            let a = [1];
                                            a.push(2);
                                            let b = Test.Double(a);
                                            b.push(9);
                                            let text = "";
                                            for (const n of b) text += n + 1 + " ";
                                            console.log(text);
                                            console.log(a.length);
                                            """, hook);

        Assert.True(hasSucceeded);
        // Not the room that "push" made.
        Assert.Equal(2, hook.Received);
        Assert.Equal(["2 3 2 3 10 ", "2"], output);
    }

    [Fact]
    public void CommentThatIsNoDeclaration_IsIgnored()
        => Assert.Empty(ScriptCompiler.Compile("// hook this up later\n/* hook A::B() */ let a = 1;").Hooks);

    [Fact]
    public void EndlessRecursion_IsStopped()
    {
        var (executor, _, hasSucceeded) = Run("function f(n) { if (n < 0) return 0; return f(n + 1); }\nf(0);");

        Assert.False(hasSucceeded);
        Assert.Equal(ErrorCodes.VM2027_CallDepthExceeded, executor.LastError!.Code);
    }

    [Fact]
    public void KindThatIsOnlyKnownAfterManyFunctions_IsFound()
    {
        // Each walk over the program finds the result of one more function.
        var source = "console.log(f0());\n" + string.Concat(Enumerable.Range(0, 1_000).Select(i => $"function f{i}() {{ return f{i + 1}(); }}\n"))
                                             + "function f1000() { return 5; }";

        Assert.NotNull(ScriptCompiler.Compile(source));
    }

    [Fact]
    public void ListsThatAreNestedVeryDeeply_AreHandled()
    {
        var source = "let a0 = [1];\nlet b0 = [1];\n" + string.Concat(Enumerable.Range(0, 5_000).Select(i => $"let a{i + 1} = [a{i}];\nlet b{i + 1} = [b{i}];\n"))
                                                    + "a5000 = b5000;";

        Assert.NotNull(ScriptCompiler.Compile(source));
    }
}
