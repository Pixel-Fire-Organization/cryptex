using Cryptex.Compiler;

namespace PythonTranspiler.Compilation;

/// <summary>
///     Checks lines and indentation. The grammar treats the end of a line as a space, so tree-sitter reads two lines
///     <c>x =</c> and <c>y = 2</c> as <c>x = y = 2</c>, and it accepts an <c>if</c> without a body. It would give a
///     wrong program another meaning instead of refusing it.
/// </summary>
internal sealed class LayoutCheck
{
    // The same as in Python.
    private const int DEEPEST_INDENTATION = 100;

    /// <summary>A line of the language, which can have several lines of the source.</summary>
    /// <param name="Start">The first character that is not a space.</param>
    private readonly record struct LogicalLine(int Start, Indentation Indentation);

    /// <summary>
    ///     How far a line is indented, measured as Python does it: with 8 and with 1 for the width of a tabulator. Both
    ///     must agree, so that the meaning does not depend on the width.
    /// </summary>
    private readonly record struct Indentation(int Wide, int Narrow)
    {
        internal static Indentation Measure(ReadOnlySpan<char> text)
        {
            var (wide, narrow) = (0, 0);
            foreach (var c in text)
                (wide, narrow) = c switch
                {
                    '\t' => ((wide / 8 + 1) * 8, narrow + 1),
                    '\f' => (0, 0),
                    _ => (wide + 1, narrow + 1)
                };
            return new Indentation(wide, narrow);
        }

        /// <returns>Below, at or above 0, or <c>null</c> if it depends on the width of a tabulator.</returns>
        internal int? CompareTo(Indentation other)
        {
            var sign = Math.Sign(Wide - other.Wide);
            return sign == Math.Sign(Narrow - other.Narrow) ? sign : null;
        }
    }

    private readonly SourceText m_source;
    private readonly List<LogicalLine> m_lines = [];
    private readonly List<int> m_starts = [];

    private LayoutCheck(SourceText source) => m_source = source;

    /// <exception cref="ScriptCompileException">The layout is wrong, or a statement is not supported.</exception>
    internal static void Check(SyntaxNode root)
    {
        var check = new LayoutCheck(root.Source);
        check.FindLines(root);
        check.CheckStatements(root, default, 0);
    }

    // Looks at everything between two tokens.
    private void FindLines(SyntaxNode root)
    {
        var position = 0;
        var brackets = 0;
        var isNew = true;
        var previous = "";
        // Without recursion, because the source decides how deep the tree is. The flag tells that a part of a string is in
        // front of the node. What is between them belongs to the string, and LiteralReader reads it.
        var waiting = new Stack<(SyntaxNode Node, bool IsInText)>([(root, false)]);
        while (waiting.TryPop(out var next))
        {
            var (node, isInText) = next;
            // Only at the end of the source, where it is wrong.
            if (node.Kind == "line_continuation")
                continue;
            if (node.Children.Count > 0 && node.Kind is not ("string_content" or "format_specifier"))
            {
                for (var i = node.Children.Count - 1; i >= 0; i--)
                    waiting.Push((node.Children[i], i == 0 ? isInText : node.Kind == "string"));
                continue;
            }

            if (node.Start == node.End)
                continue;

            if (!isInText)
                isNew |= ReadGap(position, node.Start, brackets > 0);
            if (isNew)
            {
                AddLine(node.Start);
                isNew = false;
            }

            // The grammar allows "(,)".
            if (node.Kind == "," && previous is "(" or "[" or "{" or ",")
                throw Error(node.Start, "',' is not expected here.");
            previous = node.Kind;
            position = node.End;
            if (node.IsNamed)
                continue;
            brackets += node.Kind switch
            {
                "(" or "[" or "{" => 1,
                ")" or "]" or "}" => -1,
                _ => 0
            };
        }

        ReadGap(position, m_source.Text.Length, true);
    }

    private void AddLine(int start)
    {
        var first = m_source.StartOfLine(m_source.LineOf(start));
        m_lines.Add(new LogicalLine(start, Indentation.Measure(m_source.Text.AsSpan(first, start - first))));
        m_starts.Add(start);
    }

    /// <returns>Whether a new line starts after it.</returns>
    private bool ReadGap(int start, int end, bool isInBrackets)
    {
        var text = m_source.Text;
        var hasNewLine = false;
        for (var i = start; i < end; i++)
            switch (text[i])
            {
                case ' ' or '\t' or '\f':
                    break;
                case '\n':
                    hasNewLine = true;
                    break;
                case '\\' when !isInBrackets && (hasNewLine || start == 0):
                    throw Error(i, "A line cannot start with '\\'.");
                case '\\' when i + 2 < text.Length && text[i + 1] == '\n':
                    i++;
                    break;
                case '\\':
                    throw Error(i, "Only the end of the line can follow after '\\'.");
                case '#':
                    while (i + 1 < end && text[i + 1] != '\n')
                        i++;
                    break;
                default:
                    throw Error(i, $"The character U+{(int)text[i]:X4} is not allowed here.");
            }

        return hasNewLine && !isInBrackets;
    }

