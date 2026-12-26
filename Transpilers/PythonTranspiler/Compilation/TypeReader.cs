using Cryptex.Compiler;

namespace PythonTranspiler.Compilation;

/// <summary>Reads type hints, such as <c>list[int] | None</c>.</summary>
internal static class TypeReader
{
    private const string SUPPORTED = "Supported are int, float, bool, str, list, None and '|' with None.";

    /// <exception cref="ScriptCompileException">The type is not supported.</exception>
    internal static TypeHint Read(SyntaxNode type)
    {
        var hint = ReadType(type, 0);
        return hint with { Text = string.Join(' ', type.Text.Split([' ', '\t', '\n'], StringSplitOptions.RemoveEmptyEntries)) };
    }

    private static TypeHint ReadType(SyntaxNode node, int depth)
    {
        // Far more than any list of lists needs.
        if (depth > 50)
            throw Unsupported(node);

        switch (node.Kind)
        {
            case "type" or "parenthesized_expression" when node.Parts.Count() == 1:
                return ReadType(node.Parts.First(), depth + 1);
            case "none":
                return new TypeHint("", null, true);
            case "identifier":
                return new TypeHint("", node.Text switch
                {
                    "int" => ValueKind.Integer,
                    "float" => ValueKind.Float,
                    "bool" => ValueKind.Boolean,
                    "str" => ValueKind.String,
                    "list" => null,
                    _ => throw Unsupported(node)
                }, false);
            // The grammar has two forms for the same.
            case "union_type" or "binary_operator" when node.Children.Any(child => child.Kind == "|") && node.Parts.ToArray() is [var left, var right]:
            {
                var (first, second) = (ReadType(left, depth + 1), ReadType(right, depth + 1));
                if (first.IsNone == second.IsNone)
                    throw Error(node, "A value can only have one type, or None. " + SUPPORTED);
                return (first.IsNone ? second : first) with { AllowsNone = true };
            }
            case "generic_type" when node.Parts.ToArray() is [{ Kind: "identifier", Text: "list" }, { Kind: "type_parameter" } parameter]
                                     && parameter.Parts.ToArray() is [var element]:
                return ListOf(ReadType(element, depth + 1));
            case "subscript" when node.Get("value") is { Kind: "identifier", Text: "list" } && node.Parts.ToArray() is [_, var element]:
                return ListOf(ReadType(element, depth + 1));
            default:
                throw Unsupported(node);
        }
    }

    // A list may always contain None, because that is no kind of its own.
    private static TypeHint ListOf(TypeHint element) => new("", element.Kind is { } kind ? ValueKind.ListOf(kind) : null, false);

    private static ScriptCompileException Unsupported(SyntaxNode node) => Error(node, $"The type '{node.Text}' is not supported. {SUPPORTED}");

    private static ScriptCompileException Error(SyntaxNode node, string message) => new(message, node.Location);
}
