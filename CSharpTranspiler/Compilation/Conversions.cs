using System.Numerics;
using Cryptex.Compiler;
using Cryptex.Compiler.Tree;
using Cryptex.VM.Execution;

namespace CSharpTranspiler.Compilation;

/// <summary>The conversions of C# between the supported types.</summary>
internal static class Conversions
{
    /// <exception cref="ScriptCompileException">C# does not convert the value without a cast.</exception>
    internal static Value Convert(Value value, CSharpType target)
        => TryConvert(value, target) ?? throw new ScriptCompileException(
            TryCast(value, target) is null
                ? $"'{value.Type}' cannot be converted to '{target}'."
                : $"'{value.Type}' cannot be converted to '{target}' without a cast: ({target}).", value.Location);

    /// <summary>Converts as C# does without a cast.</summary>
    /// <returns><c>null</c> if C# does not.</returns>
    internal static Value? TryConvert(Value value, CSharpType target)
    {
        var type = value.Type;
        if (type == target)
            return value;
        if (type == CSharpType.Char && (target.IsWhole || target == CSharpType.Decimal))
            return TryConvert(CodeOf(value), target);
        if (type is not NumberType)
            return null;

        if (target == CSharpType.Decimal)
            return value.Constant is { } constant
                ? Value.Of(value.Location, VMValue.FromFloat((decimal)constant.AsInteger()), target)
                : new Value(new Conversion(value.Location, value.Node, ValueKind.Float), target);
        if (target == CSharpType.BigInteger)
            return new Value(value.Node, target);
        return target == CSharpType.Long && type != CSharpType.ULong
            ? value with { Type = target }
            : null;
    }

    /// <summary>Converts as a cast does.</summary>
    /// <returns><c>null</c> if there is no such cast.</returns>
    /// <exception cref="ScriptCompileException">The value is constant, and outside the range of the type.</exception>
    internal static Value? TryCast(Value value, CSharpType target)
    {
        if (TryConvert(value, target) is { } converted)
            return converted;

        var (location, type) = (value.Location, value.Type);
        if (value.Constant is { } constant && (type is NumberType || type == CSharpType.Decimal))
        {
            var whole = type == CSharpType.Decimal ? new BigInteger(constant.AsFloat()) : constant.AsInteger();
            if (target is NumberType range)
                return range.Contains(whole) ? Value.Of(location, whole, target) : throw OutOfRange(location, whole, target);
            if (target == CSharpType.Char)
                return whole >= char.MinValue && whole <= char.MaxValue
                    ? Value.Of(location, VMValue.FromString(((char)whole).ToString()), target)
                    : throw OutOfRange(location, whole, target);
        }

        if (target == CSharpType.Decimal && type == CSharpType.BigInteger)
            return new Value(new Conversion(location, value.Node, ValueKind.Float), target);
        if (type != CSharpType.Decimal && !type.IsWhole)
            return null;

        var node = type == CSharpType.Decimal ? new Conversion(location, value.Node, ValueKind.Integer) : value.Node;
        if (target == CSharpType.BigInteger)
            return new Value(node, target);
        if (target is not NumberType number)
            return null;

        // From "long" to "int" C# drops the higher bits. From the other two it throws an exception.
        return new Value(type is NumberType ? new Wrap(location, node, number.Bits) : new RangeCheck(location, node, number.Lowest, number.Highest), target);
    }

    /// <summary>Gives a character the number of its code.</summary>
    private static Value CodeOf(Value character) => character.Constant is { } constant
        ? Value.Of(character.Location, constant.AsString()[0], CSharpType.Int)
        : new Value(new CharacterCode(character.Location, character.Node, Value.Of(character.Location, 0, CSharpType.Int).Node), CSharpType.Int);

    private static ScriptCompileException OutOfRange(CodeLocation location, BigInteger value, CSharpType type)
        => new($"The constant {value} is outside the range of '{type}'.", location);
}
