using Cryptex.Compiler.Tree;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CSharpTranspiler.Compilation;

/// <summary>A method or local function. Known before any body is read, because it can be called further up.</summary>
/// <param name="IsStatic">Whether it can only call others that are static too.</param>
/// <param name="Parameters">Their names and types.</param>
/// <param name="Body">Its block, or <c>null</c> if it has an expression.</param>
/// <param name="Expression">What stands behind <c>=></c>.</param>
internal sealed record Method(Function Function, bool IsStatic, ParameterListSyntax Parameters, IReadOnlyList<CSharpType> ParameterTypes, CSharpType Result,
    BlockSyntax? Body, ExpressionSyntax? Expression);
