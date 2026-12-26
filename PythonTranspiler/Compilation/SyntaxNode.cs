using Cryptex.Compiler;

namespace PythonTranspiler.Compilation;

/// <summary>The source, with the starts of its lines.</summary>
internal sealed class SourceText
{
    private readonly List<int> m_lines = [0];

    internal string Text { get; }

    internal SourceText(string text)
    {
        Text = text;
        for (var i = 0; i < text.Length; i++)
            if (text[i] == '\n')
                m_lines.Add(i + 1);
    }

    internal int StartOfLine(int line) => m_lines[line];

    /// <returns>Starts at 0.</returns>
    internal int LineOf(int position)
    {
        var index = m_lines.BinarySearch(position);
        return index >= 0 ? index : ~index - 1;
    }

    internal CodeLocation LocationOf(int position)
    {
        var line = LineOf(position);
        return new CodeLocation(line + 1, position - m_lines[line] + 1);
    }
}

/// <summary>A node of the tree that tree-sitter makes.</summary>
/// <param name="source">The source.</param>
/// <param name="kind">For example "if_statement". For a word or sign of the language it is the same as its text.</param>
/// <param name="field">What it is for its parent, for example "condition".</param>
/// <param name="isNamed">Whether it is more than a word or sign of the language.</param>
/// <param name="start">Its first character.</param>
/// <param name="end">The character after its last one.</param>
internal sealed class SyntaxNode(SourceText source, string kind, string? field, bool isNamed, int start, int end)
{
    private List<SyntaxNode>? m_children;

    internal SourceText Source { get; } = source;
    internal string Kind { get; } = kind;
    internal string? Field { get; } = field;
    internal bool IsNamed { get; } = isNamed;
    internal int Start { get; } = start;
    internal int End { get; } = end;
    internal string Text => Source.Text[Start..End];
    internal CodeLocation Location => Source.LocationOf(Start);

    /// <summary>All children, also signs.</summary>
    internal IReadOnlyList<SyntaxNode> Children => m_children ?? [];

    /// <summary>The children without signs.</summary>
    internal IEnumerable<SyntaxNode> Parts => Children.Where(child => child.IsNamed);

    internal void Add(SyntaxNode child) => (m_children ??= []).Add(child);

    internal SyntaxNode? Find(string field)
    {
        foreach (var child in Children)
            if (child.Field == field)
                return child;
        return null;
    }

    internal SyntaxNode Get(string field) => Find(field) ?? throw new InvalidOperationException($"A {Kind} without {field}.");
}
