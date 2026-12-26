using System.Security.Cryptography;

namespace Cryptex.Cli.Tests;

public sealed class CommandTest : Tool
{
    private const string SOURCE = ".chunk main\n    load $0, \"done é\"\n    load $1, 5\n    print $1\n    exit 7\n    ret\n";

    private void WriteKeys(string name, ECCurve? curve = null)
    {
        using var key = ECDsa.Create(curve ?? ECCurve.NamedCurves.nistP256);
        Write(name + ".pem", key.ExportPkcs8PrivateKeyPem());
        Write(name + ".pub", key.ExportSubjectPublicKeyInfoPem());
    }

    private void Succeeds(params string[] arguments)
    {
        var result = Run(arguments);
        Assert.Empty(result.Errors);
        Assert.Equal((ExitCodes.SUCCESS, ""), (result.ExitCode, result.Output));
    }

    private void Prints(string output, int exitCode, params string[] arguments)
    {
        var result = Run(arguments);
        Assert.Empty(result.Errors);
        Assert.Equal((exitCode, output), (result.ExitCode, result.Output));
    }

    [Fact]
    public void Assembly_IsCompiledCheckedRunAndInspected()
    {
        Write("a.casm", SOURCE);

        Succeeds("compile", "a.casm");
        Prints("a.crx: No errors.\n", 0, "check", "a.crx");
        Prints("5\n", 7, "run", "a.crx");
        Prints(SOURCE, 0, "inspect", "a.crx");

        Succeeds("inspect", "a.crx", "-o", "b.casm");
        Prints("5\n", 7, "run", "b.casm");
    }

    [Fact]
    public void JavaScript_IsCompiledAndRun()
    {
        Write("a.js", "for (let i = 0; i < 3; i++) console.log(i);\nreturn 9;");

        Succeeds("compile", "a.js", "-o", "other.crx");
        Assert.False(File.Exists(PathOf("a.crx")));
        Prints("0\n1\n2\n", 9, "run", "other.crx");
        Prints("0\n1\n2\n", 9, "run", "a.js");
        Prints("a.js: No errors.\n", 0, "check", "a.js");

        Write("a.cs", "for (int i = 0; i < 2; i++) Console.WriteLine(i);\nreturn 8;");
        Prints("0\n1\n", 8, "run", "a.cs");
        Write("a.lua", "for i = 1, 2 do print(i / 2) end\nos.exit(3)");
        Prints("0.5\n1.0\n", 3, "run", "a.lua");
        Write("b.lua", "local x = 1\nx = true");
        AssertFails(ExitCodes.REFUSED, "b.lua(2,1): An Integer variable cannot take a Boolean.", "check", "b.lua");
        Write("b.cs", "int x = 1;\nx = true;");
        AssertFails(ExitCodes.REFUSED, "b.cs(2,5): 'bool' cannot be converted to 'int'.", "check", "b.cs");
    }

    [Fact]
    public void Python_IsCompiled()
    {
        Write("a.py", "import sys\nfor i in range(1, 3):\n    print(f\"{i / 2}\")\nsys.exit(3)");
        Prints("0.5\n1.0\n", 3, "run", "a.py");
        Write("b.py", "x = 1\nx = \"a\"");
        AssertFails(ExitCodes.REFUSED, "b.py(2,1): An Integer variable cannot take a String.", "check", "b.py");
    }

    [Fact]
    public void Release_NeedsTheKeyOfItsPublisher()
    {
        Write("a.casm", SOURCE.Replace("main", "secret_name").Insert(0, ".entry secret_name\n"));
        WriteKeys("mine");
        WriteKeys("other");

        Succeeds("compile", "a.casm", "--release", "--key", "mine.pem");
        Assert.DoesNotContain("secret_name", File.ReadAllText(PathOf("a.crx")));

        Prints("5\n", 7, "run", "a.crx", "--public-key", "mine.pub");
        Prints("5\n", 7, "run", "a.crx", "--public-key", "other.pub", "--public-key=mine.pub");
        AssertFails(ExitCodes.REFUSED, "a.crx: This is a release script. Give the key of its publisher with --public-key.", "run", "a.crx");
        AssertFails(ExitCodes.REFUSED, "a.crx: A release script cannot be inspected.", "inspect", "a.crx", "--public-key", "mine.pub");

        var result = Run("check", "a.crx", "--public-key", "other.pub");
        Assert.Equal(ExitCodes.REFUSED, result.ExitCode);
        Assert.Single(result.Errors);
    }

