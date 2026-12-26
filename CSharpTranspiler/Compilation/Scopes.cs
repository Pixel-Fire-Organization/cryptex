using Cryptex.Compiler;
using Cryptex.Compiler.Tree;
using Microsoft.CodeAnalysis;

namespace CSharpTranspiler.Compilation;

/// <summary>A name inside of a method.</summary>
internal sealed class Local(string name)
{
    internal string Name { get; } = name;

    /// <summary><c>null</c> above the declaration, and for a constant.</summary>
    internal Variable? Variable { get; set; }

    internal CSharpType? Type { get; set; }

    /// <summary>The value of a <c>const</c>.</summary>
    internal Value? Constant { get; set; }

    /// <summary>Why it cannot be changed, or <c>null</c> if it can.</summary>
    internal string? Protection { get; set; }

    internal bool IsDeclared => Variable is not null || Constant is not null;
}

/// <summary>The names that a method can use.</summary>
/// <param name="outer">The constants around the method, or <c>null</c>.</param>
internal sealed class Scopes(IReadOnlyDictionary<string, Local>? outer)
{
    private readonly List<Dictionary<string, Local>> m_scopes = [];

    internal IReadOnlyDictionary<string, Local> Outermost => m_scopes[0];

    internal bool IsOutermost => m_scopes.Count == 1;

    /// <param name="names">
    ///     All names that the new scope declares. C# reserves them in all of it, also above the declaration.
    /// </param>
    /// <exception cref="ScriptCompileException">C# does not allow a name twice, also not in a scope around it.</exception>
    internal void Enter(IEnumerable<SyntaxToken> names)
    {
        m_scopes.Add([]);
        foreach (var name in names)
        {
            var text = name.ValueText;
            if (m_scopes.Exists(scope => scope.ContainsKey(text)))
                throw new ScriptCompileException($"The name '{text}' is already used here or in a scope around it.", SourceReader.LocationOf(name.GetLocation()));
            m_scopes[^1].Add(text, new Local(text));
        }
    }

    internal void Leave() => m_scopes.RemoveAt(m_scopes.Count - 1);

    internal Local? Find(string name)
    {
        for (var i = m_scopes.Count - 1; i >= 0; i--)
            if (m_scopes[i].TryGetValue(name, out var local))
                return local;
        return outer?.GetValueOrDefault(name);
    }

    /// <summary>Whether the name belongs to the code around the method.</summary>
    internal bool IsOuter(Local local) => outer?.GetValueOrDefault(local.Name) == local;
}
