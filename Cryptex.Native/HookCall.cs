using System.Globalization;
using System.Numerics;
using Cryptex.VM.Execution;

namespace Cryptex.Native;

/// <summary>The arguments and the result of a hook while it runs.</summary>
internal sealed class HookCall(VMValue[] arguments, VMValueKind resultKind)
{
    // Copying an array takes time, so not for each element.
    private readonly VMValue[]?[] m_arrays = new VMValue[]?[arguments.Length];
    private readonly int m_thread = Environment.CurrentManagedThreadId;

    private VMValue m_result;
    private List<VMValue>? m_elements;

    internal bool IsOnItsThread => m_thread == Environment.CurrentManagedThreadId;

    internal int Count => arguments.Length;

    internal VMValue Result => m_elements is null ? m_result : VMValue.FromArray(m_elements.ToArray());

    internal Status Find(int argument, long element, out VMValue value)
    {
        value = default;
        if (argument < 0 || argument >= arguments.Length)
            return Status.InvalidArgument;

        value = arguments[argument];
        if (element == -1)
            return Status.Ok;

        var status = GetArray(argument, out var elements);
        if (status is not Status.Ok)
            return status;
        if (element < 0 || element >= elements.Length)
            return Status.InvalidArgument;

        value = elements[element];
        return Status.Ok;
    }

    internal Status GetArray(int argument, out VMValue[] elements)
    {
        elements = [];
        if (argument < 0 || argument >= arguments.Length)
            return Status.InvalidArgument;
        if (!arguments[argument].IsArray)
            return Status.WrongKind;

        elements = m_arrays[argument] ??= arguments[argument].AsArray();
        return Status.Ok;
    }

    internal Status SetResult(VMValue value)
    {
        if (value.Kind != resultKind)
            return Status.WrongKind;

        m_result = value;
        return Status.Ok;
    }

    internal Status SetResult(string text)
    {
        var status = Parse(resultKind, text, out var value);
        return status is Status.Ok ? SetResult(value) : status;
    }

    internal Status StartArray()
    {
        if (resultKind is not VMValueKind.Array)
            return Status.WrongKind;

        m_elements = [];
        return Status.Ok;
    }

    internal Status Add(VMValue value)
    {
        if (m_elements is null || (m_elements.Count > 0 && m_elements[0].Kind != value.Kind))
            return Status.WrongKind;

        m_elements.Add(value);
        return Status.Ok;
    }

    internal static Status Parse(VMValueKind kind, string text, out VMValue value)
    {
        value = default;
        switch (kind)
        {
            case VMValueKind.String:
                value = VMValue.FromString(text);
                return Status.Ok;
            case VMValueKind.Integer when BigInteger.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var integer):
                value = VMValue.FromInteger(integer);
                return Status.Ok;
            case VMValueKind.Float when decimal.TryParse(text, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out var number):
                value = VMValue.FromFloat(number);
                return Status.Ok;
            case VMValueKind.Integer or VMValueKind.Float:
                return Status.InvalidArgument;
            default:
                return Status.WrongKind;
        }
    }
}
