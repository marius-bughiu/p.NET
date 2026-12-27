using System.Reflection;
using PNet.Compatibility;

if (args.Length != 3 || args[0] is not ("write" or "check" or "historical"))
{
    Console.Error.WriteLine("Usage: PNet.Compatibility <write|check|historical> <PNet.dll> <baseline.txt>");
    return 2;
}

bool historical = args[0] == "historical";
if (historical && Environment.Version != new Version(10, 0, 5))
{
    Console.Error.WriteLine($"Expected the historical runtime 10.0.5, found {Environment.Version}.");
    return 2;
}

var assembly = Assembly.LoadFrom(Path.GetFullPath(args[1]));
var surface = AccessorSurface.Inspect(assembly.GetTypes().Where(t => t.IsPublic));
Console.WriteLine($".NET {Environment.Version} checked {surface.Targets} targets, {surface.Missing.Length} missing.");
if (surface.Targets == 0)
{
    Console.Error.WriteLine("No generated accessors found. Check the assembly path and generator output.");
    return 1;
}
if (!historical && surface.Missing.Length != 0)
{
    foreach (string missing in surface.Missing.Take(50)) Console.Error.WriteLine($"Unresolved: {missing}");
    return 1;
}
if (historical)
    foreach (string missing in surface.Missing) Console.WriteLine($"Historical gap: {missing}");

if (args[0] == "write")
{
    File.WriteAllText(args[2], string.Join('\n', surface.Manifest) + "\n");
    return 0;
}

var expected = File.ReadAllLines(args[2]);
var differences = AccessorSurface.Differences(expected, historical ? surface.Missing : surface.Manifest).ToArray();
foreach (var difference in differences.Take(50)) Console.Error.WriteLine(difference);
if (differences.Length == 0) return 0;
Console.Error.WriteLine($"{differences.Length} change(s) relative to {args[2]}. Review the API and runtime compatibility notes.");
return 1;
