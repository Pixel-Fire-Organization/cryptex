namespace Cryptex.VM.Hooks;

/// <summary>A hook that a script needs and the application does not offer.</summary>
/// <param name="Declared">What the script declares.</param>
/// <param name="Registered">The hook with the same name, or <c>null</c> if there is none.</param>
public sealed record HookProblem(HookSignature Declared, HookSignature? Registered)
{
    public override string ToString() => Registered is null
        ? $"The hook {Declared} does not exist."
        : $"The script needs the hook {Declared}, but the application has {Registered}.";
}
