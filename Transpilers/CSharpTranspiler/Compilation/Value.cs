using System.Numerics;
using Cryptex.Compiler;
using Cryptex.Compiler.Tree;
using Cryptex.VM.Execution;

namespace CSharpTranspiler.Compilation;

/// <summary>An expression with its type.</summary>
/// <param name="Constant">The value, if C# calls the expression constant. A boolean is 1 or 0.</param>
internal readonly record struct Value(Expression Node, CSharpType Type, VMValue? Constant = null)
{
    internal CodeLocation Location => Node.Location;

    internal bool IsConstant => Constant is not null;

    internal static Value Of(CodeLocation location, VMValue value, CSharpType type)
        => new(new Constant(location, value, type.Kind), type, value);

    internal static Value Of(CodeLocation location, BigInteger value, CSharpType type) => Of(location, VMValue.FromInteger(value), type);

    internal static Value Of(CodeLocation location, bool value) => Of(location, value ? BigInteger.One : BigInteger.Zero, CSharpType.Bool);

    internal static Value Of(CodeLocation location, string value) => Of(location, VMValue.FromString(value), CSharpType.String);
}