    [Fact]
    public void DebugScript_IsRefusedIfAKeyIsGiven()
    {
        Write("a.casm", SOURCE);
        WriteKeys("mine");
        Succeeds("compile", "a.casm");

        foreach (var command in new[] { "run", "check" })
        {
            var result = Run(command, "a.crx", "--public-key", "mine.pub");
            Assert.Equal((ExitCodes.REFUSED, ""), (result.ExitCode, result.Output));
            Assert.Single(result.Errors);
        }
    }

    [Fact]
    public void UnusableKeys_AreRefused()
    {
        Write("a.casm", SOURCE);
        WriteKeys("mine");
        WriteKeys("large", ECCurve.NamedCurves.nistP384);

        AssertFails(ExitCodes.FILE_ERROR, "mine.pub: This is not an unencrypted ECDSA private key in the PEM format.", "compile", "a.casm", "--release", "--key", "mine.pub");
        AssertFails(ExitCodes.FILE_ERROR, "a.casm: This is not an unencrypted ECDSA private key in the PEM format.", "compile", "a.casm", "--release", "--key", "a.casm");
        AssertFails(ExitCodes.FILE_ERROR, "large.pem: The key is not on the curve P-256.", "compile", "a.casm", "--release", "--key", "large.pem");
        Assert.False(File.Exists(PathOf("a.crx")));

        Succeeds("compile", "a.casm");
        AssertFails(ExitCodes.FILE_ERROR, "large.pub: This is not an ECDSA P-256 key in the PEM format.", "run", "a.crx", "--public-key", "large.pub");
    }

    [Fact]
    public void SourceWithErrors_WritesNothing()
    {
        Write("a.casm", ".chunk main\nfoo\n  jmp x\nret");
        Write("a.crx", "old");

        var result = Run("compile", "a.casm");

        Assert.Equal((ExitCodes.REFUSED, ""), (result.ExitCode, result.Output));
        Assert.Equal(["a.casm(2,1): There is no instruction 'foo'.", "a.casm(3,7): There is no label 'x' in this chunk."], result.Errors);
        Assert.Equal("old", File.ReadAllText(PathOf("a.crx")));
    }

    [Theory]
    [InlineData("let a = ;", "a.js(1,9): ")]
    [InlineData("let a = 1;\n a?.b;", "a.js(2,2): ")]
    public void JavaScriptErrors_HaveAPosition(string source, string start)
    {
        Write("a.js", source);

        foreach (var command in new[] { "compile", "check", "run" })
        {
            var result = Run(command, "a.js");
            Assert.Equal(ExitCodes.REFUSED, result.ExitCode);
            Assert.StartsWith(start, Assert.Single(result.Errors));
        }
    }

    [Fact]
    public void Output_NeverReplacesTheInput()
    {
        Write("a.casm", SOURCE);

        AssertFails(ExitCodes.WRONG_ARGUMENTS, "a.casm: The output would replace the input.", "compile", "a.casm", "-o", "a.casm");
        Assert.Equal(SOURCE, File.ReadAllText(PathOf("a.casm")));
    }

    [Fact]
    public void Run_ReadsTheInput()
    {
        Write("a.casm", ".chunk main\nreadline $0\nprint $0\nret");

        Assert.Equal("hello\n", RunWithInput("hello\nrest", "run", "a.casm").Output);
    }

