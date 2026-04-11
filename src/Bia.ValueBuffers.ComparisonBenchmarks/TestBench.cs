using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;

namespace Bia.ValueBuffers.ComparisonBenchmarks;

[GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByCategory, BenchmarkLogicalGroupRule.ByParams)]
[BenchmarkCategory("0")]
public class TestBench
{
    [Params(25_000)]
    public int Count { get; set; }

    [Benchmark(Baseline = true)]
    public string BiaValueBuffers_StringBuilder()
    {
        Span<char> buf = stackalloc char[64];
        var sb = new ValueStringBuilder(buf);
        sb.Append("Hello");
        sb.Append(", ");
        sb.Append("World");
        sb.Append('!');
        return sb.ToString();
    }
}
