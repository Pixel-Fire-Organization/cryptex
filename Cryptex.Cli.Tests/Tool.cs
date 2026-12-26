using System.Diagnostics;
using System.Text;

namespace Cryptex.Cli.Tests;

internal sealed record ToolResult(int ExitCode, string Output, string[] Errors);

/// <summary>Starts the tool as a process, in its own empty folder.</summary>
public abstract class Tool : IDisposable
{
    // CI sets this to test the native program as well.
    private static readonly string? s_nativeProgram = Environment.GetEnvironmentVariable("CRYPTEX_PROGRAM");

    private readonly DirectoryInfo m_folder = Directory.CreateTempSubdirectory("cryptex");

    public void Dispose()
    {
        m_folder.Delete(true);
        GC.SuppressFinalize(this);
    }

    private protected string PathOf(string name) => Path.Combine(m_folder.FullName, name);

    private protected void Write(string name, string text) => File.WriteAllText(PathOf(name), text);

    private protected ToolResult Run(params string[] arguments) => RunWithInput("", arguments);

    private protected ToolResult RunWithInput(string input, params string[] arguments)
    {
        var start = new ProcessStartInfo(s_nativeProgram ?? "dotnet")
        {
            WorkingDirectory = m_folder.FullName,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8
        };
        if (s_nativeProgram is null)
            start.ArgumentList.Add(typeof(ExitCodes).Assembly.Location);
        foreach (var argument in arguments)
            start.ArgumentList.Add(argument);

        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var errors = process.StandardError.ReadToEndAsync();
        process.StandardInput.Write(input);
        process.StandardInput.Close();
        if (!process.WaitForExit(TimeSpan.FromMinutes(1)))
        {
            process.Kill();
            Assert.Fail("The tool did not end.");
        }

        var lines = errors.Result.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        Assert.DoesNotContain(lines, line => line.StartsWith("   at ") || line.Contains("Unhandled exception"));
        return new ToolResult(process.ExitCode, output.Result.ReplaceLineEndings("\n"), lines);
    }

    private protected void AssertFails(int exitCode, string error, params string[] arguments)
    {
        var result = Run(arguments);
        Assert.Equal(error, Assert.Single(result.Errors));
        Assert.Equal((exitCode, ""), (result.ExitCode, result.Output));
    }
}
