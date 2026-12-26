using Cryptex.Compiler;
using Cryptex.VM.Hooks;

namespace JavaScriptTranspiler.Compilation;

/// <summary>The hooks that a script declares with comments: <c>// hook Player::Heal(int) -> int</c>.</summary>
internal sealed class HookTable
{
    private const string KEYWORD = "hook ";
    private const string SEPARATOR = "::";

    private readonly Dictionary<string, HookSignature> m_hooks = [];

    internal IReadOnlyList<HookSignature> Signatures => [.. m_hooks.Values];

    internal HookSignature? Find(string name) => m_hooks.GetValueOrDefault(name);

    /// <summary>Reads a comment. One that only starts with the word "hook" is no declaration.</summary>
    /// <exception cref="ScriptCompileException">The signature is wrong, or the hook has another one already.</exception>
    internal void Read(ReadOnlySpan<char> comment, CodeLocation location)
    {
        var text = comment.Trim();
        if (!text.StartsWith(KEYWORD, StringComparison.Ordinal) || !text.Contains(SEPARATOR, StringComparison.Ordinal))
            return;

        var declaration = text[KEYWORD.Length..].Trim().ToString();
        if (!HookSignature.TryParse(declaration, out var signature))
            throw new ScriptCompileException($"'{declaration}' is not the signature of a hook, such as Player::Heal(int) -> int.", location);
        if (!m_hooks.TryAdd(signature.Name, signature) && !m_hooks[signature.Name].Equals(signature))
            throw new ScriptCompileException($"The hook '{signature.Name}' is already declared as {m_hooks[signature.Name]}.", location);
    }
}
