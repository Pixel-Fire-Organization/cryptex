using Cryptex.VM.Hooks;

namespace Cryptex.Compiler;

/// <summary>The hooks that a script declares with comments, such as <c>// hook Player::Heal(int) -> int</c> in JavaScript.</summary>
public sealed class HookTable
{
    private const string KEYWORD = "hook ";
    private const string SEPARATOR = "::";

    private readonly Dictionary<string, HookSignature> m_hooks = [];

    public IReadOnlyList<HookSignature> Signatures => [.. m_hooks.Values];

    public HookSignature? Find(string name) => m_hooks.GetValueOrDefault(name);

    /// <summary>Reads a comment, without the characters that start it.</summary>
    /// <exception cref="ScriptCompileException">The signature is wrong, or the hook has another one already.</exception>
    public void Read(ReadOnlySpan<char> comment, CodeLocation location)
    {
        if (FindDeclaration(comment) is not { } declaration)
            return;
        if (!HookSignature.TryParse(declaration, out var signature))
            throw new ScriptCompileException($"'{declaration}' is not the signature of a hook, such as Player::Heal(int) -> int.", location);
        Add(signature, location);
    }

    /// <returns>The text after "hook", or <c>null</c> for a comment that only starts with this word.</returns>
    public static string? FindDeclaration(ReadOnlySpan<char> comment)
    {
        var text = comment.Trim();
        return text.StartsWith(KEYWORD, StringComparison.Ordinal) && text.Contains(SEPARATOR, StringComparison.Ordinal)
            ? text[KEYWORD.Length..].Trim().ToString()
            : null;
    }

    /// <exception cref="ScriptCompileException">The hook is already declared with another signature.</exception>
    public void Add(HookSignature signature, CodeLocation location)
    {
        if (!m_hooks.TryAdd(signature.Name, signature) && !m_hooks[signature.Name].Equals(signature))
            throw new ScriptCompileException($"The hook '{signature.Name}' is already declared as {m_hooks[signature.Name]}.", location);
    }
}
