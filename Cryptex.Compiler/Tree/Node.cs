using Cryptex.VM.Hooks;

namespace Cryptex.Compiler.Tree;

/// <summary>
///     A part of a program in the form that all front ends share. It has no names to look up and no syntax: a front
///     end resolves names and scopes, and refuses what its language has but this form does not.
/// </summary>
public abstract record Node(CodeLocation Location);

public abstract record Statement(CodeLocation Location) : Node(Location);

public abstract record Expression(CodeLocation Location) : Node(Location)
{
    /// <summary>Set by <see cref="KindResolver" />.</summary>
    internal ValueKind? Kind { get; set; }

    /// <summary>Whether the slot can be empty, so that an instruction would fail on it. Set by <see cref="KindResolver" />.</summary>
    internal bool MayBeNil { get; set; }
}

/// <summary>
///     A variable of one function. Every variable of the source is its own object, also if several have the same name.
/// </summary>
/// <param name="name">For debug data and messages. <c>null</c> for a variable that is not in the source.</param>
/// <param name="kind">Its kind, if the language declares it. Otherwise the first value that it takes decides.</param>
public sealed class Variable(string? name, ValueKind? kind = null)
{
    public string? Name { get; } = name;

    /// <summary>Set by <see cref="KindResolver" /> if it was not declared.</summary>
    internal ValueKind? Kind { get; set; } = kind;

    internal bool MayBeNil { get; set; }
}

/// <summary>Becomes one chunk of the script. Made before its body, so that functions can call each other.</summary>
/// <param name="name">For debug data and messages.</param>
/// <param name="location">Where it is declared.</param>
/// <param name="result">The kind of the result, if the language declares it. Otherwise the returns decide.</param>
public sealed class Function(string name, CodeLocation location = default, ValueKind? result = null)
{
    public string Name { get; } = name;

    public CodeLocation Location { get; } = location;

    /// <summary>They get their kinds from the calls, unless they are declared.</summary>
    public IReadOnlyList<Variable> Parameters { get; init; } = [];

    public IReadOnlyList<Statement> Body { get; set; } = [];

    /// <summary>Set by <see cref="KindResolver" />, as the two after it.</summary>
    internal ValueKind? ResultKind { get; set; } = result;

    internal bool HasResult { get; set; } = result is not null;

    internal bool HasReturnWithoutResult { get; set; }

    internal bool MayReturnNil { get; set; }
}

/// <param name="Name">The name of the script.</param>
/// <param name="Functions">The first one is where the script starts. It has no parameters and no result.</param>
public sealed record Program(string Name, IReadOnlyList<Function> Functions)
{
    /// <summary>The hooks that the script declares. An application has to offer all of them, also those that are not called.</summary>
    public IReadOnlyList<HookSignature> Hooks { get; init; } = [];

    /// <summary>
    ///     Whether integers and floats can be mixed in calculations and comparisons. An integer constant does not become
    ///     a float in any other place then, because the language would keep it as an integer.
    /// </summary>
    public bool MixesNumbers { get; init; }
}
