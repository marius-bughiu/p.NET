#:property PublishAot=false

// From the repository root: dotnet run --file tests/NamespaceFilters.cs
using System.Diagnostics;
using System.Reflection;

const string collections = "System.Collections.Generic", io = "System.IO", empty = "Synthetic.Empty";
var artifacts = Directory.CreateTempSubdirectory("pnet-filters-");
try
{
    var union = Build(collections, collections);
    union.UnionWith(Build(io, io));
    foreach (var filter in new[] { $"{collections};{io}", $"{io};{collections}", $" {io} ;;\r\n {collections} ; {io} ; " })
    {
        if (!union.SetEquals(Build(filter, collections, io)))
            throw new Exception($"Public surface for '{filter}' differs from the union of single builds.");
    }

    if (Build(empty, empty).Count != 0 || !union.SetEquals(Build($"{empty};{io};{collections}", empty, collections, io)))
        throw new Exception("The synthetic namespace changed the emitted surface.");
    if (!Build(null).IsProperSupersetOf(union))
        throw new Exception("The default build should also contain other namespaces.");
}
finally
{
    artifacts.Delete(recursive: true);
}

HashSet<string> Build(string? filter, params string[] requested)
{
    var start = new ProcessStartInfo("dotnet")
    {
        ArgumentList = { "build", "src/PNet", "--artifacts-path", artifacts.FullName, "-clp:ErrorsOnly" }
    };
    if (filter != null)
        start.ArgumentList.Add("-p:PNetTargetNamespaces=" + filter.Replace(";", "%3B").Replace("\r\n", "%0D%0A"));
    using var build = Process.Start(start)!;
    build.WaitForExit();
    if (build.ExitCode != 0) throw new Exception($"Build failed for '{filter}'.");

    // Load each DLL independently. Count nested C# 14 declarations once, excluding
    // the corresponding getters and static implementation methods.
    var dll = Path.Combine(artifacts.FullName, "bin", "PNet", "debug", "PNet.dll");
    var types = Assembly.Load(File.ReadAllBytes(dll)).GetExportedTypes();
    var containers = types.Where(t => t.IsPublic).ToArray();
    var wrappers = types.Where(t => t.IsNestedPublic)
        .SelectMany(t => t.GetMembers(BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public))
        .Where(m => (m is MethodInfo or PropertyInfo) && m.Name.StartsWith("p_", StringComparison.Ordinal))
        .ToArray();
    var namespaces = containers.Select(t => t.Namespace!["PNet.".Length..]).ToHashSet();
    if (filter != null && !namespaces.SetEquals(requested.Except([empty])))
        throw new Exception($"Unexpected namespaces for '{filter}': {string.Join(", ", namespaces)}");
    if (containers.Length > 0 && wrappers.Length == 0)
        throw new Exception($"No public wrappers for '{filter}'.");

    var expected = new List<string>
    {
        "// Requested namespaces: " + (filter == null ? "all (unfiltered)" : string.Join(", ", requested)),
        $"// Emitted: namespaces={namespaces.Count}, containers={containers.Length}, wrappers={wrappers.Length}"
    };
    foreach (var ns in namespaces.Union(requested).Order(StringComparer.Ordinal))
    {
        int classes = containers.Count(t => t.Namespace == "PNet." + ns);
        int members = wrappers.Count(m => m.DeclaringType!.Namespace == "PNet." + ns);
        expected.Add($"//   {ns} — containers={classes}, wrappers={members}");
    }

    var summary = artifacts.EnumerateFiles("PNet._Summary.g.cs", SearchOption.AllDirectories).Single();
    var actual = File.ReadAllLines(summary.FullName).Skip(1).ToArray();
    if (actual.Length != expected.Count)
        throw new Exception($"Summary for '{filter}' has {actual.Length} rows, expected {expected.Count}.");
    for (int i = 0; i < actual.Length; i++)
        if (actual[i] != expected[i])
            throw new Exception($"Summary for '{filter}' differs from the DLL. Expected {expected[i]}, found {actual[i]}.");

    Console.WriteLine($"{filter?.ReplaceLineEndings(" ") ?? "(unset)"}: {containers.Length} containers, {wrappers.Length} wrappers");
    return containers.Select(t => t.FullName!)
        .Concat(wrappers.Select(m => $"{m.DeclaringType!.DeclaringType!.FullName} {m.MemberType} {m}"))
        .ToHashSet();
}
