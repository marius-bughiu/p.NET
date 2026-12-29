# p.NET

> **Access supported private .NET members through C# extension members.**

[![NuGet](https://img.shields.io/nuget/v/p.NET.svg?label=NuGet&logo=nuget)](https://www.nuget.org/packages/p.NET)
[![Downloads](https://img.shields.io/nuget/dt/p.NET.svg?label=Downloads&logo=nuget)](https://www.nuget.org/packages/p.NET)
[![CI](https://github.com/marius-bughiu/p.net/actions/workflows/ci.yml/badge.svg)](https://github.com/marius-bughiu/p.net/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](https://opensource.org/licenses/MIT)
[![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet)](https://dotnet.microsoft.com/)
[![Sponsor](https://img.shields.io/github/sponsors/marius-bughiu?logo=githubsponsors&color=ea4aaa)](https://github.com/sponsors/marius-bughiu)

## Install

For a multi-target library, [add p.NET only to the .NET 10 target](#multi-target-libraries).

Try [p.NET 1.0.0](https://www.nuget.org/packages/p.NET/1.0.0) without cloning the repository. Start in an empty directory with the **.NET 10 SDK**. The `net10.0` console template defaults to stable **C# 14**.

```sh
dotnet new console -f net10.0
dotnet add package p.NET --version "[1.0.0]"
dotnet restore --use-lock-file
```

Replace `Program.cs` with this example. Use the public `Count` for live entries and the two read-only diagnostics to see how the dictionary tracks a removed slot.

```csharp
using System;
using System.Collections.Generic;
using PNet.System.Collections.Generic;

var map = new Dictionary<string, int> { ["one"] = 1, ["two"] = 2 };
map.Remove("one");
Console.WriteLine(map.Count);       // 1 live entry
Console.WriteLine(map.p_count);     // 2 slots, including the removed entry
Console.WriteLine(map.p_freeCount); // 1 slot available for reuse
```

Run the app. It should print `1`, `2`, and `1` on separate lines.

```sh
dotnet run -c Release --no-restore
```

If C# 13 reports **CS9260**, remove the `LangVersion` override because extension properties require C# 14.

NuGet treats `1.0.0` as a minimum and `[1.0.0]` as an exact request. The equivalent `.csproj` entry goes inside an `ItemGroup`.

```xml
<PackageReference Include="p.NET" Version="[1.0.0]" />
```

Check for `"requested": "[1.0.0, 1.0.0]"` in `packages.lock.json`. Keep the file and use `dotnet restore --locked-mode` for later restores. A .NET runtime update can still change private targets.

The [collection binding fix](#generic-collection-binding), [Index formatting fix](#index-formatting) and [PNET0001 warnings](#pnet0001-unreleased) are available only in source builds. See those sections for public alternatives on 1.0.0.

### Multi-target libraries

p.NET 1.0.0 targets only `net10.0`. For a library with `<TargetFrameworks>netstandard2.0;net10.0</TargetFrameworks>`, run this in the project directory with the .NET 10 SDK.

```sh
dotnet add package p.NET --version "[1.0.0]" --framework net10.0
```

Check the output. Without `--framework`, the command can report **NU1202** for `netstandard2.0` and still exit successfully.

The command handles both layouts below. If you edit the files by hand, put the matching groups inside `<Project>`.

**Ordinary package management** keeps the version on the conditional reference in the `.csproj`.

```xml
<ItemGroup Condition="'$(TargetFramework)' == 'net10.0'">
  <PackageReference Include="p.NET" Version="[1.0.0]" />
</ItemGroup>
```

With **Central Package Management** enabled, keep the condition in the `.csproj` and add or reuse a single pin in `Directory.Packages.props`.

```xml
<!-- .csproj -->
<ItemGroup Condition="'$(TargetFramework)' == 'net10.0'">
  <PackageReference Include="p.NET" />
</ItemGroup>
```

```xml
<!-- Directory.Packages.props -->
<ItemGroup>
  <PackageVersion Include="p.NET" Version="[1.0.0]" />
</ItemGroup>
```

Guard the import and the private read with `NET10_0`. Both targets use the public `Count` and expose the same signature.

```csharp
using System.Collections.Generic;
#if NET10_0
using PNet.System.Collections.Generic;
#endif

public static class DictionaryDiagnostics
{
    public static (int LiveEntries, int? ReusableSlots) Read(Dictionary<string, int> map)
    {
#if NET10_0
        return (map.Count, map.p_freeCount);
#else
        return (map.Count, null);
#endif
    }
}
```

Lock the dependencies and build both targets.

```sh
dotnet restore --use-lock-file
dotnet restore --locked-mode
dotnet build -c Release --no-restore -m:1 -p:TreatWarningsAsErrors=true
```

In `packages.lock.json`, only `net10.0` should request p.NET at `[1.0.0, 1.0.0]`.

After adding two entries and removing one, `DictionaryDiagnostics.Read(map)` returns `(1, null)` on `netstandard2.0`. The `null` means the number of reusable slots is unknown. Zero would mean no slots are available for reuse.

## Try a read-only diagnostic

From a clean clone with the .NET 10 SDK, compare reflection and the published p.NET package as a dictionary removes and reuses a slot.

```sh
dotnet run --project samples/PNet.Samples.Diagnostics -c Release
```

The [migration guide](https://github.com/marius-bughiu/p.NET/blob/main/samples/PNet.Samples.Diagnostics/README.md) shows how to replace one reflection call, keep a public fallback and check an upgrade.

## Why p.NET

Type `map.p_` in IntelliSense to discover the generated accessors. The package ships compiled wrappers, so your application can call them without looking up members or compiling delegates.

| You want | Without p.NET | With p.NET |
|---|---|---|
| Read a private field | `typeof(T).GetField("…", BindingFlags.NonPublic\|BindingFlags.Instance).GetValue(obj)` | `obj.p_field` |
| Write a private field | `…field.SetValue(obj, value)` | `obj.p_field = value` |
| Call a private method | `…method.Invoke(obj, new object[]{ a, b })` | `obj.p_Method(a, b)` |
| Discoverability | "what was that field called again?" | autocomplete on `obj.p_` |

## Runtime compatibility

The [published 1.0.0 package](https://www.nuget.org/packages/p.NET/1.0.0) is built on Windows. The generator reads the build machine's runtime, so a local build can expose a different API. These checks compare names and signatures in the compiled DLL with implementation metadata. A match does not guarantee JIT binding or unchanged behavior.

| Library | Runtime checked | Matching targets |
|---|---|---|
| NuGet 1.0.0 | Windows x64 10.0.5 | 9,986 of 9,986 |
| NuGet 1.0.0 | Windows x64 10.0.16 | 9,980 of 9,986 |
| NuGet 1.0.0 | macOS Arm64 10.0.10 | 9,528 of 9,986 |
| NuGet 1.0.0 | macOS Arm64 10.0.16 | 9,523 of 9,986 |
| Source generated from macOS Arm64 10.0.16 | macOS Arm64 10.0.16 | 9,650 of 9,650 |
| Source generated from Windows x64 10.0.16 | Windows x64 10.0.16 | 9,988 of 9,988 |
| Same generated DLL | Windows x64 10.0.5 | 9,980 of 9,988 |

See the [affected members](CHANGELOG.md) before upgrading. Use a [current .NET 10 patch](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) and test the members you call on your deployment OS. The 10.0.5 comparison is a historical reference for the SDK in `global.json`.

### Generic collection binding

In NuGet 1.0.0, `List<T>.p_items`, `LinkedListNode<T>.p_item` and `Collection<T>.p_SetItem` can compile but fail to bind at runtime. The [unreleased generator fix](https://github.com/marius-bughiu/p.NET/blob/main/CHANGELOG.md#unreleased) preserves the public extension signatures. On 1.0.0, prefer the public list indexer, node `Value` and collection indexer for these operations.

### Index formatting

On NuGet 1.0.0, `Index.FromEnd(3).p_ToStringFromEnd()` throws `BadImageFormatException` without a compiler warning. Use `Index.FromEnd(3).ToString()` to get `^3`. In source builds the extension now returns `^3` without PNET0001. It still takes the index by value and passes its local copy by `ref` to the private method accessor.

### PNET0001 (unreleased)

When you recompile against a source build, **PNET0001** flags calls to seven field wrappers known to throw `BadImageFormatException`. With `TreatWarningsAsErrors=true` or `WarningsAsErrors=PNET0001`, those calls fail the build.

**NuGet 1.0.0** emits no PNET0001. You can use these public .NET APIs without upgrading p.NET.

| Field wrapper | Public read |
|---|---|
| `TimeSpan.p_ticks` | `duration.Ticks` |
| `Index.p_value` | `(index.Value, index.IsFromEnd)` for the logical position and direction |
| `KeyValuePair<TKey,TValue>.p_key` | `pair.Key` |
| `KeyValuePair<TKey,TValue>.p_value` | `pair.Value` |
| `DictionaryEntry.p_key` | `entry.Key` |
| `DictionaryEntry.p_value` | `entry.Value` |
| `ImmutableArray<T>.p_array` | `items.AsSpan()` for a read-only view or `items.AsSpan().ToArray()` for a separate copy |

Try the collection reads in a .NET 10 console app. Changing an element in the copy leaves the initialized immutable array and its view unchanged.

```csharp
using System;
using System.Collections;
using System.Collections.Immutable;

var entry = new DictionaryEntry("item", 23);
Console.WriteLine($"{entry.Key} = {entry.Value}"); // item = 23

var items = ImmutableArray.Create(7, 23);
ReadOnlySpan<int> view = items.AsSpan();
int[] copy = items.AsSpan().ToArray();
copy[0] = 42;
Console.WriteLine($"{view[0]} {copy[0]}"); // 7 42
```

The fields exist, but the wrappers pass the struct by value. [UnsafeAccessor requires a `ref` receiver](https://learn.microsoft.com/en-us/dotnet/api/system.runtime.compilerservices.unsafeaccessorattribute?view=net-10.0#remarks). Returning a reference to a field of the wrapper's local copy would be unsafe.

- The four `TimeSpan`, `Index` and `KeyValuePair` failures were reproduced on macOS Arm64 with .NET 10.0.5, 10.0.10 and 10.0.16.
- The three `DictionaryEntry` and `ImmutableArray<T>` failures were reproduced locally on .NET 10.0.9, 10.0.10 and 10.0.15.

The [compile-only sample](samples/PNet.Samples.Warnings/Warnings.cs) references the source project and sits outside the solution. From the repository root, build the library first. Then recompile only the sample to isolate its diagnostics.

```sh
dotnet build src/PNet -c Release
dotnet build samples/PNet.Samples.Warnings -c Release --no-dependencies --no-incremental
dotnet build samples/PNet.Samples.Warnings -c Release --no-dependencies --no-incremental -p:TreatWarningsAsErrors=true
```

Expect seven PNET0001 warnings in `Warnings.cs`. The last command deliberately fails with the same seven diagnostics as errors. The public alternatives, index formatting, list and node reads stay warning-free.

To suppress just this ID in a reproduction, surround the affected lines with `#pragma warning disable PNET0001` and `#pragma warning restore PNET0001`. Suppression leaves the runtime failure unchanged.

Each warning needs a [reproducing test](tests/PNet.Tests/KnownFailureTests.cs). Remove the entry when the call works across supported runtimes. A target missing on just one patch or OS belongs in the compatibility report.

## How it works

`p.NET` is a *normal* compiled .NET 10 library. It contains nothing but C# 14 [extension members](https://learn.microsoft.com/dotnet/csharp/whats-new/csharp-14) backed by `[UnsafeAccessor]` `extern static` declarations.

Those extension members are written by a Roslyn source generator that runs **at our build time** (not yours). The generator:

1. Reads every BCL implementation DLL from the .NET 10 runtime via `System.Reflection.Metadata.PEReader`.
2. Walks every public type and enumerates every non-public member.
3. Validates each referenced type exists in the consumer's ref-pack via Roslyn (so the output compiles cleanly against what you can see).
4. Emits one `p_<name>` extension member per private/internal member.

The output ships in `lib/net10.0/PNet.dll`. **You install the package and forget there's a generator at all.**

```
your code  ── using PNet.System.Collections.Generic;
                     │
                     ▼
            PNet.dll (pre-built, in NuGet)
                     │  extension members → extern UnsafeAccessor
                     ▼
            runtime binds the requested target
                     │
                     ▼
            actual private member of List<T>
```

## Naming rule

To find a wrapper's base name, strip **one** leading underscore if another character follows, then prefix `p_`. These examples are for `List<T>`.

| Original member | Extension |
|---|---|
| `_size`        | `p_size` |
| `_items`       | `p_items` |
| `_version`     | `p_version` |
| `Grow`         | `p_Grow` |

The generator assigns unique names per receiver, even for overloaded methods. The first member scanned gets the base name. If that name is taken, the generator tries `_1`, `_2`, and so on until it finds a free name. The suffix depends on scan order and can change between builds. It doesn't encode parameter types or count.

Type `list.p_` in IntelliSense or [check an installed wrapper](#check-an-installed-wrapper). To [choose an overload](#choose-an-overload), match the parameter types in order and use the exact name shown by your installed version.

### Check an installed wrapper

In the [restored .NET 10 console app](#install), replace `Program.cs` with this code and run `dotnet run --no-restore`. It works offline and reads only public metadata. C# 14 puts extension declarations on nested types, so scanning static methods alone misses property warnings.

```csharp
using System;
using System.Linq;
using System.Reflection;
using static System.Reflection.BindingFlags;
using PNet.System;
using PNet.System.Collections;
using PNet.System.Collections.Generic;
using PNet.System.Collections.Immutable;
using PNet.System.Collections.Specialized;

Show("NameObjectCollectionBase", typeof(NameObjectCollectionBase_PrivateExtensions));
Show("List<T>", typeof(List_1_PrivateExtensions));
Show("TimeSpan", typeof(TimeSpan_PrivateExtensions));
Show("Index", typeof(Index_PrivateExtensions));
Show("KeyValuePair<TKey,TValue>", typeof(KeyValuePair_2_PrivateExtensions));
Show("DictionaryEntry", typeof(DictionaryEntry_PrivateExtensions));
Show("ImmutableArray<T>", typeof(ImmutableArray_1_PrivateExtensions));

static void Show(string receiver, Type container)
{
    var members = container.GetNestedTypes(Public)
        .SelectMany(group => group.GetMembers(Public | Instance | DeclaredOnly));
    foreach (var member in members)
    {
        if (!member.Name.StartsWith("p_", StringComparison.Ordinal)) continue;
        var parameters = member is MethodInfo method
            ? $"({string.Join(", ", method.GetParameters().Select(p => p.ParameterType))})"
            : "";
        var id = member.GetCustomAttribute<ObsoleteAttribute>()?.DiagnosticId;
        Console.WriteLine($"{receiver}.{member.Name}{parameters} {id ?? "-"}");
    }
}
```

Methods show .NET parameter types in declaration order, with `()` for no parameters. Properties keep their bare names. The last column is the diagnostic ID (`-` for none). Treat a name as absent only if the lookup completed for that receiver. Even without a warning, [runtime binding](#runtime-compatibility) remains unknown from metadata alone.

- Both 1.0.0 and `main` declare `List<T>.p_size` and omit `List<T>.p_s_emptyArray`. Use `Count` for size and `Array.Empty<T>()` for an empty array.
- `List<T>.p_items` appears without a warning in both. [#9](https://github.com/marius-bughiu/p.NET/pull/9) fixed the 1.0.0 binding failure on `main`. Prefer the [list indexer](#generic-collection-binding) for elements.
- `TimeSpan.p_ticks` is declared and can fail on both. [#10](https://github.com/marius-bughiu/p.NET/pull/10) added the [PNET0001 warning](#pnet0001-unreleased) on `main`. Use `Ticks`.

### Choose an overload

Search the [listing](#check-an-installed-wrapper) for `NameObjectCollectionBase.p_BaseGet`. Compare these four signatures with yours.

```text
NameObjectCollectionBase.p_BaseGet(System.String) -
NameObjectCollectionBase.p_BaseGet_1(System.Int32) -
NameObjectCollectionBase.p_BaseGetAllValues() -
NameObjectCollectionBase.p_BaseGetAllValues_1(System.Type) -
```

Here, `p_BaseGet` takes a string key and `p_BaseGet_1` takes an integer index. For all values, use `p_BaseGetAllValues` without arguments or `p_BaseGetAllValues_1` with a `System.Type`.

To check your selections without calling the wrappers, add `Overloads.cs` alongside `Program.cs` and run `dotnet build -c Release --no-restore -p:TreatWarningsAsErrors=true`. The compiler checks each method against its delegate type.

```csharp
using System;
using System.Collections.Specialized;
using PNet.System.Collections.Specialized;

internal static class Overloads
{
    internal static void Check(NameObjectCollectionBase items)
    {
        Func<string, object> byName = items.p_BaseGet;
        Func<int, object> byIndex = items.p_BaseGet_1;
        Func<object[]> all = items.p_BaseGetAllValues;
        Func<Type, object[]> byType = items.p_BaseGetAllValues_1;
    }
}
```

## Coverage

The generator scans the .NET 10 base class library. The shipped `PNet.dll` includes extensions across more than 100 namespaces, including `System.Collections.*`, `System.IO`, `System.Net.*`, `System.Text`, `System.Threading.*` and `Microsoft.VisualBasic`. Coverage varies by platform. For example, the Windows build exposes `Microsoft.Win32.RegistryKey` internals absent from the macOS implementation.

## Performance

In a [BenchmarkDotNet ShortRun on Apple M4, macOS 27.0.1 and .NET 10.0.10](https://github.com/marius-bughiu/p.NET/blob/main/benchmarks/results/memorystream.md), reading a stream position through `p_position`, the public property or a cached typed delegate measured **0 B of managed allocation per element**. The cached `FieldInfo.GetValue` path measured **24 B** per element from boxing the integer.

The report includes timing errors for all 12 read, write and method cases. The timings are averages across batches. Near-zero differences are below the resolution of this short run for individual calls. Inlining and allocation behavior can vary by target and runtime.

Run the [suite](https://github.com/marius-bughiu/p.NET/blob/main/benchmarks/README.md) from the root of a clean clone with the .NET 10 SDK.

```sh
dotnet run --project benchmarks/PNet.Benchmarks -c Release
```

## What's NOT generated (yet)

We deliberately skip a few categories so the library stays compilable everywhere:

- **Generic methods** (e.g. `List<T>.ConvertAll<TOutput>`) — reproducing constraint sets correctly is fiddly; v2.
- **Members whose signature references types not in your ref-pack** — e.g. an internal field typed as another internal helper. You couldn't name those types from your code anyway.
- **Pointer / function-pointer / ref-struct receivers**.
- **Static-class targets** (e.g. `System.Math`) — extension blocks need a receiver; v2.

## Build from source

```sh
git clone https://github.com/marius-bughiu/p.net
cd p.net
dotnet build p.net.sln
dotnet test tests/PNet.Tests
dotnet run --project samples/PNet.Samples.Basic
```

To build the library for specific namespaces, set `PNetTargetNamespaces` to a semicolon-separated list. Use `%3B` for the separator on the command line.

```sh
dotnet build src/PNet -p:PNetTargetNamespaces=System.Collections.Generic%3BSystem.IO
```

The generator trims entries and ignores duplicates and blanks. An empty list selects all namespaces. Find `PNet._Summary.g.cs` under `src/PNet/obj/generated` for the requested namespaces and emitted container and wrapper counts, including requests with zero matches.

Run `dotnet run --file tests/NamespaceFilters.cs` to check the summaries against compiled DLLs and compare both namespace orders with the union of the two single builds.

### Review a compatibility change

CI checks every generated target on the build runtime. On Windows it compares the same Release DLL against both the latest stable .NET 10 patch and 10.0.5. The [manifest](compatibility/windows.txt) groups each receiver's accessor targets and public implementation signatures. Property getters appear as `get_p_…`. The [historical differences](compatibility/windows-10.0.5-missing.txt) must match exactly.

After building the solution in Release on Windows, run the comparison locally.

```sh
dotnet build p.net.sln -c Release
dotnet tests/PNet.Compatibility/bin/Release/net10.0/PNet.Compatibility.dll check src/PNet/bin/Release/net10.0/PNet.dll compatibility/windows.txt
```

For an intentional API change, replace `check` with `write` to regenerate the manifest. Review the diff against the previous release, explain each removal or signature change in `CHANGELOG.md` and submit both for approval together. CI requires release notes for baseline changes. Keep the historical list limited to exact, reviewed signatures.

## Repo layout

```
src/
  PNet.Generators/    # internal Roslyn generator (netstandard2.0)
                      # reads runtime impl DLLs with PEReader,
                      # emits the extension-member source files
  PNet/               # the shipping library (net10.0) — only DLL in the package
tests/
  PNet.Tests/         # xUnit tests over the generated extensions vs real BCL types
  PNet.Compatibility/ # compare generated signatures and runtime targets
samples/
  PNet.Samples.Basic/       # 30-second demo
  PNet.Samples.Diagnostics/ # standalone demo using NuGet 1.0.0
  PNet.Samples.Warnings/    # compile-only PNET0001 examples using the source build
```

## Safety

It's called **p.NET** for a reason. Touching another assembly's private state will break in undocumented ways across BCL versions. Don't ship this in code paths whose correctness depends on a specific runtime build.

## Sponsor

If p.NET saves you from yet another `BindingFlags.NonPublic` incantation, consider [sponsoring me](https://github.com/sponsors/marius-bughiu) ❤️

## License

[MIT](./LICENSE) — Marius Bughiu.
