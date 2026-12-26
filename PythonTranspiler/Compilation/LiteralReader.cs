using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using Cryptex.Compiler;

namespace PythonTranspiler.Compilation;

/// <summary>Reads numbers and strings, and refuses those that only the grammar allows.</summary>
internal static partial class LiteralReader
{
    // The same limit as in Python, because reading a longer number takes too long.
    private const int MOST_DIGITS = 4300;

    /// <summary>A part of a string: a text, or a value in braces.</summary>
    internal readonly record struct Part(string? Text, SyntaxNode? Value);

    [GeneratedRegex("^(0(_?0)*|[1-9](_?[0-9])*)$")]
    private static partial Regex Whole();

    [GeneratedRegex("^0([xX](_?[0-9a-fA-F])+|[oO](_?[0-7])+|[bB](_?[01])+)$")]
    private static partial Regex WithBase();

    [GeneratedRegex("^([0-9](_?[0-9])*)?\\.?([0-9](_?[0-9])*)?([eE][+-]?[0-9](_?[0-9])*)?$")]
    private static partial Regex Fraction();

    internal static BigInteger ReadInteger(SyntaxNode node)
    {
        var text = node.Text;
        if (text[^1] is 'j' or 'J')
            throw Error(node, "Complex numbers are not supported.");
        var digits = text.Replace("_", "");
        if (Whole().IsMatch(text))
            return digits.Length <= MOST_DIGITS
                ? BigInteger.Parse(digits, NumberStyles.None, CultureInfo.InvariantCulture)
                : throw Error(node, $"A number cannot have more than {MOST_DIGITS} digits; write it with 0x.");
        if (!WithBase().IsMatch(text))
            throw Error(node, $"'{Short(text)}' is not a number.");

        return digits[1] switch
        {
            // The first digit tells the sign, so there has to be a 0.
            'x' or 'X' => BigInteger.Parse("0" + digits[2..], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture),
            'b' or 'B' => BigInteger.Parse("0" + digits[2..], NumberStyles.AllowBinarySpecifier, CultureInfo.InvariantCulture),
            _ => BigInteger.Parse("0" + string.Concat(digits[2..].Select(digit => Convert.ToString(digit - '0', 2).PadLeft(3, '0'))),
                NumberStyles.AllowBinarySpecifier, CultureInfo.InvariantCulture)
        };
    }

    internal static decimal ReadFloat(SyntaxNode node)
    {
        var text = node.Text;
        if (text[^1] is 'j' or 'J')
            throw Error(node, "Complex numbers are not supported.");
        if (!Fraction().IsMatch(text) || !text.Any(char.IsAsciiDigit) || text[0] is 'e' or 'E')
            throw Error(node, $"'{Short(text)}' is not a number.");

        var digits = text.Replace("_", "");
        var hasValue = digits.TakeWhile(c => c is not ('e' or 'E')).Any(c => c is >= '1' and <= '9');
        if (!decimal.TryParse(digits, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) || (value == 0 && hasValue))
            throw Error(node, $"The number {Short(text)} is outside the range of a decimal.");
        return value;
    }

    private static string Short(string text) => text.Length > 40 ? text[..40] + "..." : text;

    /// <summary>Reads a string, which has several parts if it starts with "f".</summary>
    internal static List<Part> ReadString(SyntaxNode node)
    {
        var start = node.Children[0];
        var end = node.Children[^1];
        var prefix = start.Text.TrimEnd('"', '\'', '`').ToLowerInvariant();
        if (start.Text.EndsWith('`'))
            throw Error(node, "'`' is not expected here.");
        if (prefix is "b" or "br" or "rb")
            throw Error(node, "Bytes are not supported.");
        if (prefix is not ("" or "u" or "r" or "f" or "fr" or "rf"))
            throw Error(node, $"A string cannot start with '{Short(prefix)}'.");

        var isRaw = prefix.Contains('r');
        var isFormatted = prefix.Contains('f');
        var isLong = start.Text.EndsWith("\"\"\"") || start.Text.EndsWith("'''");
        // The node for the quotes can also contain backslashes in front of them, as in rf"\{x}\\".
        var last = end.End - (isLong ? 3 : 1);
        List<Part> parts = [];
        var position = start.End;
        foreach (var child in node.Children)
        {
            if (child.Kind != "interpolation")
                continue;
            AddText(position, child.Start);
            parts.Add(new Part(null, ReadValue(child)));
            position = child.End;
        }

        AddText(position, last);
        return parts;

        void AddText(int from, int to)
        {
            if (from < to)
                parts.Add(new Part(Decode(node.Source, from, to, isRaw, isFormatted, isLong), null));
        }
    }

