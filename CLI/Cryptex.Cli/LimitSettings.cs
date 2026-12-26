using System.Globalization;
using Cryptex.VM.Execution;

namespace Cryptex.Cli;

/// <summary>Changes limits by name. The names are those of <see cref="ExecutorLimits" />, in any case.</summary>
internal static class LimitSettings
{
    private static readonly Dictionary<string, Func<ExecutorLimits, string, ExecutorLimits>> s_settings =
        new(StringComparer.OrdinalIgnoreCase)
        {
            [nameof(ExecutorLimits.HighestSlot)] = (limits, value) => limits with { HighestSlot = Integer(value) },
            [nameof(ExecutorLimits.MaxFileSize)] = (limits, value) => limits with { MaxFileSize = Long(value) },
            [nameof(ExecutorLimits.MaxMemory)] = (limits, value) => limits with { MaxMemory = Long(value) },
            [nameof(ExecutorLimits.MaxIntegerSize)] = (limits, value) => limits with { MaxIntegerSize = Integer(value) },
            [nameof(ExecutorLimits.MaxCallDepth)] = (limits, value) => limits with { MaxCallDepth = Integer(value) },
            [nameof(ExecutorLimits.MaxCallArguments)] = (limits, value) => limits with { MaxCallArguments = Integer(value) },
            [nameof(ExecutorLimits.MaxInstructions)] = (limits, value) => limits with { MaxInstructions = Long(value) },
            [nameof(ExecutorLimits.MaxWaitTime)] = (limits, value) => limits with { MaxWaitTime = Seconds(value) }
        };

    internal static IEnumerable<string> Names => s_settings.Keys;

    /// <param name="limits">The limits so far.</param>
    /// <param name="setting"><c>Name=value</c>.</param>
    /// <param name="problem">Why the setting cannot be used.</param>
    internal static ExecutorLimits Apply(ExecutorLimits limits, string setting, out string? problem)
    {
        problem = null;
        var separator = setting.IndexOf('=');
        if (separator < 0)
        {
            problem = $"'{setting}' does not have the form Name=value.";
            return limits;
        }

        var name = setting[..separator].Trim();
        var value = setting[(separator + 1)..].Trim();
        if (!s_settings.TryGetValue(name, out var apply))
        {
            problem = $"There is no limit '{name}'. The limits are {string.Join(", ", Names)}.";
            return limits;
        }

        try
        {
            return apply(limits, value);
        }
        catch (Exception ex) when (ex is FormatException or OverflowException or ArgumentOutOfRangeException)
        {
            problem = $"'{value}' is not a possible value of {name}.";
            return limits;
        }
    }

    /// <summary>Reads a file with one setting per line. Empty lines and lines that start with # are skipped.</summary>
    internal static ExecutorLimits Load(ExecutorLimits limits, string path)
    {
        List<string> problems = [];
        var number = 0;
        foreach (var line in Files.ReadText(path).Split('\n'))
        {
            number++;
            if (line.Trim() is not { Length: > 0 } setting || setting[0] == '#')
                continue;

            limits = Apply(limits, setting, out var problem);
            if (problem is not null)
                problems.Add($"{path}({number},1): {problem}");
        }

        return problems.Count == 0 ? limits : throw new ToolException(ExitCodes.WRONG_ARGUMENTS, problems);
    }

    private static int Integer(string value) => int.Parse(value, NumberStyles.None, CultureInfo.InvariantCulture);

    private static long Long(string value) => long.Parse(value, NumberStyles.None, CultureInfo.InvariantCulture);

    private static TimeSpan Seconds(string value)
        => TimeSpan.FromSeconds(double.Parse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture));
}
