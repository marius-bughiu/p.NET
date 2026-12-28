using PNet.System;
using PNet.System.Collections.Generic;

// Compile this sample to see the diagnostics. Never invoke the failing calls.
internal static class Warnings
{
    internal static void KnownFailures(TimeSpan duration, Index index, KeyValuePair<int, string> pair)
    {
        _ = duration.p_ticks;
        _ = index.p_value;
        _ = pair.p_key;
        _ = pair.p_value;
    }

    internal static void WorkingMembers(List<int> list, LinkedListNode<int> node)
    {
        _ = Index.FromEnd(3).p_ToStringFromEnd();
        _ = list.p_size;
        _ = list.p_items;
        _ = node.p_item;
    }
}
