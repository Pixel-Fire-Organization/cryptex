using System.Numerics;
using Cryptex.Exceptions;

namespace Cryptex.VM.Execution;

/// <summary>
///     Arithmetic that can leave the range of its .NET type. A result that does not fit is a
///     <see cref="VMRuntimeException" /> and not an <see cref="OverflowException" />, which would reach the host.
/// </summary>
internal static class CheckedMath
{
    internal static decimal Add(decimal left, decimal right)
    {
        try
        {
            return left + right;
        }
        catch (OverflowException ex)
        {
            throw new VMRuntimeException(ErrorCodes.VM2016_FloatOverflow, ex);
        }
    }

    internal static decimal Subtract(decimal left, decimal right)
    {
        try
        {
            return left - right;
        }
        catch (OverflowException ex)
        {
            throw new VMRuntimeException(ErrorCodes.VM2016_FloatOverflow, ex);
        }
    }

    internal static decimal Multiply(decimal left, decimal right)
    {
        try
        {
            return left * right;
        }
        catch (OverflowException ex)
        {
            throw new VMRuntimeException(ErrorCodes.VM2016_FloatOverflow, ex);
        }
    }

    internal static decimal Divide(decimal left, decimal right)
    {
        try
        {
            return left / right;
        }
        catch (OverflowException ex)
        {
            throw new VMRuntimeException(ErrorCodes.VM2016_FloatOverflow, ex);
        }
    }

    /// <param name="left">The first factor.</param>
    /// <param name="right">The second factor.</param>
    /// <param name="maxBytes">
    ///     A larger result is refused before it is calculated. It may still be one byte too large, which the memory
    ///     notices.
    /// </param>
    internal static BigInteger Multiply(BigInteger left, BigInteger right, int maxBytes)
    {
        CheckBits(left.IsZero || right.IsZero ? 0 : Bits(left) + Bits(right) - 1, maxBytes);
        try
        {
            return left * right;
        }
        catch (OverflowException ex)
        {
            throw new VMRuntimeException(ErrorCodes.VM2017_IntegerTooLarge, ex);
        }
    }

    /// <inheritdoc cref="Multiply(BigInteger, BigInteger, int)" />
    internal static BigInteger ShiftLeft(BigInteger value, int amount, int maxBytes)
    {
        CheckBits(value.IsZero ? 0 : Bits(value) + amount, maxBytes);
        try
        {
            return value << amount;
        }
        catch (OverflowException ex)
        {
            throw new VMRuntimeException(ErrorCodes.VM2017_IntegerTooLarge, ex);
        }
    }

    // Of the absolute value. The method of BigInteger gives one less for negative powers of two.
    private static long Bits(BigInteger value) => BigInteger.Abs(value).GetBitLength();

    private static void CheckBits(long bits, int maxBytes)
    {
        if (bits > maxBytes * 8L)
            throw new VMRuntimeException(ErrorCodes.VM2017_IntegerTooLarge);
    }

    /// <summary>Checks the operand that says how many bits an integer is shifted by.</summary>
    internal static int ShiftAmount(VMValue amount)
    {
        var bits = amount.AsInteger();
        if (bits.Sign < 0)
            throw new VMRuntimeException(ErrorCodes.VM2019_NegativeShiftAmount);

        return bits > int.MaxValue
            ? throw new VMRuntimeException(ErrorCodes.VM2012_InstructionArgumentIsOutOfRange)
            : (int)bits;
    }
}
