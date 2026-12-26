namespace Cryptex.Compiler;

/// <summary>
///     The kind of a value, which has to be known when compiling, because the VM has separate instructions for
///     integers and floats.
/// </summary>
public sealed record ValueKind
{
    private ValueKind(string name) => Name = name;

    public static ValueKind Integer { get; } = new("Integer");
    public static ValueKind Float { get; } = new("Float");
    public static ValueKind String { get; } = new("String");

    /// <summary>The VM has no such kind. True is the integer 1 and false is 0.</summary>
    public static ValueKind Boolean { get; } = new("Boolean");

    public string Name { get; }

    internal bool IsNumber => this == Integer || this == Float;

    public override string ToString() => Name;
}
