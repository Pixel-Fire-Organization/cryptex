namespace Cryptex.VM.Assembler;

internal enum TokenKind
{
    /// <summary>The end of the line or a comment.</summary>
    End,
    Slot,
    Number,
    Text,

    /// <summary>A mnemonic, a label, a chunk or a hook.</summary>
    Name,

    /// <summary>A name after a point, such as <c>.chunk</c>.</summary>
    Directive,
    Comma,
    Colon,

    /// <summary>The token holds the message.</summary>
    Error
}
