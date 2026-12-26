using System.Collections.Concurrent;

namespace Cryptex.Native;

/// <summary>
///     The objects that cross as a number. No number is used twice, so an old one is noticed and does not reach another
///     object.
/// </summary>
internal static class Handles
{
    private static readonly ConcurrentDictionary<ulong, object> s_objects = new();

    private static ulong s_last;

    internal static ulong Add(object target)
    {
        var handle = Interlocked.Increment(ref s_last);
        s_objects[handle] = target;
        return handle;
    }

    internal static T? Find<T>(ulong handle) where T : class => s_objects.GetValueOrDefault(handle) as T;

    internal static void Remove(ulong handle) => s_objects.TryRemove(handle, out _);
}
