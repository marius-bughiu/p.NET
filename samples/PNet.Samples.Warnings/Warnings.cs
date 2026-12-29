using System.Collections;
using System.Collections.Immutable;
using PNet.System;
using PNet.System.Collections;
using PNet.System.Collections.Generic;
using PNet.System.Collections.Immutable;

// Compile this sample to see the diagnostics. Never invoke the failing calls.
internal static class Warnings
{
    internal static void KnownFailures(TimeSpan duration, Index index, KeyValuePair<int, string> pair,
        DictionaryEntry entry, ImmutableArray<int> items)
    {
        _ = duration.p_ticks;
        _ = index.p_value;
        _ = pair.p_key;
        _ = pair.p_value;
        _ = entry.p_key;
        _ = entry.p_value;
        _ = items.p_array;
    }

    internal static void PublicAlternatives(TimeSpan duration, Index index, KeyValuePair<int, string> pair)
    {
        _ = duration.Ticks;
        _ = (index.Value, index.IsFromEnd);
        _ = pair.Key;
        _ = pair.Value;

        var entry = new DictionaryEntry("item", 23);
        _ = entry.Key;
        _ = entry.Value;

        var items = ImmutableArray.Create(7, 23);
        ReadOnlySpan<int> view = items.AsSpan();
        int[] copy = items.AsSpan().ToArray();
        copy[0] = 42;
        _ = view[0]; // Still 7.
    }

    internal static void WorkingMembers(List<int> list, LinkedListNode<int> node)
    {
        _ = Index.FromEnd(3).p_ToStringFromEnd();
        _ = list.p_size;
        _ = list.p_items;
        _ = node.p_item;
    }
}
