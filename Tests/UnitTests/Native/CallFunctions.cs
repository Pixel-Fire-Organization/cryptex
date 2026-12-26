using System.Text;

namespace Cryptex.Native.Tests;

/// <summary>The functions for hooks, with .NET types.</summary>
internal static unsafe class CallFunctions
{
    internal static Status Kind(ulong call, int argument, long element, out int kind)
    {
        int result = -1;
        delegate* unmanaged[Cdecl]<ulong, int, long, int*, Status> get = &Exports.GetArgumentKind;
        var status = get(call, argument, element, &result);
        kind = result;
        return status;
    }

    internal static Status Elements(ulong call, int argument, out long count)
    {
        long result = -1;
        delegate* unmanaged[Cdecl]<ulong, int, long*, Status> get = &Exports.GetArgumentElements;
        var status = get(call, argument, &result);
        count = result;
        return status;
    }

    internal static Status Integer(ulong call, int argument, long element, out long value)
    {
        long result = -1;
        delegate* unmanaged[Cdecl]<ulong, int, long, long*, Status> get = &Exports.GetArgumentInteger;
        var status = get(call, argument, element, &result);
        value = result;
        return status;
    }

    internal static Status Text(ulong call, int argument, long element, out string text)
    {
        long length = 0;
        var buffer = new byte[4096];
        delegate* unmanaged[Cdecl]<ulong, int, long, byte*, long, long*, Status> get = &Exports.GetArgumentText;
        Status status;
        fixed (byte* start = buffer)
            status = get(call, argument, element, start, buffer.Length, &length);
        text = Encoding.UTF8.GetString(buffer, 0, (int)length);
        return status;
    }

    internal static Status SetInteger(ulong call, long value)
    {
        delegate* unmanaged[Cdecl]<ulong, long, Status> set = &Exports.SetResultInteger;
        return set(call, value);
    }

    internal static Status SetText(ulong call, params byte[] text)
    {
        delegate* unmanaged[Cdecl]<ulong, byte*, long, Status> set = &Exports.SetResultText;
        fixed (byte* start = text)
            return set(call, start, text.Length);
    }

    internal static Status SetText(ulong call, string text) => SetText(call, Encoding.UTF8.GetBytes(text));

    internal static Status SetArray(ulong call)
    {
        delegate* unmanaged[Cdecl]<ulong, Status> set = &Exports.SetResultArray;
        return set(call);
    }

    internal static Status AddInteger(ulong call, long value)
    {
        delegate* unmanaged[Cdecl]<ulong, long, Status> add = &Exports.AddResultInteger;
        return add(call, value);
    }

    internal static Status AddText(ulong call, int kind, string text)
    {
        delegate* unmanaged[Cdecl]<ulong, int, byte*, long, Status> add = &Exports.AddResultText;
        var bytes = Encoding.UTF8.GetBytes(text);
        fixed (byte* start = bytes)
            return add(call, kind, start, bytes.Length);
    }
}
