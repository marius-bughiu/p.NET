using System.Reflection;
using PNet.System;
using PNet.System.Collections.Generic;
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
#pragma warning restore PNET0001

    [Theory]
    [InlineData(typeof(TimeSpan_PrivateExtensions), "p_ticks", "Read TimeSpan.Ticks as `duration.Ticks`.")]
    [InlineData(typeof(Index_PrivateExtensions), "p_value",
        "Read Index.Value and Index.IsFromEnd as `(index.Value, index.IsFromEnd)` for the logical position and direction.")]
    [InlineData(typeof(KeyValuePair_2_PrivateExtensions), "p_key", "Read KeyValuePair.Key as `pair.Key`.")]
    [InlineData(typeof(KeyValuePair_2_PrivateExtensions), "p_value", "Read KeyValuePair.Value as `pair.Value`.")]
    public void Warning_suggests_the_matching_public_read(Type extensions, string member, string suggestion)
    {
        var property = Assert.Single(extensions.GetNestedTypes().SelectMany(t => t.GetProperties()),
            p => p.Name == member);
        var warning = property.GetCustomAttribute<ObsoleteAttribute>();
        Assert.NotNull(warning);
        Assert.Equal("PNET0001", warning.DiagnosticId);
        Assert.False(warning.IsError);
        Assert.Equal("This wrapper passes a struct by value, but UnsafeAccessor requires ref. " +
            "It throws BadImageFormatException on .NET 10.0.5, 10.0.10 and 10.0.16. " + suggestion, warning.Message);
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
            "Index_PrivateExtensions.p_value",
            "KeyValuePair_2_PrivateExtensions.p_key",
            "KeyValuePair_2_PrivateExtensions.p_value",
            "TimeSpan_PrivateExtensions.p_ticks"
        ], warned);
    }
}
