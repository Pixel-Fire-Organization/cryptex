using Cryptex.Compiler;
using Cryptex.Compiler.Tree;

namespace PythonTranspiler.Compilation;

/// <summary>
///     Finds all variables of a function, or of the code outside of all functions. In Python, a name that gets a value
///     anywhere in a function is a variable of the whole function.
/// </summary>
internal static class VariableFinder
{
    /// <param name="statements">The statements of the function.</param>
    /// <param name="variables">Gets the variables. Contains the parameters already.</param>
    /// <exception cref="ScriptCompileException">A variable has two different type hints.</exception>
    internal static void Find(IEnumerable<SyntaxNode> statements, Dictionary<string, VariableSymbol> variables)
    {
        // First the hints, because a variable is made with its kind.
        var assignments = Walk(statements).ToArray();
        Dictionary<string, TypeHint> hints = [];
        foreach (var node in assignments)
        {
            if (node.Kind != "assignment" || node.Find("type") is not { } type || node.Get("left") is not { Kind: "identifier" } name)
                continue;

            var hint = TypeReader.Read(type);
            var known = hints.GetValueOrDefault(name.Text) ?? variables.GetValueOrDefault(name.Text)?.Hint;
            if (known is not null && known.Text != hint.Text)
                throw Error(type, $"'{name.Text}' is already declared as {known.Text}.");
            if (known is null && variables.ContainsKey(name.Text))
                throw Error(type, $"'{name.Text}' is a parameter, so its type hint belongs in the brackets.");
            hints[name.Text] = hint;
        }

        foreach (var node in assignments)
        foreach (var target in TargetsOf(node.Get("left")))
        {
            if (!variables.TryGetValue(target.Text, out var variable))
            {
                var hint = hints.GetValueOrDefault(target.Text);
                variable = new VariableSymbol(new Variable(target.Text, hint?.Kind), hint);
                variables.Add(target.Text, variable);
            }

            variable.AssignmentCount++;
        }
    }

    internal static IReadOnlyList<SyntaxNode> FindReturns(IEnumerable<SyntaxNode> statements)
        => [.. AllStatements(statements).Where(statement => statement.Kind == "return_statement")];

    private static IEnumerable<SyntaxNode> TargetsOf(SyntaxNode target) => target.Kind switch
    {
        "identifier" => [target],
        "pattern_list" or "tuple_pattern" or "list_pattern" => target.Parts.Where(part => part.Kind == "identifier"),
        _ => []
    };

    /// <returns>Everything that gives a variable a value: assignments and loops.</returns>
    private static IEnumerable<SyntaxNode> Walk(IEnumerable<SyntaxNode> statements)
    {
        foreach (var statement in AllStatements(statements))
            if (statement.Kind == "for_statement")
                yield return statement;
            else if (statement.Kind == "expression_statement")
                for (var node = statement.Parts.FirstOrDefault(); node is { Kind: "assignment" or "augmented_assignment" }; node = node.Find("right"))
                    yield return node;
    }

    // Also those in blocks, but not those in functions. LayoutCheck limits the depth.
    private static IEnumerable<SyntaxNode> AllStatements(IEnumerable<SyntaxNode> statements)
    {
        foreach (var statement in statements)
        {
            yield return statement;
            if (statement.Kind is not ("if_statement" or "elif_clause" or "else_clause" or "while_statement" or "for_statement"))
                continue;
            foreach (var part in statement.Parts)
            foreach (var inner in AllStatements(part.Kind == "block" ? part.Parts : part.Kind is "elif_clause" or "else_clause" ? [part] : []))
                yield return inner;
        }
    }

    private static ScriptCompileException Error(SyntaxNode node, string message) => new(message, node.Location);
}
