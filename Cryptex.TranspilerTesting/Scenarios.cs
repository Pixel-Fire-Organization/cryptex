namespace Cryptex.TranspilerTesting;

/// <summary>Finds the scenarios of a language.</summary>
public static class Scenarios
{
    private const string EXPECTED = ".expected";
    private const string UNSUPPORTED = ".unsupported";

    private static readonly string s_root = Path.Combine(AppContext.BaseDirectory, "Sources");
    private static readonly string s_commonResults = Path.Combine(s_root, "Common");

    /// <summary>The scenarios that every language has to have, or has to declare as not supported.</summary>
    public static IReadOnlyList<string> CommonNames { get; } = NamesIn(s_commonResults, EXPECTED);

    /// <summary>The common scenarios that the language supports.</summary>
    public static IEnumerable<string> SupportedNames<TFrontEnd>() where TFrontEnd : IFrontEnd
        => CommonNames.Where(name => File.Exists(CommonSource<TFrontEnd>(name)));

    /// <summary>The scenarios that only this language has.</summary>
    public static IReadOnlyList<string> OwnNames<TFrontEnd>() where TFrontEnd : IFrontEnd
        => NamesIn(FolderOf<TFrontEnd>("Own"), TFrontEnd.Extension);

    /// <returns>What is wrong with the files of the language.</returns>
    public static IEnumerable<string> FindProblems<TFrontEnd>() where TFrontEnd : IFrontEnd
    {
        var folder = FolderOf<TFrontEnd>("Common");
        foreach (var name in CommonNames)
        {
            var reason = Path.Combine(folder, name + UNSUPPORTED);
            if (File.Exists(CommonSource<TFrontEnd>(name)) == File.Exists(reason))
                yield return $"{TFrontEnd.Name} needs either {name + TFrontEnd.Extension}, or {name + UNSUPPORTED} with the reason.";
            else if (File.Exists(reason) && string.IsNullOrWhiteSpace(File.ReadAllText(reason)))
                yield return $"{name + UNSUPPORTED} of {TFrontEnd.Name} gives no reason.";
        }

        foreach (var file in Directory.EnumerateFiles(folder))
            if (!CommonNames.Contains(Path.GetFileNameWithoutExtension(file)))
                yield return $"{Path.GetFileName(file)} of {TFrontEnd.Name} is not a common scenario.";
    }

    /// <summary>Takes a common scenario from its source file to its result.</summary>
    /// <returns>What differs from the expected result. Empty if nothing does.</returns>
    public static IReadOnlyList<string> RunCommon<TFrontEnd>(string name) where TFrontEnd : IFrontEnd
        => ScenarioRunner.Run<TFrontEnd>(CommonSource<TFrontEnd>(name), Path.Combine(s_commonResults, name + EXPECTED));

    /// <inheritdoc cref="RunCommon{TFrontEnd}" />
    public static IReadOnlyList<string> RunOwn<TFrontEnd>(string name) where TFrontEnd : IFrontEnd
    {
        var folder = FolderOf<TFrontEnd>("Own");
        return ScenarioRunner.Run<TFrontEnd>(Path.Combine(folder, name + TFrontEnd.Extension), Path.Combine(folder, name + EXPECTED));
    }

    /// <summary>
    ///     Reads <c>rejected.txt</c>. Each case is a line <c>=== (line,column): message</c> and the source after it.
    /// </summary>
    public static IEnumerable<(string Error, string Source)> RejectedCases<TFrontEnd>() where TFrontEnd : IFrontEnd
    {
        const string SEPARATOR = "=== ";
        var text = "\n" + File.ReadAllText(FolderOf<TFrontEnd>("rejected.txt")).ReplaceLineEndings("\n");
        foreach (var part in text.Split("\n" + SEPARATOR).Skip(1))
        {
            var end = part.IndexOf('\n');
            yield return (part[..end], part[(end + 1)..].TrimEnd('\n'));
        }
    }

    private static string CommonSource<TFrontEnd>(string name) where TFrontEnd : IFrontEnd
        => Path.Combine(FolderOf<TFrontEnd>("Common"), name + TFrontEnd.Extension);

    private static string FolderOf<TFrontEnd>(string name) where TFrontEnd : IFrontEnd
        => Path.Combine(s_root, TFrontEnd.Name, name);

    private static string[] NamesIn(string folder, string extension) => Directory.Exists(folder)
        ? [.. Directory.EnumerateFiles(folder, "*" + extension).Select(file => Path.GetFileNameWithoutExtension(file)).Order(StringComparer.Ordinal)]
        : [];
}
