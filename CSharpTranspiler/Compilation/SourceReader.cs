using System.Globalization;
using System.Runtime.ExceptionServices;
using Cryptex.Compiler;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CSharpTranspiler.Compilation;

/// <summary>Reads C# 14 with Roslyn, the parser of the C# compiler itself.</summary>
internal static class SourceReader
{
    // Enough for everything that NestingGuard lets through, also when the application calls from a small thread.
    private const int STACK_SIZE = 16 * 1024 * 1024;

    private static readonly CSharpParseOptions s_options = new(LanguageVersion.CSharp14, DocumentationMode.None);

    /// <exception cref="ScriptCompileException">The source is not valid C#, or is nested too deeply.</exception>
    internal static CompilationUnitSyntax Read(string source)
    {
        NestingGuard.Check(source);

        CompilationUnitSyntax? root = null;
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                root = Parse(source);
            }
            catch (Exception ex)
            {
                failure = ExceptionDispatchInfo.Capture(ex);
            }
        }, STACK_SIZE);
        thread.Start();
        thread.Join();
        failure?.Throw();
        return root!;
    }

    private static CompilationUnitSyntax Parse(string source)
    {
        var tree = CSharpSyntaxTree.ParseText(source, s_options);
        if (tree.GetDiagnostics().Where(d => d.Severity is DiagnosticSeverity.Error).MinBy(d => d.Location.SourceSpan.Start) is { } error)
            throw new ScriptCompileException(error.GetMessage(CultureInfo.InvariantCulture), LocationOf(error.Location));
        return tree.GetCompilationUnitRoot();
    }

    internal static CodeLocation LocationOf(Location location)
    {
        var position = location.GetLineSpan().StartLinePosition;
        return new CodeLocation(position.Line + 1, position.Character + 1);
    }
}
