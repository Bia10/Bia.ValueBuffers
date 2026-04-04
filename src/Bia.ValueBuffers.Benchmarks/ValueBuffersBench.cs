using BenchmarkDotNet.Attributes;

namespace Bia.ValueBuffers.Benchmarks;

public class ValueBuffersBench
{
    [Benchmark]
    public void Empty() => ValueBuffers.Empty();
}
