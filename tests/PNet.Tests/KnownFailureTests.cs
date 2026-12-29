using System.Collections;
using System.Collections.Immutable;
using System.Reflection;
using PNet.System;
using PNet.System.Collections;
using PNet.System.Collections.Generic;
using PNet.System.Collections.Immutable;
using Xunit;

namespace PNet.Tests;

public class KnownFailureTests
{
    // Remove a warning and its reproduction together when the call works.
#pragma warning disable PNET0001
    [Fact]
    public void TimeSpan_ticks_fails_to_bind()
    {
        var duration = TimeSpan.FromTicks(123);
        Assert.Throws<BadImageFormatException>(() => duration.p_ticks);
    }

    [Fact]
    public void Index_field_fails_to_bind()
    {
        var index = Index.FromEnd(3);
        Assert.Throws<BadImageFormatException>(() => index.p_value);
    }

    [Fact]
    public void KeyValuePair_fields_fail_to_bind()
    {
        var pair = KeyValuePair.Create(7, "demo");
        Assert.Throws<BadImageFormatException>(() => pair.p_key);
        Assert.Throws<BadImageFormatException>(() => pair.p_value);
    }

    [Fact]
    public void DictionaryEntry_fields_fail_to_bind()
    {
        var entry = new DictionaryEntry("item", 23);
        Assert.Throws<BadImageFormatException>(() => entry.p_key);
        Assert.Throws<BadImageFormatException>(() => entry.p_value);
        Assert.Equal("item", entry.Key);
        Assert.Equal(23, entry.Value);
    }

    [Fact]
    public void ImmutableArray_field_fails_to_bind_for_value_and_reference_elements()
    {
        var items = ImmutableArray.Create(7, 23);
        var words = ImmutableArray.Create("first", "second");
        Assert.Throws<BadImageFormatException>(() => items.p_array);
        Assert.Throws<BadImageFormatException>(() => words.p_array);

        var copy = items.AsSpan().ToArray();
        copy[0] = 42;
        Assert.Equal(7, items.AsSpan()[0]);
        Assert.Equal("first", words.AsSpan()[0]);
    }
#pragma warning restore PNET0001

    private const string OriginalVersions = "10.0.5, 10.0.10 and 10.0.16";
    private const string CollectionVersions = "10.0.9, 10.0.10 and 10.0.15";

    [Theory]
    [InlineData(typeof(TimeSpan_PrivateExtensions), "p_ticks", OriginalVersions, "Read TimeSpan.Ticks as `duration.Ticks`.")]
    [InlineData(typeof(Index_PrivateExtensions), "p_value", OriginalVersions,
        "Read Index.Value and Index.IsFromEnd as `(index.Value, index.IsFromEnd)` for the logical position and direction.")]
    [InlineData(typeof(KeyValuePair_2_PrivateExtensions), "p_key", OriginalVersions, "Read KeyValuePair.Key as `pair.Key`.")]
    [InlineData(typeof(KeyValuePair_2_PrivateExtensions), "p_value", OriginalVersions, "Read KeyValuePair.Value as `pair.Value`.")]
    [InlineData(typeof(DictionaryEntry_PrivateExtensions), "p_key", CollectionVersions, "Read DictionaryEntry.Key as `entry.Key`.")]
    [InlineData(typeof(DictionaryEntry_PrivateExtensions), "p_value", CollectionVersions, "Read DictionaryEntry.Value as `entry.Value`.")]
    [InlineData(typeof(ImmutableArray_1_PrivateExtensions), "p_array", CollectionVersions,
        "Use `items.AsSpan()` for a read-only view or `items.AsSpan().ToArray()` for a copy.")]
    public void Warning_suggests_the_matching_public_read(Type extensions, string member, string versions, string suggestion)
    {
        var property = Assert.Single(extensions.GetNestedTypes().SelectMany(t => t.GetProperties()),
            p => p.Name == member);
        var warning = property.GetCustomAttribute<ObsoleteAttribute>();
        Assert.NotNull(warning);
        Assert.Equal("PNET0001", warning.DiagnosticId);
        Assert.False(warning.IsError);
        Assert.Equal("This wrapper passes a struct by value, but UnsafeAccessor requires ref. " +
            $"It throws BadImageFormatException on .NET {versions}. {suggestion}", warning.Message);
    }

    [Fact]
    public void Only_reviewed_extension_members_warn()
    {
        // C# 14 puts extension declarations on nested types, separate from the
        // static implementations checked by the compatibility manifest.
        var library = typeof(TimeSpan_PrivateExtensions).Assembly;
        var warned = library.GetExportedTypes()
            .Where(t => t.IsNestedPublic)
            .SelectMany(t => t.GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            .Where(m => m.Name.StartsWith("p_", StringComparison.Ordinal))
            .Where(m => m.GetCustomAttribute<ObsoleteAttribute>()?.DiagnosticId == "PNET0001")
            .Select(m => $"{m.DeclaringType!.DeclaringType!.Name}.{m.Name}")
            .Order(StringComparer.Ordinal);

        Assert.Equal([
            "DictionaryEntry_PrivateExtensions.p_key",
            "DictionaryEntry_PrivateExtensions.p_value",
            "ImmutableArray_1_PrivateExtensions.p_array",
            "Index_PrivateExtensions.p_value",
            "KeyValuePair_2_PrivateExtensions.p_key",
            "KeyValuePair_2_PrivateExtensions.p_value",
            "TimeSpan_PrivateExtensions.p_ticks"
        ], warned);
    }
}
