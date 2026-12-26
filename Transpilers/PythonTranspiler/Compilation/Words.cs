namespace PythonTranspiler.Compilation;

/// <summary>Names of the language for messages.</summary>
internal static class Words
{
    // What the grammar reads as a name in some places, although it never can be one.
    private static readonly HashSet<string> s_keywords =
    [
        "False", "None", "True", "and", "as", "assert", "async", "await", "break", "class", "continue", "def", "del", "elif", "else", "except",
        "finally", "for", "from", "global", "if", "import", "in", "is", "lambda", "nonlocal", "not", "or", "pass", "raise", "return", "try",
        "while", "with", "yield"
    ];

    private static readonly Dictionary<string, string> s_statements = new()
    {
        ["assert_statement"] = "'assert'",
        ["class_definition"] = "'class'",
        ["decorated_definition"] = "A decorator",
        ["delete_statement"] = "'del'",
        ["exec_statement"] = "'exec'",
        ["future_import_statement"] = "'from ... import'",
        ["global_statement"] = "'global'",
        ["import_from_statement"] = "'from ... import'",
        ["match_statement"] = "'match'",
        ["nonlocal_statement"] = "'nonlocal'",
        ["print_statement"] = "'print' without brackets",
        ["raise_statement"] = "'raise'",
        ["try_statement"] = "'try'",
        ["type_alias_statement"] = "'type'",
        ["with_statement"] = "'with'"
    };

    private static readonly Dictionary<string, string> s_expressions = new()
    {
        ["await"] = "'await'",
        ["dictionary"] = "A dict",
        ["dictionary_comprehension"] = "A dict",
        ["dictionary_splat"] = "'**' in front of a value",
        ["dictionary_splat_pattern"] = "'**' in front of a name",
        ["ellipsis"] = "'...'",
        ["expression_list"] = "A tuple",
        ["generator_expression"] = "A generator",
        ["lambda"] = "'lambda'",
        ["list_pattern"] = "Taking a list apart",
        ["list_splat"] = "'*' in front of a value",
        ["list_splat_pattern"] = "'*' in front of a name",
        ["named_expression"] = "':='",
        ["pattern_list"] = "Taking a value apart",
        ["set"] = "A set",
        ["set_comprehension"] = "A set",
        ["tuple"] = "A tuple",
        ["tuple_pattern"] = "Taking a value apart",
        ["yield"] = "'yield'"
    };

    internal static bool IsKeyword(string name) => s_keywords.Contains(name);

    internal static string? FindUnsupportedStatement(string kind) => s_statements.GetValueOrDefault(kind);

    internal static string DescribeExpression(string kind) => s_expressions.GetValueOrDefault(kind, $"A {kind.Replace('_', ' ')}");
}
