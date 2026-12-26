namespace PythonTranspiler.Compilation;

/// <summary>Whether a position is inside of a text or of brackets, for a source without a tree. Only for messages.</summary>
/// <param name="String">Where the text starts, or <c>null</c>.</param>
/// <param name="Bracket">Where the innermost open bracket is, or <c>null</c>.</param>
internal readonly record struct LexicalState(int? String, int? Bracket)
{
    internal static LexicalState At(string source, int end)
    {
        var brackets = new Stack<int>();
        var position = 0;
        while (position < end)
            switch (source[position])
            {
                case '#':
                    while (position < end && source[position] != '\n')
                        position++;
                    break;
                case '"' or '\'':
                {
                    var start = position;
                    position = EndOfString(source, start);
                    if (position < 0 || position > end)
                        return new LexicalState(position < 0 ? start : null, brackets.TryPeek(out var outer) ? outer : null);
                    break;
                }
                case '(' or '[' or '{':
                    brackets.Push(position++);
                    break;
                case ')' or ']' or '}':
                    brackets.TryPop(out _);
                    position++;
                    break;
                default:
                    position++;
                    break;
            }

        return new LexicalState(null, brackets.TryPeek(out var bracket) ? bracket : null);
    }

    /// <returns>The position after the string, or -1 if it has no end.</returns>
    private static int EndOfString(string source, int start)
    {
        var quote = source[start];
        var isLong = source.AsSpan(start).StartsWith([quote, quote, quote]);
        var position = start + (isLong ? 3 : 1);
        while (position < source.Length)
        {
            if (source[position] == '\\')
            {
                position += 2;
                continue;
            }

            if (source[position] == '\n' && !isLong)
                return -1;
            if (source[position] == quote && (!isLong || source.AsSpan(position).StartsWith([quote, quote, quote])))
                return position + (isLong ? 3 : 1);
            position++;
        }

        return -1;
    }
}
