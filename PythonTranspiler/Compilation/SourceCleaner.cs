using Cryptex.Compiler;

namespace PythonTranspiler.Compilation;

/// <summary>
///     Replaces what the parser does not need with spaces, so that every position stays the same: comments, a backslash
///     at the end of a line, and line breaks in brackets. The grammar has problems with a line in brackets that is
///     indented less than the block around it, and its time grows with the square of many comments or backslashes in a row.
/// </summary>
internal sealed class SourceCleaner
{
    private enum Place
    {
        Brackets,
        Text,

        /// <summary>A value in an f-string.</summary>
        Value,

        /// <summary>What follows after the ':' of such a value.</summary>
        Format
    }

    /// <param name="Place">What it is.</param>
    /// <param name="Start">Where it starts.</param>
    /// <param name="End">What ends a text: one or three quotes.</param>
    /// <param name="HasValues">Whether it is an f-string.</param>
    /// <param name="IsRaw">Whether a backslash has no meaning in an f-string.</param>
    private readonly record struct Area(Place Place, int Start, string End = "", bool HasValues = false, bool IsRaw = false);

    private readonly string m_source;
    private readonly char[] m_result;
    // Around the current position. A stack, because an f-string can contain others.
    private readonly Stack<Area> m_areas = new();
    private readonly List<Range> m_comments = [];
    private int m_position;

    /// <summary>The source for the parser.</summary>
    internal string Result { get; }

    internal IReadOnlyList<Range> Comments => m_comments;

    /// <summary>Where a text without an end starts, or <c>null</c>.</summary>
    internal int? OpenText { get; }

    internal SourceCleaner(string source)
    {
        m_source = source;
        m_result = source.ToCharArray();
        while (m_position < source.Length && ReadNext())
        {
        }

        Result = new string(m_result);
        OpenText = m_areas.Where(area => area.Place == Place.Text).Select(area => (int?)area.Start).FirstOrDefault();
    }

    /// <returns>Whether the rest can be read, because every text so far has an end.</returns>
    private bool ReadNext()
    {
        var hasArea = m_areas.TryPeek(out var area);
        if (hasArea && area.Place == Place.Text)
            return ReadText(area);
        if (hasArea && area.Place == Place.Format)
            ReadFormat();
        else
            ReadCode(hasArea, area);
        return true;
    }

    private void ReadCode(bool isInBrackets, Area area)
    {
        switch (m_source[m_position])
        {
            case '(' or '[' or '{':
                m_areas.Push(new Area(Place.Brackets, m_position));
                break;
            case ')' or ']' or '}':
                m_areas.TryPop(out _);
                break;
            case '"' or '\'':
                StartText();
                return;
            case ':' when isInBrackets && area.Place == Place.Value:
                m_areas.Push(new Area(Place.Format, m_position));
                break;
            case '#':
                ReadComment();
                return;
            case '\n' when isInBrackets:
                m_result[m_position] = ' ';
                break;
            // At the end of the source, it is a mistake.
            case '\\' when m_position + 2 < m_source.Length && m_source[m_position + 1] == '\n':
                m_result[m_position++] = ' ';
                m_result[m_position] = ' ';
                break;
        }

        m_position++;
    }

    private void ReadComment()
    {
        var start = m_position;
        while (m_position < m_source.Length && m_source[m_position] != '\n')
            m_result[m_position++] = ' ';
        m_comments.Add(start..m_position);
    }

    private void StartText()
    {
        var first = m_position;
        while (first > 0 && (char.IsLetterOrDigit(m_source[first - 1]) || m_source[first - 1] == '_') && m_position - first < 3)
            first--;
        // Not "if" or "or", which can also stand directly in front of the quotes.
        var prefix = m_source[first..m_position].ToLowerInvariant();
        var quote = m_source[m_position];
        var end = m_source.AsSpan(m_position).StartsWith([quote, quote, quote]) ? new string(quote, 3) : quote.ToString();
        m_areas.Push(new Area(Place.Text, m_position, end, prefix is "f" or "fr" or "rf", prefix is "fr" or "rf"));
        m_position += end.Length;
    }

    private bool ReadText(Area text)
    {
        var rest = m_source.AsSpan(m_position);
        if (rest.StartsWith(text.End))
        {
            m_areas.Pop();
            m_position += text.End.Length;
        }
        else if (rest[0] == '\n' && text.End.Length == 1)
        {
            return false;
        }
        else if (rest[0] == '\\')
        {
            ReadBackslash(text, rest);
        }
        else if (text.HasValues && rest[0] == '{')
        {
            if (rest.StartsWith("{{"))
                m_position++;
            else
                m_areas.Push(new Area(Place.Value, m_position));
            m_position++;
        }
        else
        {
            m_position++;
        }

        return true;
    }

    private void ReadBackslash(Area text, ReadOnlySpan<char> rest)
    {
        // The name of a character is no value.
        if (text is { HasValues: true, IsRaw: false } && rest.StartsWith("\\N{") && rest.IndexOfAny('}', '\n') is > 0 and var end && rest[end] == '}')
            m_position += end + 1;
        else
            // A value can follow directly.
            m_position += text.HasValues && rest.Length > 1 && rest[1] == '{' ? 1 : 2;
    }

    private void ReadFormat()
    {
        switch (m_source[m_position])
        {
            case '{':
                m_areas.Push(new Area(Place.Value, m_position));
                break;
            case '}':
                m_areas.Pop();
                m_areas.Pop();
                break;
        }

        m_position++;
    }
}
