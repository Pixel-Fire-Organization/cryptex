using Cryptex.VM.Execution;

namespace Cryptex.Cli;

/// <summary>The command line after reading.</summary>
internal sealed class Arguments
{
    private static readonly string[] s_commonOptions = ["-p", "--limits", "--log"];

    private static readonly Dictionary<string, string[]> s_optionsOfCommands = new()
    {
        ["compile"] = ["-o", "--release", "--key"],
        ["check"] = ["--public-key"],
        ["run"] = ["--public-key"],
        ["inspect"] = ["-o", "--public-key"]
    };

    internal static string Usage { get; } = $"""
        Usage: cryptex <command> <file> [options]

        Commands:
          compile   Turn a source file (.casm, .cs, .js, .lua, .py) into a script file (.crx).
          check     Check a script or source file, and run nothing.
          run       Check and run a script or source file. Returns the exit code of the script.
          inspect   Print a debug script as text assembly.

        Options of compile:
          -o <file>             The script file. By default the source file with the extension .crx.
          --release             Leave out all names and sign the script. Needs --key.
          --key <file>          The private key, ECDSA P-256 in a PEM file.

        Options of check, run and inspect:
          --public-key <file>   A key that may have signed the script. Can be given several times.
                                check and run then refuse debug scripts, because anyone can make one.
          -o <file>             Only inspect: write to a file and not to the console.

        Options of all commands:
          -p:<Name>=<value>     Set a limit, for example -p:MaxInstructions=1000000.
          --limits <file>       Read limits from a file, one Name=value on each line. -p wins over it.
          --log <file>          Also append all errors to a file, except wrong arguments.

        Limits: {string.Join(", ", LimitSettings.Names.Take(4))},
                {string.Join(", ", LimitSettings.Names.Skip(4))} (in seconds).

        Exit codes of the tool: 0 success, 1 wrong arguments, 2 a file cannot be read or written,
        3 the source or script was refused, 4 the script failed, 5 its exit code is too large.
        """;

    internal string Command { get; private init; } = "";

    internal string File { get; private set; } = "";

    internal string? Output { get; private set; }

    internal bool IsRelease { get; private set; }

    internal string? PrivateKey { get; private set; }

    internal List<string> PublicKeys { get; } = [];

    internal string? Log { get; private set; }

    private string? LimitsFile { get; set; }

    private List<string> Limits { get; } = [];

    /// <exception cref="ToolException">The arguments cannot be used.</exception>
    internal static Arguments Read(string[] args)
    {
        var command = args[0];
        if (!s_optionsOfCommands.TryGetValue(command, out var options))
            throw Wrong($"There is no command '{command}'.");

        var arguments = new Arguments { Command = command };
        for (var i = 1; i < args.Length; i++)
            // Only the first problem, because the value of an unknown option would be another one.
            if (arguments.ReadArgument(args, ref i, options) is { } problem)
                throw Wrong(problem);

        if (arguments.File.Length == 0)
            throw Wrong("The file is missing.");
        if (arguments.IsRelease != (arguments.PrivateKey is not null))
            throw Wrong("--release and --key belong together.");
        return arguments;
    }

    /// <summary>The limits of the file and then those of the command line.</summary>
    internal ExecutorLimits ReadLimits()
    {
        var limits = LimitsFile is null ? ExecutorLimits.Default : LimitSettings.Load(ExecutorLimits.Default, LimitsFile);
        List<string> problems = [];
        foreach (var setting in Limits)
        {
            limits = LimitSettings.Apply(limits, setting, out var problem);
            if (problem is not null)
                problems.Add(problem);
        }

        return problems.Count == 0 ? limits : throw Wrong([.. problems]);
    }

    private string? ReadArgument(string[] args, ref int index, string[] options)
    {
        var argument = args[index];
        if (argument is not ['-', _, ..])
        {
            if (File.Length > 0 || argument.Length == 0)
                return $"'{argument}' is not expected. Only one file can be given.";

            File = argument;
            return null;
        }

        if (argument.StartsWith("-p:", StringComparison.Ordinal))
        {
            Limits.Add(argument[3..]);
            return null;
        }

        var separator = argument.StartsWith("--", StringComparison.Ordinal) ? argument.IndexOf('=') : -1;
        var name = separator < 0 ? argument : argument[..separator];
        if (!options.Contains(name) && !s_commonOptions.Contains(name))
            return s_optionsOfCommands.Values.Any(other => other.Contains(name))
                ? $"{name} is not an option of {Command}."
                : $"There is no option {name}.";

        if (name == "--release")
        {
            IsRelease = true;
            return separator < 0 ? null : "--release has no value.";
        }

        var value = separator >= 0 ? argument[(separator + 1)..] : ++index < args.Length ? args[index] : "";
        if (value.Length == 0)
            return $"{name} needs a value.";

        switch (name)
        {
            case "-o":
                Output = value;
                break;
            case "-p":
                Limits.Add(value);
                break;
            case "--key":
                PrivateKey = value;
                break;
            case "--public-key":
                PublicKeys.Add(value);
                break;
            case "--limits":
                LimitsFile = value;
                break;
            case "--log":
                Log = value;
                break;
        }

        return null;
    }

    private static ToolException Wrong(params string[] problems)
        => new(ExitCodes.WRONG_ARGUMENTS, [.. problems, "Run 'cryptex --help' for all commands and options."]);
}
