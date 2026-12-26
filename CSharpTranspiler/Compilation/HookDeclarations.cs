using Cryptex.Compiler;
using Cryptex.VM.Hooks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace CSharpTranspiler.Compilation;

/// <summary>A hook with the types of C#.</summary>
/// <param name="Result"><see cref="CSharpType.Void" /> if it has none.</param>
internal sealed record DeclaredHook(HookSignature Signature, IReadOnlyList<CSharpType> Parameters, CSharpType Result);

/// <summary>
///     The hooks that a script declares with comments: <c>// hook Player::Heal(int) -> int</c>. The VM only knows
///     whole numbers of any size and arrays of anything, so a declaration can also use the types of C#, such as
///     <c>long</c> and <c>string[]</c>.
/// </summary>
internal sealed class HookDeclarations
{
    private const string ARROW = "->";

    private readonly HookTable m_table = new();
    private readonly Dictionary<string, DeclaredHook> m_hooks = [];

    internal IReadOnlyList<HookSignature> Signatures => m_table.Signatures;

    internal DeclaredHook? Find(string name) => m_hooks.GetValueOrDefault(name);

    /// <exception cref="ScriptCompileException">A declaration is wrong, or two of them differ.</exception>
    internal static HookDeclarations Read(SyntaxNode root)
    {
        var declarations = new HookDeclarations();
        foreach (var comment in root.DescendantTrivia().Where(trivia => trivia.IsKind(SyntaxKind.SingleLineCommentTrivia)))
            if (HookTable.FindDeclaration(comment.ToString().AsSpan(2)) is { } text)
                declarations.Add(text, SourceReader.LocationOf(comment.GetLocation()));
        return declarations;
    }

    private void Add(string text, CodeLocation location)
    {
        var open = text.IndexOf('(');
        var close = text.LastIndexOf(')');
        if (open < 0 || close < open)
            throw Wrong(text, location);

        var parameters = text[(open + 1)..close];
        var types = string.IsNullOrWhiteSpace(parameters) ? [] : parameters.Split(',').Select(type => Parse(type, location)).ToArray();
        var end = text[(close + 1)..].Trim();
        if (end.Length > 0 && !end.StartsWith(ARROW, StringComparison.Ordinal))
            throw Wrong(text, location);
        var result = end.Length == 0 ? CSharpType.Void : Parse(end[ARROW.Length..], location);

        var signature = $"{text[..open]}({string.Join(", ", types.Select(NameInScript))})" + (end.Length == 0 ? "" : $" {ARROW} {NameInScript(result)}");
        if (!HookSignature.TryParse(signature, out var parsed))
            throw Wrong(text, location);
        m_table.Add(parsed, location);

        var hook = new DeclaredHook(parsed, types, result);
        if (!m_hooks.TryAdd(parsed.Name, hook) && !(m_hooks[parsed.Name].Result == result && m_hooks[parsed.Name].Parameters.SequenceEqual(types)))
            throw new ScriptCompileException($"The hook '{parsed.Name}' is already declared with other types.", location);
    }

    private static CSharpType Parse(string text, CodeLocation location)
    {
        text = text.Trim();
        const string BRACKETS = "[]";
        if (text.EndsWith(BRACKETS, StringComparison.Ordinal) && ParseSimple(text[..^BRACKETS.Length].Trim()) is { } element)
            return new ListType(element, true);
        return ParseSimple(text) ?? throw new ScriptCompileException(text == "array"
            ? "Write the type of the elements instead of 'array', such as 'int[]'."
            : $"A hook cannot have the type '{text}'. It can have int, long, BigInteger, decimal, string, and arrays of these.", location);
    }

    private static CSharpType? ParseSimple(string text) => text switch
    {
        "int" => CSharpType.Int,
        "long" => CSharpType.Long,
        "BigInteger" => CSharpType.BigInteger,
        "float" or "decimal" => CSharpType.Decimal,
        "string" => CSharpType.String,
        _ => null
    };

    private static string NameInScript(CSharpType type) => type is ListType ? "array"
        : type.IsWhole ? "int"
        : type == CSharpType.Decimal ? "float" : "string";

    private static ScriptCompileException Wrong(string text, CodeLocation location)
        => new($"'{text}' is not the signature of a hook, such as Player::Heal(int) -> int.", location);
}
