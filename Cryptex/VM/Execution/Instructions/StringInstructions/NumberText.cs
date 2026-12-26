using System.Globalization;
using System.Numerics;
using Cryptex.Exceptions;

namespace Cryptex.VM.Execution.Instructions.StringInstructions;

/// <summary>Numbers as text: an optional sign, digits, and optionally a point with more digits.</summary>
internal static class NumberText
{
    private static readonly BigInteger s_largestFloat = new(decimal.MaxValue);

    /// <returns>
    ///     A float if the text has a point, otherwise an integer. <see cref="VMValue.Undefined" /> if the text is not a
    ///     number, or a float that is too large.
    /// </returns>
    internal static VMValue Parse(ReadOnlySpan<char> text, ExecutorLimits limits)
    {
        var digits = text is ['+' or '-', ..] ? text[1..] : text;
        var point = digits.IndexOf('.');
        if (point >= 0)
            return IsDigits(digits[..point]) && IsDigits(digits[(point + 1)..]) &&
                   decimal.TryParse(text, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                       CultureInfo.InvariantCulture, out var number)
                ? VMValue.FromFloat(number)
                : VMValue.Undefined;

        if (!IsDigits(digits))
            return VMValue.Undefined;

        // Before parsing, which takes long for many digits. Zeros at the start do not make a number larger.
        digits = digits.TrimStart('0');
        if (digits.Length > limits.MaxIntegerTextLength)
            throw new VMRuntimeException(ErrorCodes.VM2017_IntegerTooLarge);

        var integer = BigInteger.Parse(digits.IsEmpty ? "0" : digits, NumberStyles.None, CultureInfo.InvariantCulture);
        return VMValue.FromInteger(text[0] == '-' ? -integer : integer);
    }

    /// <summary>Converts an integer to a float, if it is in the range. The result is exact.</summary>
    internal static bool TryConvert(BigInteger number, out decimal result)
    {
        var fits = BigInteger.Abs(number) <= s_largestFloat;
        result = fits ? (decimal)number : 0;
        return fits;
    }

    private static bool IsDigits(ReadOnlySpan<char> text) => !text.IsEmpty && !text.ContainsAnyExceptInRange('0', '9');
}
