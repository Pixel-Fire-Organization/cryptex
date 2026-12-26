namespace JavaScriptTranspiler.Tests;

/// <summary>Not parallel, because the console belongs to the whole process.</summary>
[CollectionDefinition(nameof(ProgramTests), DisableParallelization = true)]
[Collection(nameof(ProgramTests))]
public sealed class ProgramTests : IDisposable
{
    private readonly string m_path = Path.GetTempFileName();
    private readonly TextWriter m_error = Console.Error;

    public void Dispose()
    {
        Console.SetError(m_error);
        File.Delete(m_path);
    }

    private static (int ExitCode, string[] Errors) Run(params string[] args)
    {
        var errors = new StringWriter();
        Console.SetError(errors);
        var exitCode = Program.Main(args);
        return (exitCode, errors.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries));
    }

    private (int ExitCode, string[] Errors) RunSource(string source)
    {
        File.WriteAllText(m_path, source);
        return Run(m_path);
    }

    [Theory]
    [InlineData("let a = 1;", 0)]
    [InlineData("return 7;", 7)]
    [InlineData("return 2147483647;", int.MaxValue)]
    public void ScriptResult_IsTheExitCode(string source, int expected)
    {
        var (exitCode, errors) = RunSource(source);

        Assert.Equal(expected, exitCode);
        Assert.Empty(errors);
    }

    [Fact]
    public void Output_GoesToTheConsole()
    {
        var original = Console.Out;
        var output = new StringWriter();
        Console.SetOut(output);
        try
        {
            Assert.Equal(0, RunSource("console.log(1.50); console.log('text');").ExitCode);
        }
        finally
        {
            Console.SetOut(original);
        }

        Assert.Equal($"1.50{Environment.NewLine}text{Environment.NewLine}", output.ToString());
    }

    [Theory]
    [InlineData("return 2147483648;")]
    [InlineData("return 99999999999999999999999999;")]
    public void ResultAbove32Bits_IsAnError(string source)
    {
        var (exitCode, errors) = RunSource(source);

        Assert.Equal(Program.RESULT_OUT_OF_RANGE, exitCode);
        Assert.Contains("does not fit", Assert.Single(errors));
    }

    [Theory]
    [InlineData("let a = 1;\n  a?.b;", "(2,3): ")]
    [InlineData("let a = 1;\nvar b = ;", "(2,9): ")]
    public void CompileError_IsOneLineWithFileAndPosition(string source, string position)
    {
        var (exitCode, errors) = RunSource(source);

        Assert.Equal(Program.COMPILE_ERROR, exitCode);
        Assert.StartsWith(m_path + position, Assert.Single(errors));
    }

    [Fact]
    public void RuntimeError_IsOneLine()
    {
        var (exitCode, errors) = RunSource("let zero = 0;\n  console.log(1 % zero);");

        Assert.Equal(Program.RUNTIME_ERROR, exitCode);
        Assert.Equal(m_path + "(2,3): Division by zero attempted.", Assert.Single(errors));
    }

    [Fact]
    public void UnreadableFile_IsOneLine()
    {
        foreach (var path in new[] { m_path + ".missing", Path.GetTempPath(), "" })
        {
            var (exitCode, errors) = Run(path);

            Assert.Equal(Program.UNREADABLE_FILE, exitCode);
            Assert.Single(errors);
        }
    }

    [Fact]
    public void WrongArguments_ShowTheUsage()
    {
        foreach (var args in new string[][] { [], ["a.js", "b.js"] })
        {
            var (exitCode, errors) = Run(args);

            Assert.Equal(Program.WRONG_ARGUMENTS, exitCode);
            Assert.StartsWith("Usage: ", Assert.Single(errors));
        }
    }
}
