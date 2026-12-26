using System.Runtime.InteropServices;
using Cryptex.Compiler;

namespace PythonTranspiler.Compilation;

/// <summary>Calls tree-sitter, which is written in C. See the folder Native.</summary>
internal static unsafe partial class NativeParser
{
    private const string LIBRARY = "cryptex_python";

    [Flags]
    private enum NodeFlags
    {
        IsNamed = 1,
        IsMissing = 2,
        IsError = 4
    }

    private enum Status
    {
        Ok = 0,
        Error = 1
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly struct NativeNode
    {
        public readonly int Kind;
        public readonly int Field;
        public readonly int Start;
        public readonly int End;
        public readonly int Depth;
        public readonly NodeFlags Flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeResult
    {
        public NativeNode* Nodes;
        public int Count;
        public int ErrorRow;
        public int ErrorColumn;
        public int ColonFits;
    }

    /// <summary>Where the last token ends that fits, if the source is wrong.</summary>
    /// <param name="Position">The character after it.</param>
    /// <param name="ColonFits">Whether a colon could follow.</param>
    internal readonly record struct Failure(int Position, bool ColonFits);

    private static readonly string[] s_kinds = ReadNames(cryptex_python_kind_count(), &cryptex_python_kind_name);
    // Number 0 stands for no field.
    private static readonly string[] s_fields = ReadNames(cryptex_python_field_count() + 1, &cryptex_python_field_name);

    /// <param name="text">The source, for the nodes of the tree.</param>
    /// <param name="source">What is parsed. Has the same length.</param>
    /// <param name="failure">What is wrong.</param>
    /// <returns>The root of the tree, or <c>null</c> if the source is wrong.</returns>
    /// <exception cref="PlatformNotSupportedException">There is no parser for this platform.</exception>
    internal static SyntaxNode? Parse(SourceText text, string source, out Failure failure)
    {
        try
        {
            return ParseNative(text, source, out failure);
        }
        // The first call can also be the one that fills the static fields.
        catch (Exception ex) when (((ex as TypeInitializationException)?.InnerException ?? ex) is DllNotFoundException or BadImageFormatException)
        {
            throw new PlatformNotSupportedException(
                $"Python scripts cannot be compiled on this platform ({RuntimeInformation.RuntimeIdentifier}), because its parser is missing.", ex);
        }
    }

    private static SyntaxNode? ParseNative(SourceText text, string source, out Failure failure)
    {
        failure = default;
        fixed (char* characters = source)
        {
            NativeResult result;
            var status = cryptex_python_parse(characters, source.Length, &result);
            try
            {
                switch (status)
                {
                    case Status.Ok:
                        return BuildTree(text, new ReadOnlySpan<NativeNode>(result.Nodes, result.Count));
                    case Status.Error:
                        failure = new Failure(FindPosition(source, result.ErrorRow, result.ErrorColumn), result.ColonFits != 0);
                        return null;
                    default:
                        throw new ScriptCompileException("The source is too large or takes too long to read.", new CodeLocation(1, 1));
                }
            }
            finally
            {
                cryptex_python_free(result.Nodes);
            }
        }
    }

    private static int FindPosition(string source, int row, int column)
    {
        var start = 0;
        for (; row > 0; row--)
            start = source.IndexOf('\n', start) + 1;
        return Math.Min(start + column, source.Length);
    }

    // Without recursion, because the source decides how deep the tree is.
    private static SyntaxNode BuildTree(SourceText text, ReadOnlySpan<NativeNode> nodes)
    {
        var path = new List<SyntaxNode>();
        foreach (var native in nodes)
        {
            var node = new SyntaxNode(text, s_kinds[native.Kind], native.Field == 0 ? null : s_fields[native.Field],
                (native.Flags & NodeFlags.IsNamed) != 0, native.Start, native.End);
            path.RemoveRange(native.Depth, path.Count - native.Depth);
            if (path.Count > 0)
                path[^1].Add(node);
            path.Add(node);
        }

        return path[0];
    }

    private static string[] ReadNames(int count, delegate*<int, byte*> read)
    {
        var names = new string[count];
        for (var i = 0; i < count; i++)
            names[i] = Marshal.PtrToStringUTF8((nint)read(i)) ?? "";
        return names;
    }

    [LibraryImport(LIBRARY)]
    private static partial Status cryptex_python_parse(char* source, int length, NativeResult* result);

    [LibraryImport(LIBRARY)]
    private static partial void cryptex_python_free(NativeNode* nodes);

    [LibraryImport(LIBRARY)]
    private static partial int cryptex_python_kind_count();

    [LibraryImport(LIBRARY)]
    private static partial byte* cryptex_python_kind_name(int kind);

    [LibraryImport(LIBRARY)]
    private static partial int cryptex_python_field_count();

    [LibraryImport(LIBRARY)]
    private static partial byte* cryptex_python_field_name(int field);
}