    private static SyntaxNode ReadValue(SyntaxNode interpolation)
    {
        foreach (var child in interpolation.Children)
            switch (child.Kind)
            {
                case "=":
                    throw Error(child, "'=' in a value of a string is not supported.");
                case "type_conversion":
                    throw Error(child, $"'{child.Text}' in a value of a string is not supported.");
                case "format_specifier":
                    throw Error(child, "A format in a value of a string is not supported.");
            }

        return interpolation.Get("expression");
    }

    private static string Decode(SourceText source, int start, int end, bool isRaw, bool isFormatted, bool isLong)
    {
        var text = source.Text;
        var result = new StringBuilder(end - start);
        var i = start;
        while (i < end)
        {
            var c = text[i];
            switch (c)
            {
                case '\n' when !isLong && (!isRaw || i == start || text[i - 1] != '\\'):
                    throw new ScriptCompileException("This text has no end.", source.LocationOf(i));
                case '{' or '}' when isFormatted:
                    if (i + 1 >= end || text[i + 1] != c)
                        throw new ScriptCompileException($"A single '{c}' is not allowed in this string; write '{c}{c}'.", source.LocationOf(i));
                    result.Append(c);
                    i += 2;
                    break;
                case '\\' when !isRaw:
                    i = ReadEscape(source, i, end, result);
                    break;
                default:
                    result.Append(c);
                    i++;
                    break;
            }
        }

        return result.ToString();
    }

    /// <returns>The position after it.</returns>
    private static int ReadEscape(SourceText source, int start, int end, StringBuilder result)
    {
        var text = source.Text;
        // At the end of a part, a value follows, as in f"\\{x}".
        var next = start + 1 < end ? text[start + 1] : '{';
        switch (next)
        {
            case '\n':
                return start + 2;
            case '\\' or '\'' or '"':
                result.Append(next);
                return start + 2;
            case 'a':
                result.Append('\a');
                return start + 2;
            case 'b':
                result.Append('\b');
                return start + 2;
            case 'f':
                result.Append('\f');
                return start + 2;
            case 'n':
                result.Append('\n');
                return start + 2;
            case 'r':
                result.Append('\r');
                return start + 2;
            case 't':
                result.Append('\t');
                return start + 2;
            case 'v':
                result.Append('\v');
                return start + 2;
            case 'x':
                return ReadCode(2);
            case 'u':
                return ReadCode(4);
            case 'U':
                return ReadCode(8);
            case 'N':
                throw new ScriptCompileException("Characters with a name are not supported; use \\u and the number.", source.LocationOf(start));
            case >= '0' and <= '7':
            {
                var value = 0;
                var i = start + 1;
                while (i < end && i < start + 4 && text[i] is >= '0' and <= '7')
                    value = value * 8 + text[i++] - '0';
                result.Append((char)value);
                return i;
            }
            default:
                // Python keeps the backslash of those that it does not know.
                result.Append('\\');
                return start + 1;
        }

        int ReadCode(int count)
        {
            var digits = start + 2 + count <= end ? text.AsSpan(start + 2, count) : throw Wrong();
            if (!uint.TryParse(digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var code) || !Rune.IsValid(code))
                throw Wrong();
            result.Append(new Rune(code).ToString());
            return start + 2 + count;
        }

        ScriptCompileException Wrong() => new("This is not the code of a character.", source.LocationOf(start));
    }

    private static ScriptCompileException Error(SyntaxNode node, string message) => new(message, node.Location);
}
