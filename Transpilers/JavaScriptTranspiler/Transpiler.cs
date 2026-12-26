using Acornima;
using Cryptex.Compiler;
using JavaScriptTranspiler.Compilation;
using JavaScriptTranspiler.Exceptions;

namespace JavaScriptTranspiler;

public static class Transpiler
{
    /// <summary>Reads ECMAScript 2022, with <c>return</c> allowed at the top level.</summary>
    /// <exception cref="JavaScriptASTParseException">The source is not valid JavaScript.</exception>
    public static Acornima.Ast.Program Parse(string source) => Parse(source, null);

    /// <param name="hooks">Gets the hooks that comments declare.</param>
    internal static Acornima.Ast.Program Parse(string source, HookTable? hooks)
    {
        var position = Position.From(1, 0);
        var parser = new Parser(new ParserOptions
        {
            EcmaVersion = EcmaVersion.ES2022,
            AllowReturnOutsideFunction = true,
            OnToken = (in Token token) => position = token.Location.Start,
            OnComment = (in Comment comment) =>
            {
                if (comment.Kind == CommentKind.Line)
                    hooks?.Read(comment.GetContent(source), new CodeLocation(comment.Location.Start.Line, comment.Location.Start.Column + 1));
            }
        });

        try
        {
            return parser.ParseScript(source);
        }
        catch (ParseErrorException ex)
        {
            throw new JavaScriptASTParseException(ex.Description, ex.LineNumber, ex.Column + 1, ex);
        }
        catch (InsufficientExecutionStackException ex)
        {
            // Carries no position, so the last token that was read has to do.
            throw new JavaScriptASTParseException("The code is nested too deeply.", position.Line, position.Column + 1, ex);
        }
    }
}
