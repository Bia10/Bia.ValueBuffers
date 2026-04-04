using System.Text;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Columns;
using BenchmarkDotNet.Configs;

namespace Bia.ValueBuffers.Benchmarks;

/// <summary>
/// Compares <see cref="ValueStringBuilder"/> against <see cref="StringBuilder"/> across three
/// usage patterns — appending strings, appending individual chars, and a realistic mixed workload —
/// at small (fits stack buffer), medium (one grow), and large (many grows) payload sizes.
/// </summary>
/// <remarks>
/// Run with: <c>dotnet run -c Release</c>
/// </remarks>
[MemoryDiagnoser]
[GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByCategory)]
[CategoriesColumn]
[HideColumns(Column.Job, Column.RatioSD, Column.AllocRatio)]
public class ValueStringBuilderBenchmarks
{
    // 14 chars per word.
    // N=10  →  140 chars → fits in the 256-char stack buffer (no grow)
    // N=100 → 1 400 chars → requires ~1-2 grows into ArrayPool
    // N=500 → 7 000 chars → multiple grows
    private const string Word = "Hello, World! ";
    private const int InitialBufferSize = 256;

    [Params(10, 100, 500)]
    public int N { get; set; }

    // ── AppendString ─────────────────────────────────────────────────────────

    [BenchmarkCategory("AppendString"), Benchmark(Baseline = true)]
    public string AppendString_StringBuilder()
    {
        var sb = new StringBuilder();
        for (int i = 0; i < N; i++)
            sb.Append(Word);
        return sb.ToString();
    }

    [BenchmarkCategory("AppendString"), Benchmark]
    public string AppendString_ValueStringBuilder()
    {
        Span<char> buffer = stackalloc char[InitialBufferSize];
        var vsb = new ValueStringBuilder(buffer);
        for (int i = 0; i < N; i++)
            vsb.Append(Word);
        return vsb.ToString();
    }

    /// <summary>
    /// Demonstrates that pre-sizing with <see cref="ValueStringBuilder.EnsureCapacity"/> closes
    /// the performance gap at large N by eliminating intermediate grows and their memcpy cost.
    /// </summary>
    [BenchmarkCategory("AppendString"), Benchmark]
    public string AppendString_ValueStringBuilder_WithCapacity()
    {
        Span<char> buffer = stackalloc char[InitialBufferSize];
        var vsb = new ValueStringBuilder(buffer);
        vsb.EnsureCapacity(N * Word.Length);
        for (int i = 0; i < N; i++)
            vsb.Append(Word);
        return vsb.ToString();
    }

    // ── AppendChar ───────────────────────────────────────────────────────────

    [BenchmarkCategory("AppendChar"), Benchmark(Baseline = true)]
    public string AppendChar_StringBuilder()
    {
        var sb = new StringBuilder();
        for (int i = 0; i < N; i++)
            foreach (char c in Word)
                sb.Append(c);
        return sb.ToString();
    }

    [BenchmarkCategory("AppendChar"), Benchmark]
    public string AppendChar_ValueStringBuilder()
    {
        Span<char> buffer = stackalloc char[InitialBufferSize];
        var vsb = new ValueStringBuilder(buffer);
        for (int i = 0; i < N; i++)
            foreach (char c in Word)
                vsb.Append(c);
        return vsb.ToString();
    }

    [BenchmarkCategory("AppendChar"), Benchmark]
    public string AppendChar_ValueStringBuilder_WithCapacity()
    {
        Span<char> buffer = stackalloc char[InitialBufferSize];
        var vsb = new ValueStringBuilder(buffer);
        vsb.EnsureCapacity(N * Word.Length);
        for (int i = 0; i < N; i++)
            foreach (char c in Word)
                vsb.Append(c);
        return vsb.ToString();
    }

    // ── Mixed (realistic log/format pattern) ────────────────────────────────

    [BenchmarkCategory("Mixed"), Benchmark(Baseline = true)]
    public string Mixed_StringBuilder()
    {
        var sb = new StringBuilder();
        for (int i = 0; i < N; i++)
        {
            sb.Append('[');
            sb.Append(i);
            sb.Append("] ");
            sb.Append(Word);
            sb.Append('\n');
        }
        return sb.ToString();
    }

    [BenchmarkCategory("Mixed"), Benchmark]
    public string Mixed_ValueStringBuilder()
    {
        Span<char> buffer = stackalloc char[InitialBufferSize];
        var vsb = new ValueStringBuilder(buffer);
        for (int i = 0; i < N; i++)
        {
            vsb.Append('[');
            vsb.Append(i);
            vsb.Append("] ");
            vsb.Append(Word);
            vsb.Append('\n');
        }
        return vsb.ToString();
    }

    // ── AsSpan (zero-allocation read path, VSB only) ─────────────────────────

    /// <summary>
    /// Shows the cost of the build phase alone when no heap string is needed
    /// (e.g. writing to a stream via the span). No <see cref="StringBuilder"/> equivalent
    /// exists because <see cref="StringBuilder"/> cannot expose a contiguous char span
    /// without allocating. Marked as baseline so BenchmarkDotNet does not emit a warning
    /// about a missing baseline in this single-entry category.
    /// </summary>
    [BenchmarkCategory("AsSpan"), Benchmark(Baseline = true)]
    public int AsSpan_ValueStringBuilder()
    {
        Span<char> buffer = stackalloc char[InitialBufferSize];
        var vsb = new ValueStringBuilder(buffer);
        for (int i = 0; i < N; i++)
            vsb.Append(Word);

        // Consume the length so the JIT cannot elide the work.
        int len = vsb.AsSpan().Length;
        vsb.Dispose();
        return len;
    }

    // ── MixedDouble (numeric formatting without ToString allocation) ──────────

    [BenchmarkCategory("MixedDouble"), Benchmark(Baseline = true)]
    public string MixedDouble_StringBuilder()
    {
        var sb = new StringBuilder();
        double step = 1.0 / N;
        for (int i = 0; i < N; i++)
        {
            sb.Append('[');
            sb.Append(i * step);
            sb.Append("] ");
            sb.Append(Word);
            sb.Append('\n');
        }
        return sb.ToString();
    }

    [BenchmarkCategory("MixedDouble"), Benchmark]
    public string MixedDouble_ValueStringBuilder()
    {
        Span<char> buffer = stackalloc char[InitialBufferSize];
        var vsb = new ValueStringBuilder(buffer);
        double step = 1.0 / N;
        for (int i = 0; i < N; i++)
        {
            vsb.Append('[');
            vsb.Append(i * step);
            vsb.Append("] ");
            vsb.Append(Word);
            vsb.Append('\n');
        }
        return vsb.ToString();
    }
}
