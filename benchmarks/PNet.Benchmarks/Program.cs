using System.Reflection;
using System.Runtime.InteropServices;
using BenchmarkDotNet.Exporters;
using BenchmarkDotNet.Loggers;
using BenchmarkDotNet.Running;
using PNet.Benchmarks;

try
{
    new AccessBenchmarks().Verify();
}
catch (Exception error) when (error is MemberAccessException or TypeLoadException or InvalidOperationException
    or TargetInvocationException or NotSupportedException or ArgumentException)
{
    Console.Error.WriteLine($"Access benchmarks unavailable on {RuntimeInformation.FrameworkDescription}. " +
        $"Verify MemoryStream._position and MemoryStream.InternalGetPosition() before timing. {error.GetBaseException().Message}");
    return 1;
}

if (args is ["--verify"])
{
    Console.WriteLine("All 12 access cases agree. Timings skipped.");
    return 0;
}

string? revision = Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()
    ?.InformationalVersion.Split('+').ElementAtOrDefault(1);
string[] options = args.Length == 0 ? ["--filter", "*", "--job", "Short"] : args;
var summaries = BenchmarkSwitcher.FromAssembly(typeof(AccessBenchmarks).Assembly).Run(options).ToArray();
if (summaries.Length == 0 || summaries.Any(s => s.HasCriticalValidationErrors ||
    s.Reports.Length == 0 || s.Reports.Any(r => !r.Success)))
    return 1;

var path = Path.Combine(summaries[0].ResultsDirectoryPath, "access.md");
using var writer = File.CreateText(path);
writer.WriteLine("# MemoryStream access");
writer.WriteLine();
writer.WriteLine($"Source revision `{revision ?? "unavailable"}`");
writer.WriteLine();
writer.WriteLine("Values include looping and checksums. Writes include a public read before and after the change.");
writer.WriteLine();
foreach (var summary in summaries)
    MarkdownExporter.GitHub.ExportToLog(summary, new StreamLogger(writer));
Console.WriteLine($"Report saved to {path}");
return 0;
