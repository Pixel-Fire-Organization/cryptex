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

    internal static BigInteger Multiply(BigInteger left, BigInteger right)
    {
        try
        {
            return left * right;
        }
        catch (OverflowException ex)
        {
            throw new VMRuntimeException(ErrorCodes.VM2017_IntegerTooLarge, ex);
        }
    }

    internal static BigInteger ShiftLeft(BigInteger value, int amount)
    {
        try
        {
            return value << amount;
        }
        catch (OverflowException ex)
        {
            throw new VMRuntimeException(ErrorCodes.VM2017_IntegerTooLarge, ex);
        }
    }

    internal static BigInteger ShiftRight(BigInteger value, int amount)
    {
        try
        {
            return value >> amount;
        }
        catch (OverflowException ex)
        {
            throw new VMRuntimeException(ErrorCodes.VM2017_IntegerTooLarge, ex);
        }
    }
}
