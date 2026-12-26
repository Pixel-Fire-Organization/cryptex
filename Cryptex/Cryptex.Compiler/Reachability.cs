using Cryptex.Compiler.Tree;

namespace Cryptex.Compiler;

/// <summary>Tells whether a function can end without a <see cref="Return" />.</summary>
public static class Reachability
{
    /// <summary>How the statements in a loop leave its body, other than at the end.</summary>
    private struct Leaving
    {
        public bool HasBreak;
        public bool HasContinue;
    }

    public static bool ReachesEnd(IReadOnlyList<Statement> statements)
    {
        var leaving = new Leaving();
        return ReachesEnd(statements, ref leaving);
    }

    private static bool ReachesEnd(IReadOnlyList<Statement> statements, ref Leaving leaving)
    {
        foreach (var statement in statements)
            if (!ReachesEnd(statement, ref leaving))
                return false;
        return true;
    }

    /// <param name="statement">What to look at.</param>
    /// <param name="leaving">Gets what of the surrounding loop can be reached.</param>
    private static bool ReachesEnd(Statement statement, ref Leaving leaving)
    {
        Operators.EnsureStack(statement);
        switch (statement)
        {
            case Return or Exit or Fail:
                return false;
            case Continue:
                leaving.HasContinue = true;
                return false;
            case Break:
                leaving.HasBreak = true;
                return false;
            case Block block:
                return ReachesEnd(block.Statements, ref leaving);
            case If branch:
            {
                var thenEnds = ReachesEnd(branch.Then, ref leaving);
                var otherwiseEnds = branch.Otherwise is null || ReachesEnd(branch.Otherwise, ref leaving);
                return thenEnds || otherwiseEnds;
            }
            case Loop loop:
            {
                var inner = new Leaving();
                var bodyEnds = ReachesEnd(loop.Body, ref inner);
                // An endless loop only ends with a break. The others also end where they test their condition.
                return inner.HasBreak || (!IsEndless(loop.Condition) && (loop.ChecksFirst || bodyEnds || inner.HasContinue));
            }
            default:
                return true;
        }
    }

    private static bool IsEndless(Expression? condition)
        => condition is null || (condition is Constant { Value: { IsInteger: true } value } && !value.AsInteger().IsZero);
}
