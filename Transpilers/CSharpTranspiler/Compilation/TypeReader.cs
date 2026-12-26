using Cryptex.Compiler;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CSharpTranspiler.Compilation;

/// <summary>Reads the names of types.</summary>
internal sealed class TypeReader
{
    /// <summary>Whether the source uses the namespace of <c>BigInteger</c>.</summary>
    internal bool HasNumerics { get; set; }

    /// <exception cref="ScriptCompileException">The type is not supported.</exception>
    internal CSharpType Read(TypeSyntax syntax, bool allowsVoid = false)
    {
        Errors.EnsureStack(syntax);
        switch (syntax)
        {
            case PredefinedTypeSyntax predefined:
                return predefined.Keyword.Kind() switch
                {
                    SyntaxKind.IntKeyword => CSharpType.Int,
                    SyntaxKind.LongKeyword => CSharpType.Long,
                    SyntaxKind.DecimalKeyword => CSharpType.Decimal,
                    SyntaxKind.StringKeyword => CSharpType.String,
                    SyntaxKind.CharKeyword => CSharpType.Char,
                    SyntaxKind.BoolKeyword => CSharpType.Bool,
                    SyntaxKind.VoidKeyword when allowsVoid => CSharpType.Void,
                    SyntaxKind.FloatKeyword or SyntaxKind.DoubleKeyword => throw Errors.At(syntax, $"The type '{syntax}' is not supported; use 'decimal'."),
                    _ => throw NotSupported(syntax)
                };
            case IdentifierNameSyntax { Identifier.ValueText: "BigInteger" }:
                return HasNumerics ? CSharpType.BigInteger : throw Errors.At(syntax, "'BigInteger' needs the line 'using System.Numerics;'.");
            case GenericNameSyntax { Identifier.ValueText: "List", TypeArgumentList.Arguments: [var element] }:
                return new ListType(Read(element), false);
            case ArrayTypeSyntax array:
            {
                // "int[][]" has the ranks of the outer array first.
                var type = Read(array.ElementType);
                foreach (var rank in array.RankSpecifiers.Reverse())
                    type = rank.Rank == 1 ? new ListType(type, true) : throw Errors.At(rank, "Only arrays with one dimension are supported.");
                return type;
            }
            default:
                throw NotSupported(syntax);
        }
    }

    private static ScriptCompileException NotSupported(TypeSyntax syntax)
        => Errors.At(syntax, $"The type '{(syntax.FullSpan.Length > 40 ? syntax.Kind() : syntax.ToString())}' is not supported.");
}
