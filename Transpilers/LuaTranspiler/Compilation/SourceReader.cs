using System.Globalization;
using System.Runtime.ExceptionServices;
using Cryptex.Compiler;
using Loretta.CodeAnalysis;
using Loretta.CodeAnalysis.Lua;
using Loretta.CodeAnalysis.Lua.Syntax;
using Loretta.CodeAnalysis.Text;

namespace LuaTranspiler.Compilation;

/// <summary>Reads Lua 5.4 with Loretta.</summary>
internal static class SourceReader
{
    // Enough for everything that NestingGuard lets through, also when the application calls from a small thread.
    private const int STACK_SIZE = 16 * 1024 * 1024;

    private static readonly LuaParseOptions s_options = new(LuaSyntaxOptions.Lua54);

    /// <exception cref="ScriptCompileException">The source is not valid Lua, or is nested too deeply.</exception>
    internal static CompilationUnitSyntax Read(string source)
    {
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
        // Every line break in a text is a single character in Lua.
        source = source.Replace("\r\n", "\n").Replace('\r', '\n');
        SyntaxToken[] tokens = [.. SyntaxFactory.ParseTokens(source, options: s_options)];
        NestingGuard.Check(tokens, SourceText.From(source));

        // Loretta wants a value after a "return" that ends the file, although Lua does not need one.
        if (tokens is [.., var last, _] && last.IsKind(SyntaxKind.ReturnKeyword))
            source += "\n;";

        var tree = LuaSyntaxTree.ParseText(source, s_options);
        if (tree.GetDiagnostics().Where(d => d.Severity is DiagnosticSeverity.Error).MinBy(d => d.Location.SourceSpan.Start) is { } error)
            throw new ScriptCompileException(error.GetMessage(CultureInfo.InvariantCulture).TrimEnd('.') + ".", LocationOf(error.Location));
        return (CompilationUnitSyntax)tree.GetRoot();
    }

    internal static CodeLocation LocationOf(Location location) => LocationOf(location.GetLineSpan().StartLinePosition);

    internal static CodeLocation LocationOf(LinePosition position) => new(position.Line + 1, position.Character + 1);
}
