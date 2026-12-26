using Cryptex.Exceptions;

namespace Cryptex.VM.Execution;

/// <summary>Arithmetic that works for integers and for floats. Fails for every other kind.</summary>
internal static class NumberMath
{
    internal static VMValue Negate(in VMValue number) => number.IsFloat
        ? VMValue.FromFloat(decimal.Negate(number.AsFloat()))
        : IntegerMath.Subtract(VMValue.FromInteger(0), number);

    internal static int Sign(in VMValue number) => number.IsFloat
        ? Math.Sign(number.AsFloat())
        : number.AsInteger().Sign;

    /// <summary>Both must be of the same kind.</summary>
    internal static int Compare(in VMValue left, in VMValue right)
    {
        if (left.Kind != right.Kind)
            throw new VMRuntimeException(ErrorCodes.VM2011_InvalidDataTypeAtSpecifiedLocation);

        return left.IsFloat ? left.AsFloat().CompareTo(right.AsFloat()) : IntegerMath.Compare(left, right);
    }
}
