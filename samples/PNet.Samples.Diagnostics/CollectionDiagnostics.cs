using System.Reflection;
using PNet.System.Collections.Generic;

internal readonly record struct Snapshot(int ListCount, int LiveEntries, int? ReusableSlots);

internal static class CollectionDiagnostics
{
    public static Snapshot WithReflection(List<int> list, Dictionary<string, int> map) =>
        Observe(list, map, () => (Read(list, "_size"), Read(map, "_count"), Read(map, "_freeCount")));

    public static Snapshot WithPNet(List<int> list, Dictionary<string, int> map) =>
        Observe(list, map, () => (list.p_size, map.p_count, map.p_freeCount));

    private static int Read<T>(T instance, string name)
    {
        var field = typeof(T).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
        return field?.GetValue(instance) is int value
            ? value
            : throw new MissingFieldException(typeof(T).FullName, name);
    }

    // Keep private reads inside the delegate so binding failures happen inside the try.
    internal static Snapshot Observe(List<int> list, Dictionary<string, int> map,
        Func<(int Size, int Slots, int Free)> read)
    {
        var counts = new Snapshot(list.Count, map.Count, null);
        try
        {
            var (size, slots, free) = read();
            if (size == counts.ListCount && free >= 0 && slots >= free && slots - free == counts.LiveEntries)
                return new Snapshot(size, slots - free, free);
        }
        catch (MemberAccessException)
        {
            // A missing or inaccessible field leaves only the public counts available.
        }

        return counts;
    }
}
