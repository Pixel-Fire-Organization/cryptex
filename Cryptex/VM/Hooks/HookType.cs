using System.Numerics;
using Cryptex.Exceptions;
using Cryptex.VM.Execution;

namespace Cryptex.VM.Hooks;

/// <summary>
///     Converts between a C# type and the values of scripts. The compiler decides each <c>typeof</c> comparison, so this
///     needs no reflection and works in a Native AOT build.
/// </summary>
internal static class HookType<T>
{
    internal static VMValueKind ParameterKind
        => typeof(T) == typeof(NoResult)
            ? throw new NotSupportedException($"{nameof(NoResult)} cannot be the type of a parameter.")
            : ResultKind;

    internal static VMValueKind ResultKind
    {
        get
        {
            if (typeof(T) == typeof(int) || typeof(T) == typeof(long) || typeof(T) == typeof(BigInteger))
                return VMValueKind.Integer;
            if (typeof(T) == typeof(decimal))
                return VMValueKind.Float;
            if (typeof(T) == typeof(string))
                return VMValueKind.String;
            if (typeof(T) == typeof(VMValue[]))
                return VMValueKind.Array;
            if (typeof(T) == typeof(NoResult))
                return VMValueKind.Undefined;

            throw new NotSupportedException(
                $"{typeof(T)} cannot be used in a hook. Use int, long, BigInteger, decimal, string or VMValue[].");
        }
    }

    internal static void CheckRange(in VMValue value)
    {
        var fits = typeof(T) == typeof(int) ? value.TryGetSmallInteger(out var small) && small == (int)small
            : typeof(T) != typeof(long) || value.TryGetSmallInteger(out _);
        if (!fits)
            throw new VMRuntimeException(ErrorCodes.VM2012_InstructionArgumentIsOutOfRange);
    }

    internal static T FromValue(in VMValue value)
    {
        if (typeof(T) == typeof(int))
            return (T)(object)(int)value.AsInteger();
        if (typeof(T) == typeof(long))
            return (T)(object)(long)value.AsInteger();
        if (typeof(T) == typeof(BigInteger))
            return (T)(object)value.AsInteger();
        if (typeof(T) == typeof(decimal))
            return (T)(object)value.AsFloat();
        if (typeof(T) == typeof(VMValue[]))
            return (T)(object)value.AsArray();

        return (T)(object)value.AsString();
    }

    internal static VMValue ToValue(T value)
    {
        if (typeof(T) == typeof(int))
            return VMValue.FromInteger((int)(object)value!);
        if (typeof(T) == typeof(long))
            return VMValue.FromInteger((long)(object)value!);
        if (typeof(T) == typeof(BigInteger))
            return VMValue.FromInteger((BigInteger)(object)value!);
        if (typeof(T) == typeof(decimal))
            return VMValue.FromFloat((decimal)(object)value!);
        if (typeof(T) == typeof(NoResult))
            return VMValue.Undefined;

        if (value is null)
            throw new InvalidOperationException("The hook returned null.");

        return typeof(T) == typeof(VMValue[])
            ? VMValue.FromArray((VMValue[])(object)value)
            : VMValue.FromString((string)(object)value);
    }
}