    [Fact]
    public void Run_OffersNoHooks()
    {
        Write("a.casm", ".hook Player::Heal(int) -> int\n.chunk main\nload $0, 1\nprint $0\nret");

        AssertFails(ExitCodes.REFUSED, "a.casm: The script needs the hook Player::Heal(int) -> int, which only an application can offer.", "run", "a.casm");
        Prints("a.casm: No errors.\n", 0, "check", "a.casm");
    }

    [Fact]
    public void RuntimeError_NamesThePlace()
    {
        Write("a.casm", ".chunk main\nload $0, 1\nload $1, 0\n  div $0, $1\nret");
        WriteKeys("mine");

        var result = Run("run", "a.casm");
        Assert.Equal(ExitCodes.RUNTIME_ERROR, result.ExitCode);
        Assert.StartsWith("a.casm(4,3): 20", Assert.Single(result.Errors));

        // A release script has no positions.
        Succeeds("compile", "a.casm", "--release", "--key", "mine.pem");
        result = Run("run", "a.crx", "--public-key", "mine.pub");
        Assert.Equal(ExitCodes.RUNTIME_ERROR, result.ExitCode);
        Assert.EndsWith("In chunk 0 at instruction 2.", Assert.Single(result.Errors));
    }

    [Fact]
    public void ResultAbove32Bits_IsAnError()
    {
        Write("a.js", "return 2147483648;");

        AssertFails(ExitCodes.RESULT_OUT_OF_RANGE, "a.js: The script returned 2147483648, which does not fit in an exit code of 32 bits.", "run", "a.js");
    }

    [Fact]
    public void Limits_StopTheScript()
    {
        Write("a.casm", ".chunk main\nagain: jmp again\nret");
        Write("limits.txt", "# For tests\n\n MaxInstructions = 10\nMaxWaitTime=0.5\r\n");

        foreach (var options in new string[][] { ["-p:MaxInstructions=10"], ["-p", "maxinstructions=10"], ["--limits", "limits.txt"] })
        {
            var result = Run(["run", "a.casm", .. options]);
            Assert.Equal(ExitCodes.RUNTIME_ERROR, result.ExitCode);
            Assert.StartsWith("a.casm(2,8): ", Assert.Single(result.Errors));
        }
    }

    [Fact]
    public void LimitOfTheCommandLine_WinsOverTheFile()
    {
        Write("a.casm", SOURCE);
        Write("limits.txt", "MaxInstructions=1");

        Assert.Equal(ExitCodes.RUNTIME_ERROR, Run("run", "a.casm", "--limits", "limits.txt").ExitCode);
        Prints("5\n", 7, "run", "a.casm", "-p:MaxInstructions=100", "--limits", "limits.txt");
    }

    [Fact]
    public void Limits_ApplyToTheFile()
    {
        Write("a.casm", SOURCE);
        Succeeds("compile", "a.casm");

        Assert.Equal(ExitCodes.REFUSED, Run("check", "a.crx", "-p:MaxFileSize=5").ExitCode);
        Assert.Equal(ExitCodes.REFUSED, Run("inspect", "a.crx", "-p:MaxFileSize=5").ExitCode);
        Assert.Equal(ExitCodes.REFUSED, Run("check", "a.casm", "-p:HighestSlot=0").ExitCode);
    }

    [Fact]
    public void WrongLimits_AreRefused()
    {
        Write("a.casm", SOURCE);
        Write("limits.txt", "MaxMemory=5\nMaxMemory=x\nabc");

        var result = Run("run", "a.casm", "-p:MaxMemory=-1", "-p:Foo", "-p:MaxWaitTime=9999999999999999");
        Assert.Equal(ExitCodes.WRONG_ARGUMENTS, result.ExitCode);
        Assert.Equal(
        [
            "'-1' is not a possible value of MaxMemory.", "'Foo' does not have the form Name=value.",
            "'9999999999999999' is not a possible value of MaxWaitTime.", "Run 'cryptex --help' for all commands and options."
        ], result.Errors);

        result = Run("run", "a.casm", "--limits", "limits.txt");
        Assert.Equal(ExitCodes.WRONG_ARGUMENTS, result.ExitCode);
        Assert.Equal(["limits.txt(2,1): 'x' is not a possible value of MaxMemory.", "limits.txt(3,1): 'abc' does not have the form Name=value."], result.Errors);
    }

