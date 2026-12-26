using Cryptex.Compiler;
using Cryptex.Compiler.Tree;
using Loretta.CodeAnalysis.Lua.Syntax;

namespace LuaTranspiler.Compilation;

/// <summary>What a name in the source stands for.</summary>
internal abstract record Symbol;

/// <param name="Owner">The function that has it, or <c>null</c> for the code outside of all functions.</param>
/// <param name="IsConstant">Whether it was declared with <c>&lt;const&gt;</c>.</param>
internal sealed record VariableSymbol(Variable Variable, FunctionSymbol? Owner, bool IsConstant) : Symbol;

/// <summary>A <c>&lt;const&gt;</c> whose value is written in the source, so functions can use it as well.</summary>
internal sealed record ConstantSymbol(Constant Value) : Symbol;

/// <param name="Name">Its name.</param>
/// <param name="Function">The function in the shared form.</param>
/// <param name="Position">The number of the statement that declares it. Before that, it does not exist.</param>
internal sealed record FunctionSymbol(string Name, Function Function, int Position) : Symbol
{
    /// <summary>The functions that it calls.</summary>
    internal HashSet<FunctionSymbol> Calls { get; } = new(ReferenceEqualityComparer.Instance);
}
