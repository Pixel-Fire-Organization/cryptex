namespace Cryptex.TranspilerTesting;

/// <summary>What a scenario does, read from an <c>.expected</c> file.</summary>
public sealed record ExpectedResult(IReadOnlyList<string> Output, int ExitCode, IReadOnlyDictionary<string, string> Variables)
{
    private const string OUTPUT = "> ";
    private const string EXIT = "exit ";
    private const string VARIABLE = "variable ";

    public static ExpectedResult Parse(string text)
    {
        List<string> output = [];
        Dictionary<string, string> variables = [];
        var exitCode = 0;
        foreach (var line in text.ReplaceLineEndings("\n").Split('\n'))
            if (line.StartsWith(OUTPUT, StringComparison.Ordinal))
                output.Add(line[OUTPUT.Length..]);
            else if (line.StartsWith(EXIT, StringComparison.Ordinal))
                exitCode = int.Parse(line[EXIT.Length..]);
            else if (line.StartsWith(VARIABLE, StringComparison.Ordinal) && line.Split(" = ", 2) is [var name, var value])
                variables.Add(name[VARIABLE.Length..], value);
            else if (line.Length > 0 && line[0] != '#')
                throw new FormatException($"'{line}' is not a line of an expected result.");

        return new ExpectedResult(output, exitCode, variables);
    }
}
