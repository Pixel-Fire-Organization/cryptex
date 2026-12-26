namespace Cryptex.VM.Hooks;

/// <summary>
///     The hooks that an application offers. Each registry is independent, so scripts in one process can get different
///     hooks. Register only those that a script should have.
/// </summary>
public sealed class HookRegistry
{
    private readonly Dictionary<string, Hook> m_hooks = [];

    /// <exception cref="ArgumentException">There is already a hook with that name.</exception>
    public HookRegistry Register(Hook hook)
    {
        ArgumentNullException.ThrowIfNull(hook);
        if (!m_hooks.TryAdd(hook.Signature.Name, hook))
            throw new ArgumentException($"The hook {hook.Signature.Name} is registered twice.", nameof(hook));

        return this;
    }

    /// <summary>Finds the hooks that a script declares, in the same order.</summary>
    /// <param name="declared">What the script declares.</param>
    /// <param name="problems">Every hook that is missing or different.</param>
    /// <returns><c>null</c> if there is a problem.</returns>
    internal Hook[]? Find(IReadOnlyList<HookSignature> declared, out HookProblem[] problems)
    {
        var found = new Hook[declared.Count];
        var all = new List<HookProblem>();
        for (var i = 0; i < found.Length; i++)
        {
            var hook = m_hooks.GetValueOrDefault(declared[i].Name);
            if (hook is not null && hook.Signature.Equals(declared[i]))
                found[i] = hook;
            else
                all.Add(new HookProblem(declared[i], hook?.Signature));
        }

        problems = [.. all];
        return all.Count == 0 ? found : null;
    }
}