    [Fact]
    public void Log_GetsTheErrorsOfAllRuns()
    {
        Write("a.casm", ".chunk main\nfoo\nret");

        var first = Run("run", "a.casm", "--log", "errors.log");
        var second = Run("run", "missing.casm", "--log", "errors.log");

        string[] expected = [.. first.Errors, .. second.Errors];
        Assert.Equal(expected, File.ReadAllLines(PathOf("errors.log")));
        Assert.Equal(ExitCodes.FILE_ERROR, Run("run", "a.casm", "--log", "missing/errors.log").ExitCode);
    }

    [Theory]
    [InlineData("missing.crx")]
    [InlineData("missing.casm")]
    [InlineData("missing.js")]
    [InlineData(".")]
    public void MissingFile_IsAnError(string file)
    {
        foreach (var command in new[] { "check", "run" })
        {
            var result = Run(command, file);
            Assert.Equal(ExitCodes.FILE_ERROR, result.ExitCode);
            Assert.StartsWith(file + ": ", Assert.Single(result.Errors));
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("CRXB")]
    [InlineData("This is no script.")]
    public void DamagedFile_IsRefused(string content)
    {
        Write("a.crx", content);

        foreach (var command in new[] { "check", "run", "inspect" })
        {
            var result = Run(command, "a.crx");
            Assert.Equal((ExitCodes.REFUSED, ""), (result.ExitCode, result.Output));
            Assert.StartsWith("a.crx: ", Assert.Single(result.Errors));
        }
    }

    [Theory]
    [InlineData("There is no command 'foo'.", "foo")]
    [InlineData("The file is missing.", "run")]
    [InlineData("There is no option --foo.", "run", "a.casm", "--foo")]
    [InlineData("-o is not an option of run.", "run", "a.casm", "-o", "b")]
    [InlineData("--log needs a value.", "run", "a.casm", "--log")]
    [InlineData("--release has no value.", "compile", "a.casm", "--release=1")]
    [InlineData("--release and --key belong together.", "compile", "a.casm", "--release")]
    [InlineData("--release and --key belong together.", "compile", "a.casm", "--key", "a.pem")]
    [InlineData("'b.casm' is not expected. Only one file can be given.", "run", "a.casm", "b.casm")]
    [InlineData("There is no limit 'Foo'. The limits are HighestSlot, MaxFileSize, MaxMemory, MaxIntegerSize, MaxCallDepth, MaxCallArguments, MaxInstructions, MaxWaitTime.", "run", "a.casm", "-p:Foo=1")]
    public void WrongArguments_AreExplained(string error, params string[] arguments)
    {
        var result = Run(arguments);

        Assert.Equal((ExitCodes.WRONG_ARGUMENTS, ""), (result.ExitCode, result.Output));
        Assert.Equal([error, "Run 'cryptex --help' for all commands and options."], result.Errors);
    }

    [Fact]
    public void Compile_NeedsASourceFile()
        => AssertFails(ExitCodes.WRONG_ARGUMENTS, "a.txt: This is not a source file. The extension must be .casm or .cs or .js or .lua or .py.", "compile", "a.txt");

    [Fact]
    public void Help_IsPrinted()
    {
        var help = Run("--help");
        Assert.StartsWith("Usage: cryptex <command>", help.Output);
        Assert.Equal(ExitCodes.SUCCESS, help.ExitCode);

        var nothing = Run();
        Assert.StartsWith("Usage: cryptex <command>", nothing.Errors[0]);
        Assert.Equal(ExitCodes.WRONG_ARGUMENTS, nothing.ExitCode);

        Prints($"VM version {Cryptex.VM.Execution.Executor.VM_VERSION}\n", 0, "--version");
    }
}
