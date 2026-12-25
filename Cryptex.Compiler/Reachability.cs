using Cryptex.Compiler.Tree;

namespace Cryptex.Compiler;

/// <summary>Tells whether a function can end without a <see cref="Return" />.</summary>
internal static class Reachability
{
    internal static bool ReachesEnd(IReadOnlyList<Statement> statements)
    {
        var hasBreak = false;
        return ReachesEnd(statements, ref hasBreak);
    }

    private static bool ReachesEnd(IReadOnlyList<Statement> statements, ref bool hasBreak)
    {
        foreach (var statement in statements)
            if (!ReachesEnd(statement, ref hasBreak))
                return false;
        return true;
    }

    /// <param name="statement">What to look at.</param>
    /// <param name="hasBreak">Set to <c>true</c> if a <see cref="Break" /> of the surrounding loop can be reached.</param>
    private static bool ReachesEnd(Statement statement, ref bool hasBreak)
    {
        Operators.EnsureStack(statement);
        switch (statement)
        {
            case Return or Exit or Continue:
                return false;
            case Break:
                hasBreak = true;
                return false;
            case Block block:
                return ReachesEnd(block.Statements, ref hasBreak);
            case If branch:
            {
                var thenEnds = ReachesEnd(branch.Then, ref hasBreak);
                var otherwiseEnds = branch.Otherwise is null || ReachesEnd(branch.Otherwise, ref hasBreak);
                return thenEnds || otherwiseEnds;
            }
            case Loop loop when IsEndless(loop.Condition):
            {
                // An endless loop only ends with a break.
                var hasOwnBreak = false;
                ReachesEnd(loop.Body, ref hasOwnBreak);
                return hasOwnBreak;
            }
            default:
                return true;
        }
    }

    private static bool IsEndless(Expression? condition)
        => condition is null || (condition is Constant { Value: { IsInteger: true } value } && !value.AsInteger().IsZero);
}
