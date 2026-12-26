using System.Globalization;
using System.Text;

namespace Cryptex.VM.Assembler;

/// <summary>Splits one line of text assembly into tokens.</summary>
internal sealed class LineReader(string line)
{
    private int m_position;

    /// <summary>The token that <see cref="Take" /> would return.</summary>
    internal Token Next { get; private set; }

    internal LineReader Start()
    {
        Next = Read();
        return this;
    }

    internal Token Take()
    {
        var token = Next;
        Next = Read();
        return token;
    }

    /// <summary>Whether the token after <see cref="Next" /> is a colon.</summary>
    internal bool IsBeforeColon() => m_position < line.Length && line.AsSpan(m_position).TrimStart() is [':', ..];

    /// <summary>The rest of the line without a comment, for text that has its own rules.</summary>
    internal Token TakeRest()
    {
        var start = Next.Kind is TokenKind.End ? line.Length : Next.Column - 1;
        var end = line.IndexOf(';', start);
        m_position = line.Length;
        Next = Read();
        return new Token(TokenKind.Text, line[start..(end < 0 ? line.Length : end)].Trim(), start + 1);
    }

    private Token Read()
    {
        while (m_position < line.Length && char.IsWhiteSpace(line[m_position]))
            m_position++;

        var start = m_position;
        if (start == line.Length || line[start] == ';')
            return new Token(TokenKind.End, "", start + 1);

        var c = line[m_position++];
        switch (c)
        {
            case ',':
                return new Token(TokenKind.Comma, ",", start + 1);
            case ':':
                return new Token(TokenKind.Colon, ":", start + 1);
            case '"':
                return ReadString(start);
            case '$':
                return Rest(TokenKind.Slot, start, char.IsAsciiDigit) is { Text.Length: > 0 } slot
                    ? slot
                    : Error(start, "A slot needs a number after '$'.");
            case '.':
                return Rest(TokenKind.Directive, start, AssemblyText.IsNamePart);
        }

        if (char.IsAsciiDigit(c) || c is '+' or '-')
        {
            while (m_position < line.Length && (AssemblyText.IsNamePart(line[m_position]) || line[m_position] == '.'))
                m_position++;
            return new Token(TokenKind.Number, line[start..m_position], start + 1);
        }

        return AssemblyText.IsNameStart(c)
            ? ReadName(start)
            : Error(start, $"The character {AssemblyText.Quote(c.ToString())} is not expected here.");
    }

    private Token Rest(TokenKind kind, int start, Func<char, bool> isPart)
    {
        while (m_position < line.Length && isPart(line[m_position]))
            m_position++;
        return new Token(kind, line[(start + 1)..m_position], start + 1);
    }

    private Token ReadName(int start)
    {
        while (m_position < line.Length && AssemblyText.IsNamePart(line[m_position]))
            m_position++;

        // A hook: Group::Name. One colon alone ends a label.
        if (line.AsSpan(m_position).StartsWith("::") && m_position + 2 < line.Length &&
            AssemblyText.IsNameStart(line[m_position + 2]))
        {
            m_position += 2;
            while (m_position < line.Length && AssemblyText.IsNamePart(line[m_position]))
                m_position++;
        }

        return new Token(TokenKind.Name, line[start..m_position], start + 1);
    }

    private Token ReadString(int start)
    {
        var text = new StringBuilder();
        while (m_position < line.Length)
        {
            var c = line[m_position++];
            if (c == '"')
                return new Token(TokenKind.Text, text.ToString(), start + 1);

            if (c != '\\')
            {
                text.Append(c);
                continue;
            }

            var escape = m_position < line.Length ? line[m_position++] : ' ';
            char? value = escape switch
            {
                '"' or '\\' => escape,
                'n' => '\n',
                'r' => '\r',
                't' => '\t',
                '0' => '\0',
                'u' => ReadCode(),
                _ => null
            };
            if (value is null)
                return Error(m_position - 2, "The escape is not one of \\\" \\\\ \\n \\r \\t \\0 \\uXXXX.");

            text.Append(value);
        }

        return Error(start, "The string has no end.");
    }

    private char? ReadCode()
    {
        var digits = line.AsSpan(m_position, Math.Min(4, line.Length - m_position));
        if (digits.Length < 4 || !ushort.TryParse(digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var code))
            return null;

        m_position += 4;
        return (char)code;
    }

    // Nothing useful follows a wrong token, so the line ends here.
    private Token Error(int start, string message)
    {
        m_position = line.Length;
        return new Token(TokenKind.Error, message, Math.Max(start, 0) + 1);
    }
}
