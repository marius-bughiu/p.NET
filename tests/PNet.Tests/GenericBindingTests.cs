using System.Collections.ObjectModel;
using PNet.Compatibility;
using PNet.System.Collections.Generic;
using PNet.System.Collections.ObjectModel;
using Xunit;

namespace PNet.Tests;

public class GenericBindingTests
{
    [Fact]
    public void Node_field_returns_the_original_storage()
    {
        VerifyNode(7, 23);
        VerifyNode("first", "second");
    }

    private static void VerifyNode<T>(T before, T after)
    {
        var node = new LinkedListNode<T>(before);
        ref var item = ref node.p_item;
        Assert.Equal(before, item);
        item = after;
        Assert.Equal(after, node.Value);
        node.Value = before;
        Assert.Equal(before, item);
    }

    [Fact]
    public void Collection_method_accepts_value_and_reference_elements()
    {
        var numbers = new Collection<int> { 7 };
        numbers.p_SetItem(0, 23);
        Assert.Equal(23, Assert.Single(numbers));
        Assert.Throws<ArgumentOutOfRangeException>(() => numbers.p_SetItem(1, 42));
        Assert.Equal(23, Assert.Single(numbers));

        var words = new Collection<string> { "first" };
        words.p_SetItem(0, "second");
        Assert.Equal("second", Assert.Single(words));
    }

    [Fact]
    public void List_array_and_scalar_fields_agree_with_public_access()
    {
        var list = new List<int> { 7, 23 };
        Assert.Equal(list.Count, list.p_size);
        Assert.Equal(list[0], list.p_items[0]);
        list[1] = 42;
        Assert.Equal(list[1], list.p_items[1]);
    }

    [Fact]
    public void Compatibility_report_keeps_generic_targets_and_public_signatures()
    {
        var surface = AccessorSurface.Inspect([
            typeof(LinkedListNode_1_PrivateExtensions),
            typeof(Collection_1_PrivateExtensions)
        ]);
        Assert.Empty(surface.Missing);
        Assert.Contains("Field item<T>():T&", surface.Manifest);
        Assert.Contains("public get_p_item<T>():T&", surface.Manifest);
        Assert.Contains("Method SetItem<T>(System.Int32 index,T item):System.Void", surface.Manifest);
        Assert.Contains("public p_SetItem<T>(System.Int32 index,T item):System.Void", surface.Manifest);
    }
}
