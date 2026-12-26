namespace Cryptex.VM.Assembler;

/// <param name="Kind">What it is.</param>
/// <param name="Text">
///     The content of a string, the digits of a slot, the name without the point of a directive, or the message of an
///     error. For other kinds the characters as they are.
/// </param>
/// <param name="Column">Where it starts, from 1.</param>
internal readonly record struct Token(TokenKind Kind, string Text, int Column)
{
    /// <summary>How an error message names the token.</summary>
    public override string ToString() => Kind switch
    {
        TokenKind.End => "the end of the line",
        TokenKind.Slot => $"'${Text}'",
        TokenKind.Text => "a string",
        TokenKind.Directive => $"'.{Text}'",
        _ => $"'{Text}'"
    };
}
