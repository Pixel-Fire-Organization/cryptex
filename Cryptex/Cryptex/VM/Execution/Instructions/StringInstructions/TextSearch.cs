namespace Cryptex.VM.Execution.Instructions.StringInstructions;

/// <summary>
///     Finds a text in another one. The search of .NET is fast for normal texts, but its time can grow with the product
///     of both lengths. A script could use that to block its thread for hours with one instruction.
/// </summary>
internal static class TextSearch
{
    // Up to this length the product is harmless.
    private const int SHORT_LENGTH = 64;

    /// <returns>The first position, or -1. An empty text is found at 0.</returns>
    internal static int Find(string text, string searched, ExecutorMemory memory)
    {
        if (searched.Length > text.Length)
            return -1;
        if (searched.Length <= SHORT_LENGTH)
            return text.IndexOf(searched, StringComparison.Ordinal);

        var tableBytes = (long)searched.Length * sizeof(int);
        memory.Charge(tableBytes);
        var position = FindLong(text, searched);
        memory.Charge(-tableBytes);
        return position;
    }

    // Knuth-Morris-Pratt: never goes back in the text, so the time grows only with the sum of the lengths.
    private static int FindLong(string text, string searched)
    {
        // For each position: how many characters before and including it are also a start of the searched text.
        var starts = new int[searched.Length];
        for (int i = 1, length = 0; i < searched.Length; i++)
        {
            while (length > 0 && searched[i] != searched[length])
                length = starts[length - 1];
            if (searched[i] == searched[length])
                length++;
            starts[i] = length;
        }

        for (int i = 0, matched = 0; i < text.Length; i++)
        {
            while (matched > 0 && text[i] != searched[matched])
                matched = starts[matched - 1];
            if (text[i] == searched[matched])
                matched++;
            if (matched == searched.Length)
                return i - matched + 1;
        }

        return -1;
    }
}
