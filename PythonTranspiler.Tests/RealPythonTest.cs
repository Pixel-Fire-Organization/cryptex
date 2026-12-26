using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace PythonTranspiler.Tests;

/// <summary>Every scenario must print the same in the real Python, which must be installed. Needs version 3.10 or later.</summary>
public sealed class RealPythonTest
{
    // Adds what the hooks of the tests do.
    private const string RUN = """
                               import sys
                               assert sys.version_info >= (3, 10), "The tests need Python 3.10 or later."
                               class Game:
                                   def Add(a, b): return a + b
                                   def Announce(text): print("announced: " + text)
                               source = open(sys.argv[1], encoding="utf-8").read()
                               exec(compile(source, sys.argv[1], "exec"), {"__name__": "__main__", "Game": Game, "exit": sys.exit})
                               """;

    private static readonly Lazy<string> s_python = new(FindPython);

    public static TheoryData<string> Sources() =>
    [
        .. Directory.EnumerateFiles(Path.Combine(AppContext.BaseDirectory, "Sources", PythonFrontEnd.Name), "*" + PythonFrontEnd.Extension, SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(AppContext.BaseDirectory, path))
    ];

    [Theory]
    [MemberData(nameof(Sources))]
    public void Scenario_GivesTheSameInRealPython(string path)
    {
        var source = Path.Combine(AppContext.BaseDirectory, path);
        var expected = File.ReadLines(ExpectedPath(source))
            .Where(line => line.StartsWith("> ", StringComparison.Ordinal) || line.StartsWith("exit ", StringComparison.Ordinal));

        // Isolated, so that no file or setting of the computer changes the result.
        var (exitCode, output, errors) = Start(s_python.Value, "-I", "-X", "utf8", "-c", RUN, source);

        Assert.Equal("", errors);
        var lines = output.ReplaceLineEndings("\n").Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => "> " + line);
        Assert.Equal(expected, exitCode == 0 ? lines : lines.Append($"exit {exitCode}"));
    }

    private static string ExpectedPath(string source)
    {
        var own = Path.ChangeExtension(source, ".expected");
        return File.Exists(own) ? own : Path.Combine(AppContext.BaseDirectory, "Sources", "Common", Path.GetFileName(own));
    }

    // On Windows, "python3" can be a placeholder that only opens the store.
    private static string FindPython()
    {
        foreach (var name in new[] { "python3", "python" })
            try
            {
                if (Start(name, "--version").Output.StartsWith("Python 3.", StringComparison.Ordinal))
                    return name;
            }
            catch (Win32Exception)
            {
                // There is no such program.
            }

        throw new InvalidOperationException("These tests compare with the real Python, so 'python3' or 'python' must be installed.");
    }

    private static (int ExitCode, string Output, string Errors) Start(string program, params string[] arguments)
    {
        using var process = Process.Start(new ProcessStartInfo(program, arguments)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8
        })!;
        var errors = process.StandardError.ReadToEndAsync();
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return (process.ExitCode, output, errors.Result);
    }
}
