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
}

/// <summary>
///     A variable of one function. Every variable of the source is its own object, also if several have the same name.
/// </summary>
/// <param name="name">For debug data and messages. <c>null</c> for a variable that is not in the source.</param>
public sealed class Variable(string? name)
{
    public string? Name { get; } = name;

    /// <summary>Set by <see cref="KindResolver" /> from the first value that the variable takes.</summary>
    internal ValueKind? Kind { get; set; }
}

/// <summary>Becomes one chunk of the script.</summary>
public sealed record Function(string Name, IReadOnlyList<Statement> Body);

/// <param name="Name">The name of the script.</param>
/// <param name="Functions">The first one is where the script starts.</param>
public sealed record Program(string Name, IReadOnlyList<Function> Functions);
