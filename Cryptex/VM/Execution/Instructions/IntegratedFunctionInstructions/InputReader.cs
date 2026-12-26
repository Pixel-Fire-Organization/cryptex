using System.Text;

namespace Cryptex.VM.Execution.Instructions.IntegratedFunctionInstructions;

internal static class InputReader
{
    /// <summary>Reads a line, but stops as soon as it is too long. <c>Console.ReadLine</c> would first read all of it.</summary>
    /// <returns><c>null</c> if the line has more than <paramref name="maxLength" /> characters.</returns>
    internal static string? ReadLine(long maxLength)
    {
        var line = new StringBuilder();
        int character;
        while ((character = Console.In.Read()) >= 0 && character != '\n')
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
