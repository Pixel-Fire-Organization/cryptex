using System.Numerics;
using Cryptex.Compiler;

namespace CSharpTranspiler.Compilation;

/// <summary>A type of the supported subset. The shared compiler only knows what the VM distinguishes, its kind.</summary>
internal abstract record CSharpType
{
    internal static readonly NumberType Int = new("int", int.MinValue, int.MaxValue, 32);
    internal static readonly NumberType Long = new("long", long.MinValue, long.MaxValue, 64);

    // Only literals have these two. They can become another type.
    internal static readonly NumberType UInt = new("uint", uint.MinValue, uint.MaxValue, 32);
    internal static readonly NumberType ULong = new("ulong", ulong.MinValue, ulong.MaxValue, 64);

    internal static readonly SimpleType BigInteger = new("BigInteger", ValueKind.Integer);
    internal static readonly SimpleType Decimal = new("decimal", ValueKind.Float);
    internal static readonly SimpleType String = new("string", ValueKind.String);
    internal static readonly SimpleType Bool = new("bool", ValueKind.Boolean);

    /// <summary>A text with one character, because no instruction makes a text from a character code.</summary>
    internal static readonly SimpleType Char = new("char", ValueKind.String);

    /// <summary>What a method without a result returns. Has no kind.</summary>
    internal static readonly SimpleType Void = new("void", ValueKind.Integer);

    internal abstract ValueKind Kind { get; }

    internal bool IsWhole => this is NumberType || this == BigInteger;
}

internal sealed record SimpleType(string Name, ValueKind ValueKind) : CSharpType
{
    internal override ValueKind Kind => ValueKind;

    public override string ToString() => Name;
}

/// <summary>A whole number with a fixed size.</summary>
internal sealed record NumberType(string Name, BigInteger Lowest, BigInteger Highest, int Bits) : CSharpType
{
    internal override ValueKind Kind => ValueKind.Integer;

    internal bool Contains(BigInteger value) => value >= Lowest && value <= Highest;

    public override string ToString() => Name;
}

/// <summary>An array or a <c>List</c>. Both are the same in a script, but only a list can grow.</summary>
internal sealed record ListType(CSharpType Element, bool IsArray) : CSharpType
{
    internal override ValueKind Kind => ValueKind.ListOf(Element.Kind);

    public override string ToString() => IsArray ? $"{Element}[]" : $"List<{Element}>";
}
