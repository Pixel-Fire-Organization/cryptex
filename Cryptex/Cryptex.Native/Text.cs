using System.Text;

namespace Cryptex.Native;

/// <summary>UTF-8 text in the memory of the caller.</summary>
internal static unsafe class Text
{
    private static readonly UTF8Encoding s_strict = new(false, true);

    /// <returns><c>false</c> if this is not valid UTF-8.</returns>
    internal static bool TryRead(byte* text, long length, out string result)
    {
        result = "";
        if (length is < 0 or > int.MaxValue || (text is null && length > 0))
            return false;

        try
        {
            result = s_strict.GetString(new ReadOnlySpan<byte>(text, (int)length));
            return true;
        }
        catch (DecoderFallbackException)
        {
            return false;
        }
    }

    /// <summary>Writes the text and a 0 after it, or only the length if there is not enough space.</summary>
    internal static Status Write(string text, byte* buffer, long capacity, long* length)
    {
        if (length is null || capacity < 0 || (buffer is null && capacity > 0))
            return Status.InvalidArgument;

        // Half of a surrogate pair, which a script can make, becomes U+FFFD.
        var needed = Encoding.UTF8.GetByteCount(text);
        *length = needed;
        if (capacity <= needed)
            return Status.BufferTooSmall;

        Encoding.UTF8.GetBytes(text, new Span<byte>(buffer, needed));
        buffer[needed] = 0;
        return Status.Ok;
    }
}