    private int LineAt(int position)
    {
        var index = m_starts.BinarySearch(position);
        return index >= 0 ? index : ~index - 1;
    }

    private bool StartsLine(SyntaxNode node) => m_starts.BinarySearch(node.Start) >= 0;

    /// <param name="block">The node with the statements.</param>
    /// <param name="indentation">The one that every line of it needs.</param>
    /// <param name="depth">How many blocks are around it.</param>
    /// <param name="isInLine">Whether it starts in the line of its "if" or something similar.</param>
    private void CheckStatements(SyntaxNode block, Indentation indentation, int depth, bool isInLine = false)
    {
        var canContinue = isInLine;
        foreach (var child in block.Children)
        {
            var startsLine = StartsLine(child);
            if (child.Kind == ";")
            {
                if (startsLine)
                    throw Error(child.Start, "';' is not expected here.");
                canContinue = true;
                continue;
            }

            if (startsLine)
            {
                if (isInLine)
                    throw Error(child.Start, "This line is indented, but nothing above it needs that.");
                if (Compare(child, indentation) != 0)
                    throw Error(child.Start, "The indentation of this line does not match the lines above it.");
            }
            else if (!canContinue)
            {
                throw Error(child.Start, "This has to start on a new line.");
            }

            CheckStatement(child, startsLine, indentation, depth);
            canContinue = false;
        }
    }

    private void CheckStatement(SyntaxNode statement, bool startsLine, Indentation indentation, int depth)
    {
        if (Words.FindUnsupportedStatement(statement.Kind) is { } name)
            throw Error(statement.Start, $"{name} is not supported.");

        if (statement.Kind is not ("if_statement" or "while_statement" or "for_statement" or "function_definition"))
        {
            CheckInOneLine(statement, statement.End - 1);
            return;
        }

        if (!startsLine)
            throw Error(statement.Start, $"'{statement.Children[0].Kind}' has to start on a new line.");
        CheckBody(statement, indentation, depth);
        foreach (var clause in statement.Children)
        {
            if (clause.Kind is not ("elif_clause" or "else_clause"))
                continue;
            if (!StartsLine(clause) || Compare(clause, indentation) != 0)
                throw Error(clause.Start, $"'{clause.Children[0].Kind}' needs its own line with the same indentation as its '{statement.Children[0].Kind}'.");
            CheckBody(clause, indentation, depth);
        }
    }

    private void CheckInOneLine(SyntaxNode node, int last)
    {
        var line = LineAt(node.Start);
        if (LineAt(last) != line)
            throw Error(EndOfLine(line), "This line is not complete.");
    }

    // After the last character that is not a space or in a comment.
    private int EndOfLine(int line)
    {
        var end = m_source.StartOfLine(m_source.LineOf(m_lines[line].Start));
        for (var i = m_lines[line].Start; i < m_lines[line + 1].Start; i++)
            if (m_source.Text[i] == '#')
                while (m_source.Text[i + 1] != '\n')
                    i++;
            else if (!char.IsWhiteSpace(m_source.Text[i]))
                end = i + 1;
        return end;
    }

    private void CheckBody(SyntaxNode statement, Indentation indentation, int depth)
    {
        var body = statement.Find("consequence") ?? statement.Get("body");
        var colon = statement.Children.Last(child => child.Kind == ":" && child.Start < body.Start + 1);
        CheckInOneLine(statement, colon.Start);

        var first = body.Children.FirstOrDefault() ?? throw Error(colon.Start, "An indented block has to follow after this ':'.");
        if (!StartsLine(first))
        {
            CheckStatements(body, indentation, depth + 1, true);
            return;
        }

        if (Compare(first, indentation) <= 0)
            throw Error(colon.Start, "An indented block has to follow after this ':'.");
        if (depth + 1 >= DEEPEST_INDENTATION)
            throw Error(first.Start, $"The code is nested more than {DEEPEST_INDENTATION} levels deep.");
        CheckStatements(body, m_lines[LineAt(first.Start)].Indentation, depth + 1);
    }

    private int Compare(SyntaxNode node, Indentation indentation)
        => m_lines[LineAt(node.Start)].Indentation.CompareTo(indentation) ?? throw Error(node.Start, "The indentation mixes tabulators and spaces.");

    private ScriptCompileException Error(int position, string message) => new(message, m_source.LocationOf(position));
}
