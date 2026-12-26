using Cryptex.Compiler;
using Cryptex.Compiler.Tree;

namespace PythonTranspiler.Compilation;

/// <summary>What a name in the source stands for.</summary>
internal abstract record Symbol;

/// <summary>A variable of a function, or of the code outside of all functions.</summary>
internal sealed record VariableSymbol(Variable Variable, TypeHint? Hint) : Symbol
{
    /// <summary>In how many places it gets a value.</summary>
    internal int AssignmentCount { get; set; }
}

/// <param name="Position">The number of the statement that declares it. Before that, it does not exist.</param>
internal sealed record FunctionSymbol(string Name, Function Function, IReadOnlyList<ParameterSymbol> Parameters, TypeHint? Result, SyntaxNode Declaration, int Position)
    : Symbol
{
    /// <summary>The functions that it calls.</summary>
    internal HashSet<FunctionSymbol> Calls { get; } = new(ReferenceEqualityComparer.Instance);

    /// <summary>The variables of the script that it reads.</summary>
    internal HashSet<FixedSymbol> Reads { get; } = [];
}

/// <param name="Default">Its value if the call gives none.</param>
internal sealed record ParameterSymbol(string Name, TypeHint? Hint, Expression? Default);

/// <summary>A variable of the script that gets a value only once, which is written in the source. So functions can use it.</summary>
internal sealed record FixedSymbol(string Name, Expression Value, int Position);

/// <summary>What the source says about the kind of a variable or result.</summary>
/// <param name="Text">As it is written.</param>
/// <param name="Kind"><c>null</c> if it does not decide the kind, such as "list" or "None".</param>
/// <param name="AllowsNone">Whether None is allowed too.</param>
internal sealed record TypeHint(string Text, ValueKind? Kind, bool AllowsNone)
{
    /// <summary>Whether it is only "None", for a function without a result.</summary>
    internal bool IsNone => Kind is null && AllowsNone;
}
