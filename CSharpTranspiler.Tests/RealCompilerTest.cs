using Cryptex.TranspilerTesting;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace CSharpTranspiler.Tests;

/// <summary>What this front end accepts has to be valid C#, which only the compiler of C# can tell.</summary>
public sealed class RealCompilerTest
{
    private const string OTHER_FILE = """
                                      global using System;
                                      global using System.Collections.Generic;

                                      static class Game
                                      {
                                          public static int Add(int a, int b) => a + b;
                                          public static void Announce(string text) { }
                                      }
                                      """;

    private static readonly MetadataReference[] s_references =
    [
        .. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
        .Where(path => Path.GetFileName(path).StartsWith("System.", StringComparison.Ordinal))
        .Select(path => MetadataReference.CreateFromFile(path))
    ];

    public static TheoryData<string> Sources() =>
    [
        .. Directory.EnumerateFiles(Path.Combine(AppContext.BaseDirectory, "Sources", CSharpFrontEnd.Name), "*" + CSharpFrontEnd.Extension, SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(AppContext.BaseDirectory, path))
    ];

    [Theory]
    [MemberData(nameof(Sources))]
    public void Scenario_IsValidCSharp(string path)
    {
        var options = new CSharpParseOptions(LanguageVersion.CSharp14);
        var compilation = CSharpCompilation.Create("scenario",
        [
            CSharpSyntaxTree.ParseText(OTHER_FILE, options),
            CSharpSyntaxTree.ParseText(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, path)), options)
        ], s_references, new CSharpCompilationOptions(OutputKind.ConsoleApplication));

        Assert.Empty(compilation.GetDiagnostics().Where(diagnostic => diagnostic.Severity is DiagnosticSeverity.Error));
    }
}
