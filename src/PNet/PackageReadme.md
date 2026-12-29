# p.NET

p.NET exposes selected private .NET fields and methods as precompiled C# extension members. It requires **.NET 10** (`net10.0`) and **C# 14**.

## Install

If you already restored p.NET in a console app, keep your reference and skip to the example. For a new app, start in an empty directory with the **.NET 10 SDK**. The brackets pin this exact package version.

```sh
dotnet new console -f net10.0
dotnet add package p.NET --version "[@VERSION@]"
dotnet restore --use-lock-file
```

Keep `packages.lock.json` and use locked mode for later restores.

```sh
dotnet restore --locked-mode
```

## Read-only dictionary diagnostic

How many slots can a dictionary reuse after a removal? Replace `Program.cs` with this example. It uses public methods to change the dictionary and p.NET only to read its counters.

```csharp
using System;
using System.Collections.Generic;
using PNet.System.Collections.Generic;

var map = new Dictionary<string, int> { ["one"] = 1, ["two"] = 2 };
map.Remove("one");
Console.WriteLine(map.Count);       // Live entries
Console.WriteLine(map.p_count);     // Slots used so far, including the removed entry
Console.WriteLine(map.p_freeCount); // Slots available for reuse
```

Run the app.

```sh
dotnet run -c Release --no-restore
```

Expect one live entry, two slots used so far and one slot available for reuse.

```text
1
2
1
```

Use `Count` for application logic. Private members can change across operating systems and .NET patches, even with a locked package. Test the members you use on each deployment runtime.

[Runtime compatibility](https://github.com/marius-bughiu/p.NET/blob/main/README.md#runtime-compatibility) · [Migration from reflection](https://github.com/marius-bughiu/p.NET/blob/main/samples/PNet.Samples.Diagnostics/README.md) · [MIT license](https://github.com/marius-bughiu/p.NET/blob/main/LICENSE)
