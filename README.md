# p.NET

> **Every private .NET API. As an extension member. At public-member speed.**

[![NuGet](https://img.shields.io/nuget/v/p.NET.svg?label=NuGet&logo=nuget)](https://www.nuget.org/packages/p.NET)
[![Downloads](https://img.shields.io/nuget/dt/p.NET.svg?label=Downloads&logo=nuget)](https://www.nuget.org/packages/p.NET)
[![CI](https://github.com/marius-bughiu/p.net/actions/workflows/ci.yml/badge.svg)](https://github.com/marius-bughiu/p.net/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](https://opensource.org/licenses/MIT)
[![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet)](https://dotnet.microsoft.com/)
[![Sponsor](https://img.shields.io/github/sponsors/marius-bughiu?logo=githubsponsors&color=ea4aaa)](https://github.com/sponsors/marius-bughiu)

```csharp
using PNet.System.Collections.Generic;

var map = new Dictionary<string, int> { ["one"] = 1, ["two"] = 2 };
map.Remove("one");
Console.WriteLine(map.Count);       // 1 live entry
Console.WriteLine(map.p_count);     // 2 slots, including the removed entry
Console.WriteLine(map.p_freeCount); // 1 slot available for reuse
```

No `FieldInfo`. No `Expression<T>.Compile()`. No `DynamicMethod`. No source generator running on your side. **Just IntelliSense.** Every private/internal field and method of every public BCL type, exposed as a `p_…` extension member that the JIT inlines into a direct field access.

---

## Why p.NET

| You want | Without p.NET | With p.NET |
|---|---|---|
| Read a private field | `typeof(T).GetField("…", BindingFlags.NonPublic\|BindingFlags.Instance).GetValue(obj)` | `obj.p_field` |
| Write a private field | `…field.SetValue(obj, value)` | `obj.p_field = value` |
| Call a private method | `…method.Invoke(obj, new object[]{ a, b })` | `obj.p_Method(a, b)` |
| Cost per access | ~30 ns + boxing + alloc | **0 ns**, no alloc, JIT-inlined |
| Discoverability | "what was that field called again?" | autocomplete on `obj.p_` |
| AOT-safe | ❌ | ✅ |

The wrapper for `list.p_size` decays at JIT time to literally `mov eax, [rcx + offset]` — byte-identical to a direct field read. There is no delegate, no metadata lookup, no reflection at runtime.

## Try a read-only diagnostic

From a clean clone with the .NET 10 SDK, compare reflection and the published p.NET package as a dictionary removes and reuses a slot.

```sh
dotnet run --project samples/PNet.Samples.Diagnostics -c Release
```

The [migration guide](https://github.com/marius-bughiu/p.NET/blob/main/samples/PNet.Samples.Diagnostics/README.md) shows how to replace one reflection call, keep a public fallback and check an upgrade.

## Install

```sh
dotnet add package p.NET --version 1.0.0
```

Or in your `.csproj`:

```xml
<PackageReference Include="p.NET" Version="1.0.0" />
```

Then anywhere in your code:

```csharp
using PNet.System.Collections.Generic;
```

Target `net10.0`. Pinning the package keeps the generated API stable. A .NET runtime update can still change its private targets.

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
            JIT inlines to direct ldfld / call
                     │
                     ▼
            actual private member of List<T>
```

## Naming rule

The extension member name is `p_` + the original member name with **one** leading underscore stripped:

| Original member | Extension |
|---|---|
| `_size`        | `p_size` |
| `_items`       | `p_items` |
| `_version`     | `p_version` |
| `s_emptyArray` | `p_s_emptyArray` |
| `EnsureCapacity` | `p_EnsureCapacity` |

So you don't have to remember whether the BCL author used `_foo`, `s_foo`, or `Foo` — type `p_` and let IntelliSense show you everything.

## Coverage

The generator scans the .NET 10 base class library. The shipped `PNet.dll` includes extensions across more than 100 namespaces, including `System.Collections.*`, `System.IO`, `System.Net.*`, `System.Text`, `System.Threading.*` and `Microsoft.VisualBasic`. Coverage varies by platform. For example, the Windows build exposes `Microsoft.Win32.RegistryKey` internals absent from the macOS implementation.

## Performance

| Access path | Per-call | Allocations | Inlineable |
|---|---|---|---|
| `FieldInfo.GetValue` | ~30 ns + boxing | ~24 B (boxed value type) | ❌ |
| Cached `Expression<T>.Compile()` | ~2 ns delegate dispatch | per-call boxing for value types | ❌ |
| Cached `DynamicMethod` delegate | ~2 ns delegate dispatch | none | ❌ |
| **`p.NET` extension member** | **0 ns** — direct `ldfld`/`call` | **none** | ✅ |
| Hand-written direct access (public) | 0 ns | none | ✅ |

p.NET extensions are AOT- and trim-safe. There is no reflection, no dynamic IL emission, nothing the linker has to keep alive.

## What's NOT generated (yet)

We deliberately skip a few categories so the library stays compilable everywhere:

- **Generic methods** (e.g. `List<T>.ConvertAll<TOutput>`) — reproducing constraint sets correctly is fiddly; v2.
- **Members whose signature references types not in your ref-pack** — e.g. an internal field typed as another internal helper. You couldn't name those types from your code anyway.
- **Pointer / function-pointer / ref-struct receivers**.
- **Static-class targets** (e.g. `System.Math`) — extension blocks need a receiver; v2.

A handful of members may also be unreachable due to current `UnsafeAccessor` JIT limitations on certain field shapes (e.g. generic-array fields like `List<T>._items` in .NET 10) — this is a runtime constraint, not a p.NET one.

## Build from source

```sh
git clone https://github.com/marius-bughiu/p.net
cd p.net
dotnet build p.net.sln
dotnet test tests/PNet.Tests
dotnet run --project samples/PNet.Samples.Basic
```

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
samples/
  PNet.Samples.Basic/ # 30-second demo
```

## Safety

It's called **p.NET** for a reason. Touching another assembly's private state will break in undocumented ways across BCL versions. Don't ship this in code paths whose correctness depends on a specific runtime build.

If you're going to break the rules, you might as well do it at the speed of a direct field access.

## Sponsor

If p.NET saves you from yet another `BindingFlags.NonPublic` incantation, consider [sponsoring me](https://github.com/sponsors/marius-bughiu) ❤️

## License

[MIT](./LICENSE) — Marius Bughiu.
