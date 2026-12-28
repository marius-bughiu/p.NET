using System.Reflection;
using System.Runtime.CompilerServices;
using PNet.Compatibility;
using PNet.System;
using Xunit;

namespace PNet.Tests;

public class CompatibilityTests
{
    [Fact]
    public void Every_generated_target_matches_the_build_runtime()
    {
        var library = typeof(PNet.System.Collections.Generic.List_1_PrivateExtensions).Assembly;
        var surface = AccessorSurface.Inspect(library.GetTypes().Where(t => t.IsPublic));
        Assert.True(surface.Targets > 0);
        Assert.Empty(surface.Missing);
        Assert.Equal(surface.Targets, surface.Manifest.Count(line => line.StartsWith("public ", StringComparison.Ordinal)));
    }

    [Fact]
    public void Only_the_private_Index_method_takes_the_receiver_by_ref()
    {
        var type = typeof(Index_PrivateExtensions);
        var accessor = Assert.Single(type.GetMethods(BindingFlags.NonPublic | BindingFlags.Static),
            m => m.GetCustomAttribute<UnsafeAccessorAttribute>() is
                { Kind: UnsafeAccessorKind.Method, Name: "ToStringFromEnd" });
        Assert.True(accessor.IsPrivate);
        Assert.Equal(typeof(Index).MakeByRefType(), Assert.Single(accessor.GetParameters()).ParameterType);

        var surface = AccessorSurface.Inspect([type]);
        Assert.Empty(surface.Missing);
        Assert.Equal([
            "[PNet.System.Index_PrivateExtensions -> System.Index]",
            "Field _value():System.Int32&",
            "Method ToStringFromEnd():System.String",
            "public get_p_value():System.Int32&",
            "public p_ToStringFromEnd():System.String"
        ], surface.Manifest);
    }

    [Fact]
    public void Ref_receiver_lookup_still_checks_the_target_and_public_receiver()
    {
        var surface = AccessorSurface.Inspect([typeof(RefReceivers)]);
        Assert.Equal(4, surface.Targets);
        Assert.Equal(4, surface.Missing.Length);
        Assert.Contains("System.Index :: Method ToStringFromEnd(System.Int32 key):System.String", surface.Missing);
        Assert.Contains("System.Index :: Method ToStringFromEnd():System.Int32", surface.Missing);
        Assert.Contains("System.Index& :: Method ToStringFromEnd():System.String", surface.Missing);
        Assert.Contains(surface.Missing, s => s.Contains("Fixture& :: Method Read(System.String key)"));
        Assert.Contains($"[{typeof(RefReceivers).FullName} -> System.TimeSpan&]", surface.Manifest);
    }

    [Fact]
    public void Missing_field_and_changed_method_signature_name_the_target()
    {
        var surface = AccessorSurface.Inspect([typeof(Broken)]);
        Assert.Equal(2, surface.Targets);
        Assert.Contains(surface.Missing, s => s.Contains("Fixture :: Field _removed"));
        Assert.Contains(surface.Missing, s => s.Contains("Fixture :: Method Read(System.Int32"));
    }

    [Fact]
    public void Missing_target_in_a_generic_holder_is_still_reported()
    {
        var surface = AccessorSurface.Inspect([typeof(BrokenGeneric)]);
        Assert.Equal(1, surface.Targets);
        Assert.Contains("Field _removed<T>():T&", Assert.Single(surface.Missing));
    }

    [Fact]
    public void Manifest_is_order_independent_and_reports_removed_or_changed_public_signatures()
    {
        var surface = AccessorSurface.Inspect([typeof(Broken), typeof(Wrappers)]);
        var reversed = AccessorSurface.Inspect([typeof(Wrappers), typeof(Broken)]);
        Assert.Equal(surface.Manifest, reversed.Manifest);
        Assert.Empty(AccessorSurface.Differences(surface.Manifest, reversed.Manifest));

        var removed = AccessorSurface.Inspect([typeof(Broken)]);
        var removal = Assert.Single(AccessorSurface.Differences(surface.Manifest, removed.Manifest));
        Assert.Contains("Fixture", removal);
        Assert.Contains("public p_Read()", removal);

        var changed = surface.Manifest.Select(row => row.Replace("p_Read()", "p_Read(System.String key)")).ToArray();
        var changes = AccessorSurface.Differences(surface.Manifest, changed).ToArray();
        Assert.Equal(2, changes.Length);
        Assert.Contains(changes, c => c.StartsWith("- ") && c.Contains("Fixture") && c.Contains("p_Read()"));
        Assert.Contains(changes, c => c.StartsWith("+ ") && c.Contains("p_Read(System.String key)"));
    }

    [Fact]
    public void Historical_exceptions_must_match_exact_signatures_in_both_directions()
    {
        var known = AccessorSurface.Inspect([typeof(Broken)]).Missing;
        Assert.Empty(AccessorSurface.Differences(known, known));
        Assert.NotEmpty(AccessorSurface.Differences(known, known[1..]));
        Assert.NotEmpty(AccessorSurface.Differences(known[1..], known));
        Assert.NotEmpty(AccessorSurface.Differences(known, [known[0], known[1] + " changed"]));
    }

    private sealed class Fixture
    {
        private int Read(string key) => key.Length;
    }

    private static class RefReceivers
    {
        [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "ToStringFromEnd")]
        private static extern string WrongSignature(ref Index receiver, int key);

        [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "ToStringFromEnd")]
        private static extern int WrongResult(ref Index receiver);

        [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "ToStringFromEnd")]
        private static extern string OutReceiver(out Index receiver);

        [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "Read")]
        private static extern int RefClass(ref Fixture receiver, string key);

        public static string p_Read(ref TimeSpan receiver) => receiver.ToString();
    }

    private static class Broken
    {
        [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_removed")]
        private static extern ref int Field(Fixture receiver);

        [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "Read")]
        private static extern int Method(Fixture receiver, int key);
    }

    private sealed class GenericFixture<T> { }

    private static class BrokenGeneric
    {
        private static class Holder<T>
        {
            [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_removed")]
            internal static extern ref T Field(GenericFixture<T> receiver);
        }
    }

    private static class Wrappers
    {
        public static int p_Read(Fixture receiver) => 0;
    }
}
