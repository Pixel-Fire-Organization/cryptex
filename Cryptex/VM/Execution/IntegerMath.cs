using System.Numerics;
using Cryptex.Exceptions;

namespace Cryptex.VM.Execution;

/// <summary>
///     Arithmetic on integers. It uses <c>long</c> while operands and result fit, and <see cref="BigInteger" />
///     otherwise. Both ways give the same result.
/// </summary>
internal static class IntegerMath
{
    internal static VMValue Add(in VMValue left, in VMValue right)
    {
        if (left.TryGetSmallInteger(out var a) && right.TryGetSmallInteger(out var b))
        {
            var sum = unchecked(a + b);
            // It overflowed if both operands have the same sign and the sum has the other one.
            if (((a ^ sum) & (b ^ sum)) >= 0)
                return VMValue.FromInteger(sum);
        }

        return VMValue.FromInteger(left.AsInteger() + right.AsInteger());
    }

    internal static VMValue Subtract(in VMValue left, in VMValue right)
    {
        if (left.TryGetSmallInteger(out var a) && right.TryGetSmallInteger(out var b))
        {
            var difference = unchecked(a - b);
            // It overflowed if the operands have different signs and the sign of the left one changed.
            if (((a ^ b) & (a ^ difference)) >= 0)
                return VMValue.FromInteger(difference);
        }

        return VMValue.FromInteger(left.AsInteger() - right.AsInteger());
    }

    internal static VMValue Multiply(in VMValue left, in VMValue right, int maxBytes)
    {
        if (left.TryGetSmallInteger(out var a) && right.TryGetSmallInteger(out var b))
        {
            var high = Math.BigMul(a, b, out var low);
            // The product fits if the upper half only repeats the sign of the lower one.
            if (high == low >> 63)
                return VMValue.FromInteger(low);
        }

        return VMValue.FromInteger(MultiplyLarge(left.AsInteger(), right.AsInteger(), maxBytes));
    }

    internal static VMValue Divide(in VMValue left, in VMValue right)
    {
        // .NET throws for the smallest long divided by -1, because the result does not fit.
        if (left.TryGetSmallInteger(out var a) && right.TryGetSmallInteger(out var b) && b is not (0 or -1))
            return VMValue.FromInteger(a / b);

        return VMValue.FromInteger(left.AsInteger() / CheckDivisor(right));
    }

    internal static VMValue Modulo(in VMValue left, in VMValue right)
    {
        // .NET throws for the smallest long and -1 here too, although the remainder is 0.
        if (left.TryGetSmallInteger(out var a) && right.TryGetSmallInteger(out var b) && b is not (0 or -1))
            return VMValue.FromInteger(a % b);

        return VMValue.FromInteger(left.AsInteger() % CheckDivisor(right));
    }

    /// <summary>Refuses a result that is certainly above the given size before it is calculated.</summary>
    internal static VMValue Power(in VMValue number, in VMValue exponent, int maxBytes)
    {
        var value = number.AsInteger();
        var times = exponent.AsInteger();
        if (times.Sign < 0)
            throw new VMRuntimeException(ErrorCodes.VM2012_InstructionArgumentIsOutOfRange);

        // These stay small for every exponent.
        if (value.IsZero || value.IsOne || value == BigInteger.MinusOne)
            return VMValue.FromInteger(times.IsZero ? 1 : times.IsEven ? value * value : value);

        // The result has more bits than this, but at most twice as many.
        var bits = (Bits(value) - 1) * times;
        CheckBits(bits > long.MaxValue ? long.MaxValue : (long)bits, maxBytes);
        try
        {
            return VMValue.FromInteger(BigInteger.Pow(value, (int)times));
        }
        catch (OverflowException ex)
        {
            throw new VMRuntimeException(ErrorCodes.VM2017_IntegerTooLarge, ex);
        }
    }

    internal static VMValue ShiftLeft(in VMValue value, in VMValue amount, int maxBytes)
    {
        var bits = ShiftAmount(amount);
        // .NET uses only the lowest 6 bits of the amount for a long.
        if (value.TryGetSmallInteger(out var small) && bits < 64)
        {
            var shifted = small << bits;
            if (shifted >> bits == small)
                return VMValue.FromInteger(shifted);
        }

        return VMValue.FromInteger(ShiftLeftLarge(value.AsInteger(), bits, maxBytes));
    }

    internal static VMValue ShiftRight(in VMValue value, in VMValue amount)
    {
        var bits = ShiftAmount(amount);
        return value.TryGetSmallInteger(out var small)
            ? VMValue.FromInteger(small >> Math.Min(bits, 63))
            : VMValue.FromInteger(value.AsInteger() >> bits);
    }

    internal static VMValue And(in VMValue left, in VMValue right)
        => left.TryGetSmallInteger(out var a) && right.TryGetSmallInteger(out var b)
            ? VMValue.FromInteger(a & b)
            : VMValue.FromInteger(left.AsInteger() & right.AsInteger());

    internal static VMValue Or(in VMValue left, in VMValue right)
        => left.TryGetSmallInteger(out var a) && right.TryGetSmallInteger(out var b)
            ? VMValue.FromInteger(a | b)
            : VMValue.FromInteger(left.AsInteger() | right.AsInteger());

    internal static VMValue Xor(in VMValue left, in VMValue right)
        => left.TryGetSmallInteger(out var a) && right.TryGetSmallInteger(out var b)
            ? VMValue.FromInteger(a ^ b)
            : VMValue.FromInteger(left.AsInteger() ^ right.AsInteger());

    internal static VMValue Not(in VMValue value)
        => value.TryGetSmallInteger(out var small)
            ? VMValue.FromInteger(~small)
            : VMValue.FromInteger(~value.AsInteger());

    internal static int Compare(in VMValue left, in VMValue right)
        => left.TryGetSmallInteger(out var a) && right.TryGetSmallInteger(out var b)
            ? a.CompareTo(b)
            : left.AsInteger().CompareTo(right.AsInteger());

    private static BigInteger CheckDivisor(in VMValue divisor)
    {
        var value = divisor.AsInteger();
        return value.IsZero ? throw new VMRuntimeException(ErrorCodes.VM2015_DivisionByZero) : value;
    }

    /// <summary>
    ///     Refuses a result above the given size before it is calculated. It may still be one byte too large, which the
    ///     memory notices.
    /// </summary>
    private static BigInteger MultiplyLarge(BigInteger left, BigInteger right, int maxBytes)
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

    /// <inheritdoc cref="MultiplyLarge" />
    private static BigInteger ShiftLeftLarge(BigInteger value, int amount, int maxBytes)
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
    private static int ShiftAmount(VMValue amount)
    {
        var bits = amount.AsInteger();
        if (bits.Sign < 0)
            throw new VMRuntimeException(ErrorCodes.VM2019_NegativeShiftAmount);

        return bits > int.MaxValue
            ? throw new VMRuntimeException(ErrorCodes.VM2012_InstructionArgumentIsOutOfRange)
            : (int)bits;
    }
}
