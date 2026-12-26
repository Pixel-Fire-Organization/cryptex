using System.Text;

namespace Cryptex.Cli;

/// <summary>File access whose failures are messages for the user.</summary>
internal static class Files
{
    private static readonly UTF8Encoding s_encoding = new(false);

    internal static byte[] ReadBytes(string path) => Try(path, () => File.ReadAllBytes(path));

    internal static string ReadText(string path) => Try(path, () => File.ReadAllText(path, s_encoding));

    internal static long GetSize(string path) => Try(path, () => new FileInfo(path).Length);

    internal static void WriteBytes(string path, byte[] data) => Try(path, () =>
    {
        File.WriteAllBytes(path, data);
        return true;
    });

    internal static void WriteText(string path, string text) => WriteBytes(path, s_encoding.GetBytes(text));

    internal static StreamWriter OpenLog(string path)
        => Try(path, () => new StreamWriter(path, append: true, s_encoding) { AutoFlush = true });

    private static T Try<T>(string path, Func<T> action)
    {
        try
        {
            return action();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            throw new ToolException(ExitCodes.FILE_ERROR, $"{path}: {ex.Message}");
        }
    }
}
