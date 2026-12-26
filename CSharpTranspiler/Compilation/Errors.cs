using System.Runtime.CompilerServices;
using Cryptex.Compiler;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace CSharpTranspiler.Compilation;

internal static class Errors
{
    internal static CodeLocation LocationOf(SyntaxNode node) => SourceReader.LocationOf(node.GetLocation());

    internal static ScriptCompileException At(SyntaxNode node, string message) => new(message, LocationOf(node));

    internal static ScriptCompileException NotSupported(SyntaxNode node) => At(node, $"{node.Kind()} is not supported.");

    // The parser reads long chains such as "1 + 1 + ..." without recursion, but walking them needs the stack.
    internal static void EnsureStack(SyntaxNode node)
    {
        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack())
            throw At(node, "The code is nested too deeply.");
    }
}
