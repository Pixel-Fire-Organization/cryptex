using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using Cryptex.Exceptions;

namespace Cryptex.VM.Execution;

/// <summary>
///     A discriminated-union value type used throughout the VM for both constants and memory slots.
/// </summary>
public readonly struct VMValue : IEquatable<VMValue>
{
    public static readonly VMValue Undefined = default;

    private readonly long m_smallInteger;
    private readonly decimal m_floatValue;
    private readonly object? m_content; // A string, an array, or a BigInteger that does not fit in a long.

    // What .NET adds to an array or a string, rounded up.
    private const int OBJECT_OVERHEAD = 24;

    // The array inside the BigInteger, and the object that holds the BigInteger itself.
    private const int LARGE_INTEGER_OVERHEAD = OBJECT_OVERHEAD + 32;

    private VMValue(VMValueKind kind, long smallInteger, decimal floatValue, object? content, uint contentBytes = 0)
    {
        ContentBytes = contentBytes;
        Kind = kind;
        m_smallInteger = smallInteger;
        m_floatValue = floatValue;
        m_content = content;
    }

    public static VMValue FromInteger(long value) => new(VMValueKind.Integer, value, 0, null);

    // Each number has only one representation. Equality, hash codes and comparisons depend on that.
    public static VMValue FromInteger(BigInteger value)
        => value >= long.MinValue && value <= long.MaxValue
            ? FromInteger((long)value)
            : new VMValue(VMValueKind.Integer, 0, 0, value,
                LARGE_INTEGER_OVERHEAD + (uint)(value.GetBitLength() / 8) + 1);

    public static VMValue FromFloat(decimal value)
        => new(VMValueKind.Float, 0, value, null);

    public static VMValue FromString(string value)
        => new(VMValueKind.String, 0, 0, value, (uint)BytesOfString(value.Length));

    internal static long BytesOfString(long length) => OBJECT_OVERHEAD + length * sizeof(char);

    /// <summary>Copies the elements into a new array, for example as the result of a hook.</summary>
    /// <exception cref="ArgumentException">
    ///     The elements are of different kinds. <see cref="Undefined" /> fits with every kind.
    /// </exception>
    public static VMValue FromArray(params ReadOnlySpan<VMValue> elements)
    {
        var array = new VMArray(null, elements.ToArray());
        foreach (var element in elements)
        {
            if (element.IsUndefined)
                continue;
            if (array.ElementKind is not VMValueKind.Undefined && array.ElementKind != element.Kind)
                throw new ArgumentException("All elements of an array must be of the same kind.", nameof(elements));
            array.ElementKind = element.Kind;
        }

        return FromArray(array);
    }

    internal static VMValue FromArray(VMArray array) => new(VMValueKind.Array, 0, 0, array);

    public VMValueKind Kind { get; }

    /// <summary>
    ///     The bytes that the value needs besides the slot itself. 0 for an array, which is charged once and not for
    ///     each value that holds it. Kept here, in space that alignment leaves unused,
    ///     because the memory asks twice for each write.
    /// </summary>
    internal uint ContentBytes { get; }

    /// <summary>The size of an integer in bytes, or 0 if it fits in a <c>long</c>.</summary>
    internal uint LargeIntegerBytes => IsInteger && ContentBytes > 0 ? ContentBytes - LARGE_INTEGER_OVERHEAD : 0;

    public bool IsUndefined => Kind == VMValueKind.Undefined;
    public bool IsInteger   => Kind == VMValueKind.Integer;
    public bool IsFloat     => Kind == VMValueKind.Float;
    public bool IsString    => Kind == VMValueKind.String;
    public bool IsArray     => Kind == VMValueKind.Array;

    public BigInteger AsInteger()
    {
        if (Kind != VMValueKind.Integer)
            throw new VMRuntimeException(ErrorCodes.VM2011_InvalidDataTypeAtSpecifiedLocation);
        return IntegerValue;
    }

    private BigInteger IntegerValue => m_content is null ? m_smallInteger : (BigInteger)m_content;

    /// <summary>Gets an integer that fits in a <c>long</c>. Fails for larger ones and for every other kind.</summary>
    internal bool TryGetSmallInteger(out long value)
    {
        value = m_smallInteger;
        return Kind == VMValueKind.Integer && m_content is null;
    }

    public decimal AsFloat()
    {
        if (Kind != VMValueKind.Float)
            throw new VMRuntimeException(ErrorCodes.VM2011_InvalidDataTypeAtSpecifiedLocation);
        return m_floatValue;
    }

    public string AsString()
    {
        if (Kind != VMValueKind.String)
            throw new VMRuntimeException(ErrorCodes.VM2011_InvalidDataTypeAtSpecifiedLocation);
        return (string)m_content!;
    }

    /// <summary>Copies the elements. Later changes by the script do not show in the copy.</summary>
    public VMValue[] AsArray() => [.. ArrayContent.Items];

    internal VMArray ArrayContent => Kind == VMValueKind.Array
        ? (VMArray)m_content!
        : throw new VMRuntimeException(ErrorCodes.VM2011_InvalidDataTypeAtSpecifiedLocation);

    // Short, because an array can contain itself, or the same large array many times.
    internal string ToShortString() => IsArray ? $"array({ArrayContent.Items.Length})" : ToString();

    /// <summary>
    ///     Returns the canonical string representation of this value, matching the format used
    ///     by the string-based API for backward compatibility:
    ///     <list type="bullet">
    ///         <item>Integer: decimal digits (e.g. <c>"11"</c>, <c>"-6"</c>).</item>
    ///         <item>Float: decimal with preserved scale (e.g. <c>"11.50"</c>, <c>"6.5"</c>).</item>
    ///         <item>Array: its elements (e.g. <c>"[1, 2]"</c>). An array inside it shows only its length: <c>"[array(3)]"</c>.</item>
    ///     </list>
    /// </summary>
    public override string ToString() =>
        Kind switch
        {
            VMValueKind.Integer => m_content is null
                ? m_smallInteger.ToString(CultureInfo.InvariantCulture)
                : IntegerValue.ToString(CultureInfo.InvariantCulture),
            VMValueKind.Float   => m_floatValue.ToString(CultureInfo.InvariantCulture),
            VMValueKind.String  => (string)m_content!,
            VMValueKind.Array   => $"[{string.Join(", ", ArrayContent.Items.Select(x => x.ToShortString()))}]",
            _                   => string.Empty
        };

    /// <inheritdoc />
    public bool Equals(VMValue other)
    {
        if (Kind != other.Kind)
            return false;

        return Kind switch
        {
            VMValueKind.Integer => m_smallInteger == other.m_smallInteger && Equals(m_content, other.m_content),
            VMValueKind.Float   => m_floatValue == other.m_floatValue,
            VMValueKind.String  => (string)m_content! == (string)other.m_content!,
            VMValueKind.Array   => ReferenceEquals(m_content, other.m_content),
            _                   => true // both Undefined
        };
    }

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is VMValue other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode() =>
        Kind switch
        {
            VMValueKind.Integer => HashCode.Combine(Kind, m_smallInteger, m_content),
            VMValueKind.Float   => HashCode.Combine(Kind, m_floatValue),
            VMValueKind.String  => HashCode.Combine(Kind, m_content),
            VMValueKind.Array   => RuntimeHelpers.GetHashCode(m_content),
            _                   => (int)Kind
        };

    /// <inheritdoc cref="Equals(VMValue)" />
    public static bool operator ==(VMValue left, VMValue right)
    {
        return left.Equals(right);
    }

    /// <inheritdoc cref="Equals(VMValue)" />
    public static bool operator !=(VMValue left, VMValue right)
    {
        return !left.Equals(right);
    }
}