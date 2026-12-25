using System.Globalization;
using System.Text;

namespace Cryptex.VM.Assembler;

/// <summary>How strings and names are written in text assembly.</summary>
internal static class AssemblyText
{
    /// <summary>The empty constant. It has no other notation.</summary>
    internal const string EMPTY = "empty";

    internal static bool IsNameStart(char c) => char.IsAsciiLetter(c) || c == '_';

    internal static bool IsNamePart(char c) => char.IsAsciiLetterOrDigit(c) || c == '_';

    /// <summary>Writes a name as it is if possible, otherwise as a string.</summary>
    internal static string Name(string name)
        => name.Length > 0 && IsNameStart(name[0]) && name.All(IsNamePart) ? name : Quote(name);

    internal static string Quote(string text)
    {
        var result = new StringBuilder(text.Length + 2).Append('"');
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (char.IsHighSurrogate(c) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
            {
                result.Append(c).Append(text[++i]);
                continue;
            }

            _ = c switch
            {
                '"' => result.Append("\\\""),
                '\\' => result.Append("\\\\"),
                '\n' => result.Append("\\n"),
                '\r' => result.Append("\\r"),
                '\t' => result.Append("\\t"),
                '\0' => result.Append("\\0"),
                _ when IsInvisible(c) => result.Append("\\u").Append(((int)c).ToString("X4", CultureInfo.InvariantCulture)),
                _ => result.Append(c)
            };
        }

        return result.Append('"').ToString();
    }

    // Some of these change the order of the text around them, so a printed script could look like another one.
    private static bool IsInvisible(char c) => char.GetUnicodeCategory(c) is UnicodeCategory.Control or UnicodeCategory.Format
        or UnicodeCategory.Surrogate or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator
        or UnicodeCategory.PrivateUse or UnicodeCategory.OtherNotAssigned;
}
