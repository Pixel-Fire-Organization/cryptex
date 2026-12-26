using Cryptex.Compiler;

namespace PythonTranspiler.Compilation;

/// <summary>Reads Python with tree-sitter, and refuses what is wrong.</summary>
internal static class SourceReader
{
    private static readonly HashSet<string> s_wordsWithColon = ["if", "elif", "else", "while", "for", "def", "class", "with", "try", "except", "finally"];

    /// <param name="source">The source.</param>
    /// <param name="comments">Gets the comments, which are not in the tree.</param>
    /// <returns>The root of the tree.</returns>
    /// <exception cref="ScriptCompileException">The source is not valid Python.</exception>
    internal static SyntaxNode Read(string source, out IReadOnlyList<(string Text, CodeLocation Location)> comments)
    {
        source = source.Replace("\r\n", "\n").Replace('\r', '\n');
        // Allowed at the start of a file, and not a part of the first line.
        if (source.StartsWith('\uFEFF'))
            source = source[1..];
        var text = new SourceText(source);
        if (source.IndexOf('\0') is >= 0 and var zero)
            throw new ScriptCompileException("The source contains the character 0.", text.LocationOf(zero));

        var cleaner = new SourceCleaner(source);
        var root = NativeParser.Parse(text, cleaner.Result, out var failure) ?? throw Describe(text, failure);
        if (cleaner.OpenText is { } open)
            throw new ScriptCompileException("This text has no end.", text.LocationOf(open));
        LayoutCheck.Check(root);
        comments = [.. cleaner.Comments.Select(comment => (source[comment], text.LocationOf(comment.Start.Value)))];
        return root;
    }

    private static ScriptCompileException Describe(SourceText text, NativeParser.Failure failure)
    {
        var source = text.Text;
        var end = failure.Position;
        var lineStart = text.StartOfLine(text.LineOf(end));
        var state = LexicalState.At(source, end);
        if (state.String is { } start)
            return new ScriptCompileException("This text has no end.", text.LocationOf(start));

        // The next token.
        var position = end;
        var hasNewLine = false;
        while (position < source.Length && (source[position] is ' ' or '\t' or '\f' or '\n' or '#' or '\\'))
        {
            if (source[position] == '\n')
                hasNewLine = true;
            else if (source[position] == '\\' && !source.AsSpan(position).StartsWith("\\\n"))
                return new ScriptCompileException("Only the end of the line can follow after '\\'.", text.LocationOf(position));
            else if (source[position] == '\\')
                position++;
            else if (source[position] == '#')
                while (position + 1 < source.Length && source[position + 1] != '\n')
                    position++;
            position++;
        }

        if (hasNewLine || position >= source.Length)
        {
            if (state.Bracket is { } bracket)
                return new ScriptCompileException($"This '{source[bracket]}' is not closed.", text.LocationOf(bracket));
            if (failure.ColonFits && s_wordsWithColon.Contains(FirstWord(source, lineStart)))
                return new ScriptCompileException("A ':' is missing.", text.LocationOf(end));
            if (hasNewLine && end > lineStart)
                return new ScriptCompileException("This line is not complete.", text.LocationOf(end));
            if (position >= source.Length)
                return new ScriptCompileException("The code is not complete.", text.LocationOf(end));
        }

        var next = Token(source, position);
        var column = position - text.StartOfLine(text.LineOf(position));
        if (state.Bracket is null && hasNewLine && column > 0)
            return new ScriptCompileException("This line is indented, but nothing above it needs that.", text.LocationOf(position));
        return new ScriptCompileException($"'{next}' is not expected here.", text.LocationOf(position));
    }

    private static string FirstWord(string source, int position)
    {
        while (position < source.Length && source[position] is ' ' or '\t' or '\f')
            position++;
        return position < source.Length ? Token(source, position) : "";
    }

    private static string Token(string source, int position)
    {
        var end = position;
        while (end < source.Length && (char.IsLetterOrDigit(source[end]) || source[end] == '_'))
            end++;
        if (end == position)
            end += char.IsHighSurrogate(source[position]) && position + 1 < source.Length ? 2 : 1;
        return source[position..end];
    }
}
