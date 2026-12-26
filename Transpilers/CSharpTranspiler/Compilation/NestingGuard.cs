using Cryptex.Compiler;

namespace CSharpTranspiler.Compilation;

/// <summary>
///     Refuses source that is nested so deeply that the parser would run out of stack, which ends the whole process
///     and cannot be caught. Reads only as much of C# as it needs to tell brackets from text, and without recursion.
/// </summary>
/// <remarks>
///     Text that it cannot follow is refused as well. Otherwise a crafted source could make it take code for a string.
///     It does not limit time: the parser reads some constructs twice at every level, such as <c>a ? [b ? [...</c>.
/// </remarks>
internal ref struct NestingGuard
{
    private const int HIGHEST_DEPTH = 200;

    private enum FrameKind
    {
        Bracket,

        /// <summary>The text of an interpolated string.</summary>
        Text,

        /// <summary>Code between braces inside of such a text.</summary>
        Hole
    }

    /// <summary>What is open at one place.</summary>
    private struct Frame
    {
        public FrameKind Kind;
        public char Closer;
        public int Start;

        /// <summary>
        ///     Things in this frame that nest without a bracket, or whose bracket is not known: "?.", "not", "into"
        ///     and the "&lt;" that may start type arguments.
        /// </summary>
        public int Chained;

        // Only for text:
        public bool IsVerbatim;
        public int Quotes;
        public int Dollars;
    }

    private readonly ReadOnlySpan<char> m_source;
    private readonly Stack<Frame> m_outer = new();
    private Frame m_frame;
    private int m_position;
    private int m_depth;
    private int m_holes;

    private NestingGuard(ReadOnlySpan<char> source) => m_source = source;

    /// <exception cref="ScriptCompileException">The source is nested too deeply, or text in it is not closed.</exception>
    internal static void Check(string source) => new NestingGuard(source).Check();

    private readonly char Current => Peek(0);

    private readonly char Peek(int offset) => m_position + offset < m_source.Length ? m_source[m_position + offset] : '\0';

    private void Check()
    {
        var isLineStart = true;
        // The last character that is not white space.
        var previous = '\0';
        while (m_position < m_source.Length)
        {
            if (m_frame.Kind is FrameKind.Text)
            {
                ReadText();
                previous = '"';
                continue;
            }

            var c = Current;
            if (IsNewLine(c) || char.IsWhiteSpace(c) || c is '\uFEFF')
            {
                isLineStart |= IsNewLine(c);
                m_position++;
                continue;
            }

            if (c is '/' && Peek(1) is '/' or '*')
            {
                SkipComment();
                continue;
            }

            if (c is '#' && isLineStart)
                throw Error("Lines that start with '#' are not supported.", m_position);
            isLineStart = false;

            ReadCode(c, previous);
            previous = m_source[m_position - 1];
        }

        for (var frame = m_frame;; frame = m_outer.Pop())
        {
            if (frame.Kind is FrameKind.Text)
                throw Error("The text is not closed.", frame.Start);
            if (m_outer.Count == 0)
                return;
        }
    }

    private void ReadCode(char c, char previous)
    {
        switch (c)
        {
            case '"':
                SkipString(false);
                return;
            case '\'':
                SkipCharacter();
                return;
            case '@' when Peek(1) is '"':
                m_position++;
                SkipString(true);
                return;
            case '@' when Peek(1) is '$' && Peek(2) is '"':
                OpenText(m_position, 2, 1, 1, true);
                return;
            case '$':
                ReadDollars();
                return;
            case '(' or '[' or '{':
                Push(new Frame
                {
                    Closer = c switch { '(' => ')', '[' => ']', _ => '}' },
                    Start = m_position
                });
                break;
            case ')' or ']' or '}':
                Close(c);
                return;
            case ';':
                Unchain();
                break;
            case '<':
                Chain(1);
                break;
            case '>' when previous is not '=' && m_frame.Chained > 0:
                Chain(-1);
                break;
            case '?' when Peek(1) is '.' or '[':
                Chain(1);
                break;
            case ':' when m_frame.Kind is FrameKind.Hole:
                throw Error("A format in an interpolated string is not supported.", m_position);
            default:
                if (IsWordPart(c))
                {
                    ReadWord();
                    return;
                }

                break;
        }

        m_position++;
    }

    private void ReadWord()
    {
        var start = m_position;
        while (IsWordPart(Current))
            m_position++;
        if (m_source[start..m_position] is "not" or "into")
            Chain(1);
    }

    private static bool IsWordPart(char c) => char.IsLetterOrDigit(c) || c is '_' or '\\';

    private void Chain(int count)
    {
        m_frame.Chained += count;
        m_depth += count;
        CheckDepth();
    }

    private void Unchain()
    {
        m_depth -= m_frame.Chained;
        m_frame.Chained = 0;
    }

    private void Push(Frame frame)
    {
        m_outer.Push(m_frame);
        m_frame = frame;
        m_depth++;
        if (frame.Kind is FrameKind.Hole)
            m_holes++;
        CheckDepth();
    }

    private void Pop()
    {
        Unchain();
        m_depth--;
        if (m_frame.Kind is FrameKind.Hole)
            m_holes--;
        m_frame = m_outer.Pop();
    }

    private readonly void CheckDepth()
    {
        if (m_depth > HIGHEST_DEPTH)
            throw Error("The code is nested too deeply.", m_position);
    }

    private void Close(char c)
    {
        if (m_frame.Kind is FrameKind.Hole && c is '}')
        {
            // The text around it knows how many braces close it.
            var dollars = m_outer.Peek().Dollars;
            if (CountOf('}') < dollars)
                throw Error("The '}' does not close the interpolation.", m_position);
            m_position += dollars;
            Pop();
            return;
        }

        if (m_outer.Count > 0 && m_frame.Kind is FrameKind.Bracket && m_frame.Closer == c)
        {
            Pop();
            // The end of a block is the end of a statement.
            if (c is '}')
                Unchain();
        }
        else if (m_holes > 0)
        {
            throw Error($"There is no opening bracket for '{c}'.", m_position);
        }

        // Otherwise the parser reports it. What is open stays open here, which is the safe side.
        m_position++;
    }

    private void SkipComment()
    {
        if (m_holes > 0)
            throw Error("A comment inside of an interpolated string is not supported.", m_position);

        if (Peek(1) is '/')
        {
            while (m_position < m_source.Length && !IsNewLine(Current))
                m_position++;
            return;
        }

        var end = m_source[(m_position + 2)..].IndexOf("*/");
        m_position = end < 0 ? m_source.Length : m_position + 2 + end + 2;
    }

    private void SkipCharacter()
    {
        var start = m_position++;
        for (; Current is not '\''; m_position++)
        {
            if (Current is '\\')
                m_position++;
            if (m_position >= m_source.Length || IsNewLine(Current))
                throw Error("The character is not closed.", start);
        }

        // The parser would read three quotes in another way.
        if (m_position == start + 1)
            throw Error("A character is missing between the quotes.", start);
        m_position++;
    }

    private void SkipString(bool isVerbatim)
    {
        var start = m_position;
        var quotes = CountOf('"');
        if (quotes >= 3 && !isVerbatim)
        {
            SkipRawString(quotes);
            return;
        }

        m_position++;
        while (true)
        {
            if (m_position >= m_source.Length || (!isVerbatim && IsNewLine(Current)))
                throw Error("The text is not closed.", start);
            if (Current is '"')
            {
                m_position++;
                if (!isVerbatim || Current is not '"')
                    return;
            }
            else if (Current is '\\' && !isVerbatim)
            {
                m_position++;
                if (IsNewLine(Current))
                    continue;
            }

            m_position++;
        }
    }

    private void SkipRawString(int quotes)
    {
        var start = m_position;
        m_position += quotes;
        var isOneLine = !IsRestOfLineEmpty();
        while (true)
        {
            if (m_position >= m_source.Length || (isOneLine && IsNewLine(Current)))
                throw Error("The text is not closed.", start);

            var count = CountOf('"');
            m_position += Math.Max(count, 1);
            if (count == quotes)
                return;
            if (count > quotes)
                throw Error("The text ends with too many quotes.", m_position - count);
        }
    }

    private readonly bool IsRestOfLineEmpty()
    {
        for (var i = 0; m_position + i < m_source.Length; i++)
            if (IsNewLine(Peek(i)))
                return true;
            else if (!char.IsWhiteSpace(Peek(i)))
                return false;
        return true;
    }

    private void ReadDollars()
    {
        var start = m_position;
        var dollars = CountOf('$');
        if (Peek(dollars) is '@' && Peek(dollars + 1) is '"' && dollars == 1)
        {
            OpenText(start, 2, 1, 1, true);
            return;
        }

        m_position += dollars;
        var quotes = CountOf('"');
        m_position = start;
        if (quotes >= 3)
            OpenText(start, dollars, quotes, dollars, false);
        else if (quotes > 0 && dollars == 1)
            OpenText(start, 1, 1, 1, false);
        else
            throw Error("'$' is not expected here.", start);
    }

    private void OpenText(int start, int prefix, int quotes, int dollars, bool isVerbatim)
    {
        m_position += prefix + quotes;
        Push(new Frame { Kind = FrameKind.Text, Start = start, Quotes = quotes, Dollars = dollars, IsVerbatim = isVerbatim });
    }

    /// <summary>Reads an interpolated string up to its end or to the next hole.</summary>
    private void ReadText()
    {
        var isRaw = m_frame.Quotes >= 3;
        while (m_position < m_source.Length)
        {
            var c = Current;
            switch (c)
            {
                case '"':
                {
                    var count = isRaw ? CountOf('"') : 1;
                    if (count > m_frame.Quotes)
                        throw Error("The text ends with too many quotes.", m_position);
                    var isEnd = count == m_frame.Quotes && !(m_frame.IsVerbatim && Peek(1) is '"');
                    m_position += m_frame.IsVerbatim && !isEnd ? 2 : count;
                    if (!isEnd)
                        break;
                    Pop();
                    return;
                }
                case '{':
                {
                    var count = isRaw ? CountOf('{') : Peek(1) is '{' ? 2 : 1;
                    m_position += count;
                    if (isRaw ? count < m_frame.Dollars : count == 2)
                        break;
                    if (count >= 2 * m_frame.Dollars && isRaw)
                        throw Error("There are too many '{' here.", m_position - count);
                    Push(new Frame { Kind = FrameKind.Hole, Closer = '}', Start = m_position - 1 });
                    return;
                }
                case '}':
                {
                    var count = isRaw ? CountOf('}') : Peek(1) is '}' ? 2 : 1;
                    if (isRaw ? count >= m_frame.Dollars : count == 1)
                        throw Error("There is no '{' for this '}'.", m_position);
                    m_position += count;
                    break;
                }
                case '\\' when !isRaw && !m_frame.IsVerbatim && !IsNewLine(Peek(1)):
                    m_position += 2;
                    break;
                default:
                    if (IsNewLine(c) && !isRaw && !m_frame.IsVerbatim)
                        throw Error("The text is not closed.", m_frame.Start);
                    m_position++;
                    break;
            }
        }
    }

    private readonly int CountOf(char c)
    {
        var count = 0;
        while (Peek(count) == c && m_position + count < m_source.Length)
            count++;
        return count;
    }

    private static bool IsNewLine(char c) => c is '\r' or '\n' or '\u0085' or '\u2028' or '\u2029';

    private readonly ScriptCompileException Error(string message, int position)
    {
        var (line, lineStart) = (1, 0);
        for (var i = 0; i < Math.Min(position, m_source.Length); i++)
            if (IsNewLine(m_source[i]) && !(m_source[i] is '\r' && i + 1 < m_source.Length && m_source[i + 1] is '\n'))
                (line, lineStart) = (line + 1, i + 1);
        return new ScriptCompileException(message, new CodeLocation(line, position - lineStart + 1));
    }
}
