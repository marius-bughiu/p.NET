# Measure MemoryStream access

From a clean clone with the .NET 10 SDK and Git, run this command at the repository root.

```sh
dotnet run --project benchmarks/PNet.Benchmarks -c Release
```

The first run restores packages and builds p.NET from this checkout. The default BenchmarkDotNet ShortRun measures all 12 cases. It uses one launch, three warmups and three measurement iterations per case. The [reference run](results/memorystream.md) shows how to read the output.

The runner writes `BenchmarkDotNet.Artifacts/results/access.md` with the source revision, OS, CPU, runtime and results. Save a copy before running again. The revision identifies the build commit. Use a clean tree to avoid unrecorded local changes.

For an offline run, populate a local NuGet feed with the required packages first. Set the `RestoreSources` environment variable to that feed's absolute path for this shell. BenchmarkDotNet restores its generated project too, so `--no-restore` on the outer command alone does not ensure an offline run.

## Check one thing quickly

Run all correctness checks without taking timings. This is the command CI uses on Linux and Windows.

```sh
dotnet run --project benchmarks/PNet.Benchmarks -c Release -- --verify
```

To time just the four field reads, pass a BenchmarkDotNet filter.

```sh
dotnet run --project benchmarks/PNet.Benchmarks -c Release -- --filter "*Read*" --job Short
```

For a longer comparison, pass `-- --filter "*"` to use BenchmarkDotNet's default job. Keep the same job for both revisions.

## What the numbers cover

Each invocation loops over 32 in-memory streams and returns a checksum. BenchmarkDotNet divides by 32. The reported operation includes the loop, receiver lookup and summation. The streams have zero origin and positions between 0 and 63, all within their buffers.

| Case | Public operation | p.NET | Reflection | Cached delegate |
|---|---|---|---|---|
| Read | `Position` getter | `p_position` | `FieldInfo.GetValue` | Compiled field read |
| Write | `Position` setter | `p_position = value` | `FieldInfo.SetValue` | Compiled field assignment |
| Call | `Position` getter | `p_InternalGetPosition()` | `MethodInfo.Invoke` | `CreateDelegate` |

The public getter is the same baseline in the read and call groups. Each write reads the public position, flips its low bit and reads the result back through the public property. That property uses a `long` and validates assignments. The private position is an `int`. These paths produce equivalent results for this fixture. Use public APIs for ordinary streams, particularly sliced buffers with a nonzero origin.

Member lookup, stream creation and delegate compilation happen before timing. Reflection boxes integer values in the measured loop. The delegates are strongly typed. Results describe warmed-up access on this fixture. They cannot establish a universal cost per accessor, deployment compatibility or startup cost.

The runner checks all eight readers before and after each setter changes and restores the positions. If the runtime cannot bind a required member or results disagree, the run exits with an error before measuring. A source build can also fail at compile time if the generator no longer emits a member.

## Compare revisions

1. Use the same computer, power mode, runtime patch, architecture and command. Close competing workloads and record the clean Git revision for each build.
2. Compare the same rows, including allocation counts and BenchmarkDotNet's error column. Values indistinguishable from the empty harness are below measurement resolution. They do not prove an operation is free.
3. Before release, investigate a repeatable change above 10% or new allocations on the p.NET read path. Repeat noisy results with a longer job. Avoid percentage comparisons near the measurement floor.
