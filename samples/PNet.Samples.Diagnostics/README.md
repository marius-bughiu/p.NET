# Replace one reflection call

How many dictionary slots can a later insertion reuse? `Dictionary.Count` tells you how many entries are live. Use that public API for ordinary application logic. This diagnostic looks at the extra information needed to observe slot reuse.

From the repository root with the .NET 10 SDK, run the following command. The first restore needs NuGet.org or a populated package cache.

```sh
dotnet run --project samples/PNet.Samples.Diagnostics -c Release
```

The sample uses [p.NET 1.0.0 on NuGet](https://www.nuget.org/packages/p.NET/1.0.0). It restores independently of the solution so a local build of p.NET cannot stand in for the package.

```text
Values are list count / live dictionary entries / reusable slots
Step          Reflection    p.NET
Empty         0 / 0 / 0     0 / 0 / 0
Add two       2 / 2 / 0     2 / 2 / 0
Remove one    2 / 1 / 1     2 / 1 / 1
Reuse slot    1 / 2 / 0     1 / 2 / 0
```

After removal, `map.p_count` is still 2. One slot is free. On this runtime, `map.p_count - map.p_freeCount` agrees with `map.Count`. The next insertion reuses that slot.

## Isolate the change

Keep both implementations in [one adapter](CollectionDiagnostics.cs) while migrating. Its `Read` helper calls `GetField` and `GetValue`. Import `PNet.System.Collections.Generic` there and replace one read at a time.

| Diagnostic | Reflection | p.NET |
|---|---|---|
| List size | `Read(list, "_size")` | `list.p_size` |
| Dictionary slots used so far | `Read(map, "_count")` | `map.p_count` |
| Reusable slots | `Read(map, "_freeCount")` | `map.p_freeCount` |

Call the adapter while you own the collections and no other thread is changing them. If a field is missing, inaccessible or inconsistent with the public counts, the adapter returns those counts and reports reusable slots as unknown (`null`). Zero would mean no removed slots are available for reuse. Keep the public counts and omit the extra metric in that case.

[The executable](Program.cs) treats an unknown value as a failed upgrade check, even if both implementations fell back. It also simulates a missing field and inconsistent counts to exercise the fallback.

Skip private access when a public API suffices or when losing a diagnostic would change application behavior. Writing private state can bypass collection invariants. For example, changing a list's size directly can leave stale values in its backing array. Use the collection's public methods for changes.

## Upgrade checklist

1. Record your deployed OS, architecture and runtime patch with `dotnet --info`. Run the check before changing anything.
2. Change one dependency at a time. For a package upgrade, edit the exact version in [Directory.Packages.props](../../Directory.Packages.props), run `dotnet restore samples/PNet.Samples.Diagnostics --force-evaluate -p:RestoreLockedMode=false` and review [the lock file](packages.lock.json). Keep the package pinned while testing a runtime update.
3. Rerun the command on each target runtime. Verify the removal and reuse rows and a zero exit code. Add cases for the members your application reads.
4. If a check fails, keep the diagnostic disabled or use only public counts until you understand the discrepancy. Matching results cover these cases only.
