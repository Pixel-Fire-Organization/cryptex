using System.Diagnostics.CodeAnalysis;
using Cryptex.VM.Execution;

namespace Cryptex.VM.Hooks;

/// <summary>
///     The name of a hook, the kinds of its parameters and the kind of its result. As text:
///     <c>Player::Heal(int, string) -> int</c>. The types are <c>int</c>, <c>float</c>, <c>string</c> and
///     <c>array</c>. Without an arrow the hook has no result.
/// </summary>
public sealed class HookSignature : IEquatable<HookSignature>
{
    private const string SEPARATOR = "::";
    private const string ARROW = "->";

    private readonly VMValueKind[] m_parameters;
    private readonly string m_text;

    /// <param name="name">A group and a name: <c>Player::Heal</c>.</param>
    /// <param name="parameters">The kinds of the arguments.</param>
    /// <param name="result"><see cref="VMValueKind.Undefined" /> if the hook has no result.</param>
    public HookSignature(string name, IEnumerable<VMValueKind> parameters, VMValueKind result = VMValueKind.Undefined)
    {
        if (!IsName(name))
            throw new ArgumentException($"'{name}' is not a name of the form Group::Name.", nameof(name));

        m_parameters = [.. parameters];
        if (Array.Exists(m_parameters, kind => TypeName(kind) is null))
            throw new ArgumentException("A parameter must be an integer, a float, a string or an array.", nameof(parameters));
        if (result is not VMValueKind.Undefined && TypeName(result) is null)
            throw new ArgumentOutOfRangeException(nameof(result));

        Name = name;
        Result = result;
        m_text = $"{name}({string.Join(", ", m_parameters.Select(TypeName))})"
                 + (result is VMValueKind.Undefined ? "" : $" {ARROW} {TypeName(result)}");
    }

    public string Name { get; }

    public IReadOnlyList<VMValueKind> Parameters => m_parameters;

    /// <summary><see cref="VMValueKind.Undefined" /> if the hook has no result.</summary>
    public VMValueKind Result { get; }

    /// <exception cref="FormatException">The text is not a signature.</exception>
    public static HookSignature Parse(string text)
        => TryParse(text, out var signature) ? signature : throw new FormatException($"'{text}' is not the signature of a hook.");

    public static bool TryParse(string? text, [NotNullWhen(true)] out HookSignature? signature)
    {
        signature = null;
        var open = text?.IndexOf('(') ?? -1;
        var close = text?.IndexOf(')') ?? -1;
        if (open < 0 || close < open)
            return false;

        var name = text![..open].Trim();
        if (!IsName(name) || !TryParseParameters(text[(open + 1)..close], out var parameters))
            return false;

        var result = VMValueKind.Undefined;
        var end = text[(close + 1)..].Trim();
        if (end.Length > 0 && !(end.StartsWith(ARROW, StringComparison.Ordinal) && TryParseType(end[ARROW.Length..], out result)))
            return false;

        signature = new HookSignature(name, parameters, result);
        return true;
    }

    private static bool TryParseParameters(string text, out VMValueKind[] parameters)
    {
        parameters = [];
        if (string.IsNullOrWhiteSpace(text))
            return true;

        var types = text.Split(',');
        parameters = new VMValueKind[types.Length];
        for (var i = 0; i < types.Length; i++)
            if (!TryParseType(types[i], out parameters[i]))
                return false;
        return true;
    }

    private static bool TryParseType(string text, out VMValueKind kind)
    {
        kind = text.Trim() switch
        {
            "int" => VMValueKind.Integer,
            "float" => VMValueKind.Float,
            "string" => VMValueKind.String,
            "array" => VMValueKind.Array,
            _ => VMValueKind.Undefined
        };
        return kind is not VMValueKind.Undefined;
    }

    private static string? TypeName(VMValueKind kind) => kind switch
    {
        VMValueKind.Integer => "int",
        VMValueKind.Float => "float",
        VMValueKind.String => "string",
        VMValueKind.Array => "array",
        _ => null
    };

    private static bool IsName(string? text)
        => text?.Split(SEPARATOR) is [var group, var name] && IsIdentifier(group) && IsIdentifier(name);

    private static bool IsIdentifier(string text)
        => text.Length > 0 && !char.IsAsciiDigit(text[0]) && text.All(c => char.IsAsciiLetterOrDigit(c) || c == '_');

    internal bool Accepts(ReadOnlySpan<VMValue> arguments)
    {
        if (arguments.Length != m_parameters.Length)
            return false;

        for (var i = 0; i < arguments.Length; i++)
            if (arguments[i].Kind != m_parameters[i])
                return false;
        return true;
    }

    public override string ToString() => m_text;

    /// <inheritdoc />
    public bool Equals(HookSignature? other) => other is not null && m_text == other.m_text;

    /// <inheritdoc />
    public override bool Equals(object? obj) => Equals(obj as HookSignature);

    /// <inheritdoc />
    public override int GetHashCode() => m_text.GetHashCode();
}
