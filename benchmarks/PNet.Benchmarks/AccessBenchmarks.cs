using System.Linq.Expressions;
using System.Reflection;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using PNet.System.IO;

namespace PNet.Benchmarks;

[MemoryDiagnoser, CategoriesColumn]
[GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByCategory)]
public class AccessBenchmarks
{
    // Amortize harness overhead. Every element contributes to the returned checksum.
    private const int Count = 32;
    private readonly MemoryStream[] _streams = Enumerable.Range(0, Count)
        .Select(i => new MemoryStream(new byte[Count * 2]) { Position = 2 * i }).ToArray();

    private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.NonPublic;
    private readonly FieldInfo _position = typeof(MemoryStream).GetField("_position", Instance)
        ?? throw new MissingFieldException("MemoryStream._position");
    private readonly MethodInfo _getPosition = typeof(MemoryStream).GetMethod("InternalGetPosition", Instance, Type.EmptyTypes)
        ?? throw new MissingMethodException("MemoryStream.InternalGetPosition()");
    private readonly Func<MemoryStream, int> _read;
    private readonly Action<MemoryStream, int> _write;
    private readonly Func<MemoryStream, int> _call;

    public AccessBenchmarks()
    {
        if (_position.FieldType != typeof(int) || _position.IsInitOnly || _getPosition.ReturnType != typeof(int))
            throw new InvalidOperationException("The stream member signatures have changed.");

        var stream = Expression.Parameter(typeof(MemoryStream));
        var value = Expression.Parameter(typeof(int));
        var position = Expression.Field(stream, _position);
        _read = Expression.Lambda<Func<MemoryStream, int>>(position, stream).Compile();
        _write = Expression.Lambda<Action<MemoryStream, int>>(Expression.Assign(position, value), stream, value).Compile();
        _call = _getPosition.CreateDelegate<Func<MemoryStream, int>>();
    }

    [Benchmark(OperationsPerInvoke = Count), BenchmarkCategory("Read")]
    public int ReadPublic()
    {
        int sum = 0;
        foreach (var stream in _streams) sum += (int)stream.Position;
        return sum;
    }

    [Benchmark(OperationsPerInvoke = Count), BenchmarkCategory("Read")]
    public int ReadPNet()
    {
        int sum = 0;
        foreach (var stream in _streams) sum += stream.p_position;
        return sum;
    }

    [Benchmark(OperationsPerInvoke = Count), BenchmarkCategory("Read")]
    public int ReadReflection()
    {
        int sum = 0;
        foreach (var stream in _streams) sum += (int)_position.GetValue(stream)!;
        return sum;
    }

    [Benchmark(OperationsPerInvoke = Count), BenchmarkCategory("Read")]
    public int ReadDelegate()
    {
        int sum = 0;
        foreach (var stream in _streams) sum += _read(stream);
        return sum;
    }

    [Benchmark(OperationsPerInvoke = Count), BenchmarkCategory("Write")]
    public int WritePublic()
    {
        int sum = 0;
        foreach (var stream in _streams)
        {
            stream.Position = (int)stream.Position ^ 1;
            sum += (int)stream.Position;
        }
        return sum;
    }

    [Benchmark(OperationsPerInvoke = Count), BenchmarkCategory("Write")]
    public int WritePNet()
    {
        int sum = 0;
        foreach (var stream in _streams)
        {
            stream.p_position = (int)stream.Position ^ 1;
            sum += (int)stream.Position;
        }
        return sum;
    }

    [Benchmark(OperationsPerInvoke = Count), BenchmarkCategory("Write")]
    public int WriteReflection()
    {
        int sum = 0;
        foreach (var stream in _streams)
        {
            _position.SetValue(stream, (int)stream.Position ^ 1);
            sum += (int)stream.Position;
        }
        return sum;
    }

    [Benchmark(OperationsPerInvoke = Count), BenchmarkCategory("Write")]
    public int WriteDelegate()
    {
        int sum = 0;
        foreach (var stream in _streams)
        {
            _write(stream, (int)stream.Position ^ 1);
            sum += (int)stream.Position;
        }
        return sum;
    }

    // The public Position getter is the equivalent operation for both read paths.
    [Benchmark(OperationsPerInvoke = Count), BenchmarkCategory("Call")]
    public int CallPublic()
    {
        int sum = 0;
        foreach (var stream in _streams) sum += (int)stream.Position;
        return sum;
    }

    [Benchmark(OperationsPerInvoke = Count), BenchmarkCategory("Call")]
    public int CallPNet()
    {
        int sum = 0;
        foreach (var stream in _streams) sum += stream.p_InternalGetPosition();
        return sum;
    }

    [Benchmark(OperationsPerInvoke = Count), BenchmarkCategory("Call")]
    public int CallReflection()
    {
        int sum = 0;
        foreach (var stream in _streams) sum += (int)_getPosition.Invoke(stream, null)!;
        return sum;
    }

    [Benchmark(OperationsPerInvoke = Count), BenchmarkCategory("Call")]
    public int CallDelegate()
    {
        int sum = 0;
        foreach (var stream in _streams) sum += _call(stream);
        return sum;
    }

    public void Verify()
    {
        // Every stream starts at an even position. Flipping the low bit twice restores it.
        const int initial = Count * (Count - 1);
        Func<int>[] reads = [ReadPublic, ReadPNet, ReadReflection, ReadDelegate,
                             CallPublic, CallPNet, CallReflection, CallDelegate];
        Func<int>[] writes = [WritePublic, WritePNet, WriteReflection, WriteDelegate];
        foreach (var read in reads)
            if (read() != initial) throw new InvalidOperationException($"{read.Method.Name} returned an incorrect sum.");

        foreach (var write in writes)
        {
            if (write() != initial + Count || reads.Any(read => read() != initial + Count) ||
                write() != initial || reads.Any(read => read() != initial))
                throw new InvalidOperationException($"{write.Method.Name} failed to change and restore positions.");
        }
    }
}
