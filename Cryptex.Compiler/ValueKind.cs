namespace Cryptex.Compiler;

/// <summary>
///     The kind of a value, which has to be known when compiling, because the VM has separate instructions for
///     integers and floats.
/// </summary>
public abstract class ValueKind
{
    private protected ValueKind()
    {
    }

    public static ValueKind Integer { get; } = new SimpleKind("Integer");
    public static ValueKind Float { get; } = new SimpleKind("Float");
    public static ValueKind String { get; } = new SimpleKind("String");

    /// <summary>The VM has no such kind. True is the integer 1 and false is 0.</summary>
    public static ValueKind Boolean { get; } = new SimpleKind("Boolean");

    /// <summary>Of a place that never gets anything but <see cref="Tree.Nil" />.</summary>
    internal static ValueKind Nil { get; } = new SimpleKind("Nil");

    /// <summary>A list whose elements all have this kind.</summary>
    public static ValueKind ListOf(ValueKind element) => new ListKind(element);

    internal bool IsNumber => this == Integer || this == Float;

    private sealed class SimpleKind(string name) : ValueKind
    {
        public override string ToString() => name;
    }
}
