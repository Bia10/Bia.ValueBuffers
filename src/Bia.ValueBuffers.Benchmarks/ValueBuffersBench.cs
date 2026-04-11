using BenchmarkDotNet.Attributes;

namespace Bia.ValueBuffers.Benchmarks;

[MemoryDiagnoser]
public class ValueBuffersBench
{
    [Benchmark]
    public string ValueStringBuilder_HelloWorld()
    {
        Span<char> buf = stackalloc char[64];
        var sb = new ValueStringBuilder(buf);
        sb.Append("Hello");
        sb.Append(", ");
        sb.Append("World");
        sb.Append('!');
        return sb.ToString();
    }

    [Benchmark]
    public int ValueRingBuffer_WriteRead()
    {
        Span<int> ring = stackalloc int[8];
        var rb = new ValueRingBuffer<int>(ring);
        for (int i = 0; i < 8; i++)
            rb.Write(i);
        return rb.Read();
    }
}
