using Cryptex.Compiler;
using Loretta.CodeAnalysis;
using Loretta.CodeAnalysis.Lua;
using Loretta.CodeAnalysis.Text;

namespace LuaTranspiler.Compilation;

/// <summary>
///     Refuses source that is nested so deeply that Loretta would run out of stack. It ends with an internal error then,
///     without a position. Lua itself has the same limit.
/// </summary>
internal static class NestingGuard
{
    private const int DEEPEST = 200;

    /// <param name="IsBlock">Whether it ends with "end" or "until", and not with a bracket.</param>
    /// <param name="Depth">The depth outside of it.</param>
    /// <param name="Waiting">The operators in front of it that wait for their right side.</param>
    private readonly record struct Level(bool IsBlock, int Depth, int Waiting);

    /// <exception cref="ScriptCompileException">The source is nested too deeply.</exception>
    internal static void Check(IReadOnlyList<SyntaxToken> tokens, SourceText text)
    {
        var levels = new Stack<Level>();
        var depth = 0;
        var waiting = 0;
        var isAfterValue = false;

        foreach (var token in tokens)
        {
            switch (token.Kind())
            {
                case SyntaxKind.OpenParenthesisToken or SyntaxKind.OpenBracketToken or SyntaxKind.OpenBraceToken:
                    Open(false);
                    break;
                case SyntaxKind.FunctionKeyword or SyntaxKind.DoKeyword or SyntaxKind.IfKeyword or SyntaxKind.RepeatKeyword:
                    Open(true);
                    break;
                case SyntaxKind.CloseParenthesisToken or SyntaxKind.CloseBracketToken or SyntaxKind.CloseBraceToken:
                    Close(false);
                    break;
                case SyntaxKind.EndKeyword or SyntaxKind.UntilKeyword:
                    Close(true);
                    break;
                case SyntaxKind.HatToken or SyntaxKind.DotDotToken or SyntaxKind.NotKeyword or SyntaxKind.HashToken or SyntaxKind.BangToken:
                    waiting++;
                    isAfterValue = false;
                    break;
                case SyntaxKind.MinusToken or SyntaxKind.TildeToken when !isAfterValue:
                    waiting++;
                    break;
                case SyntaxKind.IdentifierToken or SyntaxKind.NumericLiteralToken or SyntaxKind.StringLiteralToken
                    or SyntaxKind.NilKeyword or SyntaxKind.TrueKeyword or SyntaxKind.FalseKeyword or SyntaxKind.DotDotDotToken:
                    isAfterValue = true;
                    break;
                case SyntaxKind.DotToken or SyntaxKind.ColonToken:
                    break;
                default:
                    waiting = 0;
                    isAfterValue = false;
                    break;
            }

            if (depth + waiting > DEEPEST)
                throw new ScriptCompileException($"The code is nested more than {DEEPEST} levels deep.",
                    SourceReader.LocationOf(text.Lines.GetLinePosition(token.SpanStart)));
        }

        void Open(bool isBlock)
        {
            levels.Push(new Level(isBlock, depth, waiting));
            depth += waiting + 1;
            waiting = 0;
            isAfterValue = false;
        }

        // One that does not fit is wrong code, where the depth may only be guessed too high.
        void Close(bool isBlock)
        {
            if (levels.TryPeek(out var level) && level.IsBlock == isBlock)
            {
                levels.Pop();
                (depth, waiting) = (level.Depth, level.Waiting);
            }

            isAfterValue = true;
        }
    }
}
