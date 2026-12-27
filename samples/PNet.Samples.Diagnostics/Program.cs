var list = new List<int>();
var map = new Dictionary<string, int>();

Console.WriteLine("Values are list count / live dictionary entries / reusable slots");
Console.WriteLine("Step          Reflection    p.NET");
Check("Empty", 0);

list.AddRange([1, 2]);
map.Add("one", 1);
map.Add("two", 2);
Check("Add two", 0);

map.Remove("one");
Check("Remove one", 1);

var fallback = new Snapshot(list.Count, map.Count, null);
if (CollectionDiagnostics.Observe(list, map, () => throw new MissingFieldException()) != fallback ||
    CollectionDiagnostics.Observe(list, map, () => (list.Count, 2, 0)) != fallback)
    throw new InvalidOperationException("Missing or inconsistent fields must leave only public counts.");

list.RemoveAt(0);
map.Add("three", 3);
Check("Reuse slot", 0);

void Check(string step, int expectedFree)
{
    var reflection = CollectionDiagnostics.WithReflection(list, map);
    var pnet = CollectionDiagnostics.WithPNet(list, map);
    Console.WriteLine($"{step,-14}{Format(reflection),-14}{Format(pnet)}");

    // Even identical fallbacks should fail this upgrade check.
    var expected = new Snapshot(list.Count, map.Count, expectedFree);
    if (reflection != expected || pnet != expected)
        throw new InvalidOperationException($"{step} expected {Format(expected)}. Check the package and runtime.");
}

static string Format(Snapshot value) =>
    $"{value.ListCount} / {value.LiveEntries} / {value.ReusableSlots?.ToString() ?? "?"}";
