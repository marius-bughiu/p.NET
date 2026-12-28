using System.Reflection;
using System.Runtime.CompilerServices;

namespace PNet.Compatibility;

// Inspect the compiled library. Re-running the generator on a comparison runtime
// would silently drop the very targets that disappeared in that runtime.
internal sealed record AccessorSurface(string[] Manifest, string[] Missing, int Targets)
{
    private const BindingFlags Declared = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    public static AccessorSurface Inspect(IEnumerable<Type> extensions)
    {
        var sections = new SortedDictionary<string, List<string>>(StringComparer.Ordinal);
        var missing = new List<string>();
        int targets = 0;
        foreach (var type in extensions)
        {
            // Attribute-bearing stubs can live inside a generic holder. Keep their
            // targets in the public extension's section alongside its wrappers.
            var nested = type.GetNestedTypes(BindingFlags.NonPublic)
                .SelectMany(t => t.GetMethods(Declared | BindingFlags.Static))
                .Where(m => m.IsDefined(typeof(UnsafeAccessorAttribute)));
            foreach (var method in type.GetMethods(Declared | BindingFlags.Static).Concat(nested))
            {
                var attribute = method.GetCustomAttribute<UnsafeAccessorAttribute>();
                if (attribute is null && !method.IsPublic) continue;

                // C# 14 lowers the extension block to static implementations. The first
                // parameter is the receiver, including any open generic arguments.
                var parameters = method.GetParameters();
                if (parameters.Length == 0)
                    throw new InvalidOperationException($"Expected a receiver for {type.FullName}.{method.Name}.");
                var receiver = parameters[0].ParameterType;
                // A private method stub takes a struct by ref. Its target lives
                // on the struct itself. Keep public receiver signatures verbatim.
                if (attribute?.Kind == UnsafeAccessorKind.Method && !method.IsPublic &&
                    receiver.IsByRef && !parameters[0].IsIn && !parameters[0].IsOut &&
                    receiver.GetElementType() is { IsValueType: true } valueType)
                    receiver = valueType;

                var section = $"[{type.FullName} -> {receiver}]";
                if (!sections.TryGetValue(section, out var rows))
                    sections.Add(section, rows = []);

                var args = parameters[1..];
                string signature = Signature(method, args);
                if (attribute is null)
                {
                    rows.Add($"public {method.Name}{signature}");
                    continue;
                }

                targets++;
                var name = attribute.Name ?? method.Name;
                var target = $"{attribute.Kind} {name}{signature}";
                rows.Add(target);
                if (!Matches(receiver, attribute.Kind, name, method.ReturnType, args))
                    missing.Add($"{receiver} :: {target}");
            }
        }

        var manifest = sections.SelectMany(section =>
            section.Value.Order(StringComparer.Ordinal).Prepend(section.Key)).ToArray();
        return new(manifest, missing.Order(StringComparer.Ordinal).ToArray(), targets);
    }

    private static bool Matches(Type receiver, UnsafeAccessorKind kind, string name, Type result, ParameterInfo[] args)
    {
        const BindingFlags instance = Declared | BindingFlags.Instance;
        return kind switch
        {
            UnsafeAccessorKind.Field => args.Length == 0 &&
                receiver.GetField(name, instance)?.FieldType.MakeByRefType() == result,
            UnsafeAccessorKind.Method => receiver.GetMethods(instance).Any(candidate =>
                candidate.Name == name && !candidate.IsGenericMethod && candidate.ReturnType == result &&
                candidate.GetParameters().Select(p => p.ParameterType).SequenceEqual(args.Select(p => p.ParameterType))),
            // The generator currently emits only instance fields and non-generic instance methods.
            _ => throw new NotSupportedException($"Unsupported accessor kind {kind} for {receiver}.{name}"),
        };
    }

    private static string Signature(MethodInfo method, ParameterInfo[] parameters)
    {
        static string Generic(Type t)
        {
            var constraints = t.GetGenericParameterConstraints().Select(c => c.ToString()).Order(StringComparer.Ordinal);
            return t.Name + (t.GenericParameterAttributes == GenericParameterAttributes.None ? "" : ":" + t.GenericParameterAttributes)
                + string.Concat(constraints.Select(c => ":" + c));
        }

        static string Parameter(ParameterInfo p) =>
            (p.IsOut ? "out " : p.IsIn ? "in " : "") + p.ParameterType + " " + p.Name;

        var arguments = method.DeclaringType!.GetGenericArguments().Concat(method.GetGenericArguments()).ToArray();
        string generic = arguments.Length > 0 ? "<" + string.Join(",", arguments.Select(Generic)) + ">" : "";
        return generic + "(" + string.Join(",", parameters.Select(Parameter)) + "):" + method.ReturnType;
    }

    // Include the declaring type in diagnostics, even for common names such as _size.
    public static IEnumerable<string> Differences(string[] expected, string[] actual)
    {
        static IEnumerable<string> Expand(string[] lines)
        {
            string section = "";
            foreach (var line in lines)
            {
                if (line.StartsWith('[')) section = line + " ";
                else yield return section + line;
            }
        }
        if (expected.SequenceEqual(actual)) return [];
        var before = Expand(expected).ToArray();
        var after = Expand(actual).ToArray();
        var changes = before.Except(after).Select(line => "- " + line)
            .Concat(after.Except(before).Select(line => "+ " + line)).ToArray();
        return changes.Length > 0 ? changes : ["Manifest order or duplicate count changed."];
    }
}
