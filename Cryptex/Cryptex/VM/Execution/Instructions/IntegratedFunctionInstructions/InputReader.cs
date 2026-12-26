using System.Text;

namespace Cryptex.VM.Execution.Instructions.IntegratedFunctionInstructions;

internal static class InputReader
{
    /// <summary>Reads a line, but stops as soon as it is too long. <c>TextReader.ReadLine</c> would first read all of it.</summary>
    /// <param name="input">The input, which must not be at its end.</param>
    /// <param name="first">The first character of the line, which was already read.</param>
    /// <param name="maxLength">The characters that the line may have, without the line break.</param>
    /// <returns><c>null</c> if the line has more than <paramref name="maxLength" /> characters.</returns>
    internal static string? ReadLine(TextReader input, int first, long maxLength)
    {
        var line = new StringBuilder();
        var character = first;
        for (; character >= 0 && character != '\n'; character = input.Read())
        {
            // One more is allowed here, because it may be the '\r' of the line break.
            if (line.Length > maxLength)
                return null;
            line.Append((char)character);
        }

        if (character == '\n' && line.Length > 0 && line[^1] == '\r')
            line.Length--;

        return line.Length > maxLength ? null : line.ToString();
    }
}
