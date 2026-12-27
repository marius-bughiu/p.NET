# MemoryStream access

Source revision `a35217ff63bbfcb95897f1aa5f58676730b08002`

Values include looping and checksums. Writes include a public read before and after the change.

```

BenchmarkDotNet v0.14.0, macOS 27.0.1 (26A434) [Darwin 27.0.0]
Apple M4, 1 CPU, 10 logical and 10 physical cores
.NET SDK 10.0.302
  [Host]   : .NET 10.0.10 (10.0.1026.32716), Arm64 RyuJIT AdvSIMD
  ShortRun : .NET 10.0.10 (10.0.1026.32716), Arm64 RyuJIT AdvSIMD

Job=ShortRun  IterationCount=3  LaunchCount=1
WarmupCount=3

```
| Method          | Categories | Mean      | Error     | StdDev    | Gen0   | Allocated |
|---------------- |----------- |----------:|----------:|----------:|-------:|----------:|
| CallPublic      | Call       | 0.3699 ns | 0.0774 ns | 0.0042 ns |      - |         - |
| CallPNet        | Call       | 0.2674 ns | 0.2385 ns | 0.0131 ns |      - |         - |
| CallReflection  | Call       | 5.8845 ns | 2.0049 ns | 0.1099 ns | 0.0029 |      24 B |
| CallDelegate    | Call       | 1.3516 ns | 0.4811 ns | 0.0264 ns |      - |         - |
|                 |            |           |           |           |        |           |
| ReadPublic      | Read       | 0.3619 ns | 0.0165 ns | 0.0009 ns |      - |         - |
| ReadPNet        | Read       | 0.2611 ns | 0.0768 ns | 0.0042 ns |      - |         - |
| ReadReflection  | Read       | 4.7980 ns | 0.2675 ns | 0.0147 ns | 0.0029 |      24 B |
| ReadDelegate    | Read       | 0.9106 ns | 0.8140 ns | 0.0446 ns |      - |         - |
|                 |            |           |           |           |        |           |
| WritePublic     | Write      | 0.9772 ns | 0.9608 ns | 0.0527 ns |      - |         - |
| WritePNet       | Write      | 0.6024 ns | 0.4542 ns | 0.0249 ns |      - |         - |
| WriteReflection | Write      | 6.7822 ns | 0.6311 ns | 0.0346 ns | 0.0029 |      24 B |
| WriteDelegate   | Write      | 0.9487 ns | 0.0383 ns | 0.0021 ns |      - |         - |

## Reading this run

Measured from the [benchmark source](https://github.com/marius-bughiu/p.NET/commit/a35217ff63bbfcb95897f1aa5f58676730b08002) on 2026-12-27. The Release build used the repository's generated p.NET library. Run `dotnet run --project benchmarks/PNet.Benchmarks -c Release` from the repository root to repeat the [procedure](../README.md).

- BenchmarkDotNet reports one element of a 32-stream batch. Error is half the 99.9% confidence interval for the mean. Gen0 is the number of generation 0 collections per 1,000 operations. A dash in Allocated means no managed allocation was measured.
- The allocation result is the clearest observation. Reflection boxed each position. The public, p.NET and typed delegate rows showed no measured managed allocation per element.
- The host had concurrent workloads. There were only three timed iterations per case, and the intervals are wide for some rows. Near-zero differences are below useful measurement resolution for a single call. Avoid ranking the fastest paths by these means or treating them as zero-cost.
- The streams had zero origin and legal positions. Public access includes checks and conversions that a private field read or write can omit. Outside these conditions the operations can differ in behavior.
