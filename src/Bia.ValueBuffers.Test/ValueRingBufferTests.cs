using Bia.ValueBuffers;

namespace Bia.ValueBuffers.Test;

/// <summary>
/// Tests for <see cref="ValueRingBuffer{T}"/> covering basic operations,
/// overwrite-on-full semantics, bulk API, and error paths.
/// </summary>
public sealed class ValueRingBufferTests
{
    // ── Constructor guard ─────────────────────────────────────────────────────

    [Test]
    public async Task Constructor_EmptySpan_ThrowsArgumentException()
    {
        static void Run()
        {
            _ = new ValueRingBuffer<int>(Span<int>.Empty);
        }

        await Assert.That(Run).ThrowsExactly<ArgumentException>();
    }

    // ── Basic write / read ────────────────────────────────────────────────────

    [Test]
    public async Task WriteAndRead_SingleElement_ReturnsValue()
    {
        static int Run()
        {
            var rb = new ValueRingBuffer<int>(new int[4]);
            rb.Write(42);
            return rb.Read();
        }

        await Assert.That(Run()).IsEqualTo(42);
    }

    [Test]
    public async Task WriteAndRead_MultipleElements_ReturnsFIFOOrder()
    {
        static (int, int, int) Run()
        {
            var rb = new ValueRingBuffer<int>(new int[4]);
            rb.Write(1);
            rb.Write(2);
            rb.Write(3);
            return (rb.Read(), rb.Read(), rb.Read());
        }

        var (a, b, c) = Run();
        await Assert.That(a).IsEqualTo(1);
        await Assert.That(b).IsEqualTo(2);
        await Assert.That(c).IsEqualTo(3);
    }

    // ── Count / Capacity / IsEmpty / IsFull ───────────────────────────────────

    [Test]
    public async Task Properties_EmptyBuffer_ReportsCorrectState()
    {
        static (int count, int cap, bool empty, bool full) Run()
        {
            var rb = new ValueRingBuffer<int>(new int[4]);
            return (rb.Count, rb.Capacity, rb.IsEmpty, rb.IsFull);
        }

        var (count, cap, empty, full) = Run();
        await Assert.That(count).IsEqualTo(0);
        await Assert.That(cap).IsEqualTo(4);
        await Assert.That(empty).IsTrue();
        await Assert.That(full).IsFalse();
    }

    [Test]
    public async Task Properties_FullBuffer_ReportsCorrectState()
    {
        static (int count, bool empty, bool full) Run()
        {
            var rb = new ValueRingBuffer<int>(new int[3]);
            rb.Write(1);
            rb.Write(2);
            rb.Write(3);
            return (rb.Count, rb.IsEmpty, rb.IsFull);
        }

        var (count, empty, full) = Run();
        await Assert.That(count).IsEqualTo(3);
        await Assert.That(empty).IsFalse();
        await Assert.That(full).IsTrue();
    }

    // ── Overwrite-on-full ─────────────────────────────────────────────────────

    [Test]
    public async Task Write_WhenFull_OverwritesOldestElement()
    {
        static (int first, int second, int third) Run()
        {
            var rb = new ValueRingBuffer<int>(new int[3]);
            rb.Write(1);
            rb.Write(2);
            rb.Write(3);
            rb.Write(4); // overwrites 1
            return (rb.Read(), rb.Read(), rb.Read());
        }

        var (a, b, c) = Run();
        await Assert.That(a).IsEqualTo(2);
        await Assert.That(b).IsEqualTo(3);
        await Assert.That(c).IsEqualTo(4);
    }

    [Test]
    public async Task Write_WhenFull_CountRemainsAtCapacity()
    {
        static int Run()
        {
            var rb = new ValueRingBuffer<int>(new int[2]);
            rb.Write(1);
            rb.Write(2);
            rb.Write(3); // overwrites 1
            rb.Write(4); // overwrites 2
            return rb.Count;
        }

        await Assert.That(Run()).IsEqualTo(2);
    }

    // ── Peek ──────────────────────────────────────────────────────────────────

    [Test]
    public async Task Peek_ReturnsOldestWithoutRemoving()
    {
        static (int peeked, int count) Run()
        {
            var rb = new ValueRingBuffer<int>(new int[4]);
            rb.Write(10);
            rb.Write(20);
            int peeked = rb.Peek();
            return (peeked, rb.Count);
        }

        var (peeked, count) = Run();
        await Assert.That(peeked).IsEqualTo(10);
        await Assert.That(count).IsEqualTo(2);
    }

    // ── TryRead / TryPeek ─────────────────────────────────────────────────────

    [Test]
    public async Task TryRead_EmptyBuffer_ReturnsFalse()
    {
        static bool Run()
        {
            var rb = new ValueRingBuffer<int>(new int[4]);
            return rb.TryRead(out _);
        }

        await Assert.That(Run()).IsFalse();
    }

    [Test]
    public async Task TryRead_NonEmpty_ReturnsTrueAndValue()
    {
        static (bool ok, int val) Run()
        {
            var rb = new ValueRingBuffer<int>(new int[4]);
            rb.Write(99);
            bool ok = rb.TryRead(out int val);
            return (ok, val);
        }

        var (ok, val) = Run();
        await Assert.That(ok).IsTrue();
        await Assert.That(val).IsEqualTo(99);
    }

    [Test]
    public async Task TryPeek_EmptyBuffer_ReturnsFalse()
    {
        static bool Run()
        {
            var rb = new ValueRingBuffer<int>(new int[4]);
            return rb.TryPeek(out _);
        }

        await Assert.That(Run()).IsFalse();
    }

    [Test]
    public async Task TryPeek_NonEmpty_ReturnsTrueAndValue()
    {
        static (bool ok, int val) Run()
        {
            var rb = new ValueRingBuffer<int>(new int[4]);
            rb.Write(55);
            bool ok = rb.TryPeek(out int val);
            return (ok, val);
        }

        var (ok, val) = Run();
        await Assert.That(ok).IsTrue();
        await Assert.That(val).IsEqualTo(55);
    }

    // ── Error paths ───────────────────────────────────────────────────────────

    [Test]
    public async Task Read_EmptyBuffer_ThrowsInvalidOperation()
    {
        static void Run()
        {
            var rb = new ValueRingBuffer<int>(new int[4]);
            rb.Read();
        }

        await Assert.That(Run).ThrowsExactly<InvalidOperationException>();
    }

    [Test]
    public async Task Peek_EmptyBuffer_ThrowsInvalidOperation()
    {
        static void Run()
        {
            var rb = new ValueRingBuffer<int>(new int[4]);
            rb.Peek();
        }

        await Assert.That(Run).ThrowsExactly<InvalidOperationException>();
    }

    // ── Clear ─────────────────────────────────────────────────────────────────

    [Test]
    public async Task Clear_ResetsToEmpty()
    {
        static (int count, bool empty) Run()
        {
            var rb = new ValueRingBuffer<int>(new int[4]);
            rb.Write(1);
            rb.Write(2);
            rb.Clear();
            return (rb.Count, rb.IsEmpty);
        }

        var (count, empty) = Run();
        await Assert.That(count).IsEqualTo(0);
        await Assert.That(empty).IsTrue();
    }

    // ── Wrap-around ───────────────────────────────────────────────────────────

    [Test]
    public async Task WriteRead_WrapAround_MaintainsCorrectOrder()
    {
        static (int, int) Run()
        {
            var rb = new ValueRingBuffer<int>(new int[3]);
            rb.Write(1);
            rb.Write(2);
            rb.Read(); // remove 1, tail advances
            rb.Read(); // remove 2, tail advances
            rb.Write(3);
            rb.Write(4); // head wraps around
            return (rb.Read(), rb.Read());
        }

        var (a, b) = Run();
        await Assert.That(a).IsEqualTo(3);
        await Assert.That(b).IsEqualTo(4);
    }

    // ── Write(ReadOnlySpan<T>) bulk write ─────────────────────────────────────

    [Test]
    public async Task WriteSpan_FitsWithinCapacity_InsertsAllInOrder()
    {
        static (char, char, char) Run()
        {
            var rb = new ValueRingBuffer<char>(new char[8]);
            rb.Write("abc".AsSpan());
            return (rb.Read(), rb.Read(), rb.Read());
        }

        var (a, b, c) = Run();
        await Assert.That(a).IsEqualTo('a');
        await Assert.That(b).IsEqualTo('b');
        await Assert.That(c).IsEqualTo('c');
    }

    [Test]
    public async Task WriteSpan_ExceedsCapacity_OnlyLastNElementsRetained()
    {
        // capacity=3, write 5 bytes — only the last 3 survive
        static (byte, byte, byte) Run()
        {
            var rb = new ValueRingBuffer<byte>(new byte[3]);
            rb.Write(new byte[] { 1, 2, 3, 4, 5 });
            return (rb.Read(), rb.Read(), rb.Read());
        }

        var (a, b, c) = Run();
        await Assert.That(a).IsEqualTo((byte)3);
        await Assert.That(b).IsEqualTo((byte)4);
        await Assert.That(c).IsEqualTo((byte)5);
    }

    // ── CopyTo ───────────────────────────────────────────────────────────────

    [Test]
    public async Task CopyTo_SnapshotsInOrderWithoutRemoving()
    {
        static (char[], int) Run()
        {
            var rb = new ValueRingBuffer<char>(new char[4]);
            rb.Write('x');
            rb.Write('y');
            rb.Write('z');
            char[] dest = new char[3];
            rb.CopyTo(dest);
            return (dest, rb.Count); // count must still be 3
        }

        var (dest, count) = Run();
        await Assert.That(dest[0]).IsEqualTo('x');
        await Assert.That(dest[1]).IsEqualTo('y');
        await Assert.That(dest[2]).IsEqualTo('z');
        await Assert.That(count).IsEqualTo(3);
    }

    [Test]
    public async Task CopyTo_WrappedBuffer_CorrectOrder()
    {
        // Fill, read some, write more so head/tail wrap around, then snapshot.
        static char[] Run()
        {
            var rb = new ValueRingBuffer<char>(new char[3]);
            rb.Write('a');
            rb.Write('b');
            rb.Write('c');
            rb.Read(); // remove 'a', tail moves
            rb.Write('d'); // head wraps to index 0
            char[] dest = new char[3];
            rb.CopyTo(dest); // should be b,c,d
            return dest;
        }

        char[] result = Run();
        await Assert.That(result[0]).IsEqualTo('b');
        await Assert.That(result[1]).IsEqualTo('c');
        await Assert.That(result[2]).IsEqualTo('d');
    }

    [Test]
    public async Task CopyTo_DestinationTooSmall_ThrowsArgumentException()
    {
        static void Run()
        {
            var rb = new ValueRingBuffer<int>(new int[4]);
            rb.Write(1);
            rb.Write(2);
            rb.Write(3);
            rb.CopyTo(new int[2]); // needs 3, only 2 provided
        }

        await Assert.That(Run).ThrowsExactly<ArgumentException>();
    }

    [Test]
    public async Task CopyTo_EmptyBuffer_CopiesNothing()
    {
        static int[] Run()
        {
            var rb = new ValueRingBuffer<int>(new int[4]);
            int[] dest = new int[4];
            rb.CopyTo(dest); // Count == 0 → firstLen == 0, no segments copied
            return dest;
        }

        int[] result = Run();
        await Assert.That(result[0]).IsEqualTo(0);
        await Assert.That(result[1]).IsEqualTo(0);
    }

    // ── Write(ReadOnlySpan<T>) with wrap-around ───────────────────────────────

    [Test]
    public async Task WriteSpan_PartialFill_ThenBulkWrap_CorrectOrder()
    {
        // Start with 1 existing element so head is at index 1.
        // Bulk-write 3 elements to a capacity-3 buffer:
        // segment 1: slots [1..2], segment 2: slot [0] — head wraps.
        static (int, int, int) Run()
        {
            var rb = new ValueRingBuffer<int>(new int[3]);
            rb.Write(0); // head moves to 1
            rb.Read(); // tail moves to 1, count=0
            // Now head=1, tail=1, count=0.
            rb.Write(new[] { 10, 20, 30 }); // fills slots 1,2,0 with wrap
            return (rb.Read(), rb.Read(), rb.Read());
        }

        var (a, b, c) = Run();
        await Assert.That(a).IsEqualTo(10);
        await Assert.That(b).IsEqualTo(20);
        await Assert.That(c).IsEqualTo(30);
    }

    [Test]
    public async Task WriteSpan_ExceedsCapacity_WithExistingElements_RetainsLastN()
    {
        // Write 2 individual elements, then bulk-write 5 (> capacity 3).
        // Only the last 3 of the bulk survive; original 2 are gone.
        static (int, int, int) Run()
        {
            var rb = new ValueRingBuffer<int>(new int[3]);
            rb.Write(1);
            rb.Write(2);
            rb.Write(new[] { 10, 20, 30, 40, 50 }); // capacity=3 → last 3 survive
            return (rb.Read(), rb.Read(), rb.Read());
        }

        var (a, b, c) = Run();
        await Assert.That(a).IsEqualTo(30);
        await Assert.That(b).IsEqualTo(40);
        await Assert.That(c).IsEqualTo(50);
    }

    // ── Write(ReadOnlySpan<T>) empty span is a no-op ──────────────────────────

    [Test]
    public async Task WriteSpan_Empty_IsNoOp()
    {
        static (int count, int val) Run()
        {
            var rb = new ValueRingBuffer<int>(new int[4]);
            rb.Write(7);
            rb.Write(ReadOnlySpan<int>.Empty); // no-op
            return (rb.Count, rb.Read());
        }

        var (count, val) = Run();
        await Assert.That(count).IsEqualTo(1);
        await Assert.That(val).IsEqualTo(7);
    }

    // ── Indexer ──────────────────────────────────────────────────────────────

    [Test]
    public async Task Indexer_Zero_ReturnsOldestElement()
    {
        static int Run()
        {
            var rb = new ValueRingBuffer<int>(new int[4]);
            rb.Write(10);
            rb.Write(20);
            rb.Write(30);
            rb.Write(40);
            return rb[0];
        }

        await Assert.That(Run()).IsEqualTo(10);
    }

    [Test]
    public async Task Indexer_CountMinusOne_ReturnsNewestElement()
    {
        static int Run()
        {
            var rb = new ValueRingBuffer<int>(new int[4]);
            rb.Write(10);
            rb.Write(20);
            rb.Write(30);
            return rb[rb.Count - 1];
        }

        await Assert.That(Run()).IsEqualTo(30);
    }

    [Test]
    public async Task Indexer_NegativeIndex_ThrowsArgumentOutOfRangeException()
    {
        static void Run()
        {
            var rb = new ValueRingBuffer<int>(new int[4]);
            rb.Write(1);
            _ = rb[-1];
        }

        await Assert.That(Run).ThrowsExactly<ArgumentOutOfRangeException>();
    }

    [Test]
    public async Task Indexer_IndexEqualToCount_ThrowsArgumentOutOfRangeException()
    {
        static void Run()
        {
            var rb = new ValueRingBuffer<int>(new int[4]);
            rb.Write(1);
            _ = rb[1];
        }

        await Assert.That(Run).ThrowsExactly<ArgumentOutOfRangeException>();
    }

    [Test]
    public async Task Indexer_AfterWrapAround_ReturnsCorrectElements()
    {
        static (int oldest, int newest) Run()
        {
            // Capacity 4, write 6 items → oldest 2 are evicted
            var rb = new ValueRingBuffer<int>(new int[4]);
            rb.Write(1);
            rb.Write(2);
            rb.Write(3);
            rb.Write(4);
            rb.Write(5); // evicts 1
            rb.Write(6); // evicts 2
            return (rb[0], rb[rb.Count - 1]);
        }

        var (oldest, newest) = Run();
        await Assert.That(oldest).IsEqualTo(3);
        await Assert.That(newest).IsEqualTo(6);
    }

    // ── Drain ─────────────────────────────────────────────────────────────────

    [Test]
    public async Task Drain_MovesAllElementsToDestination()
    {
        static int[] Run()
        {
            var rb = new ValueRingBuffer<int>(new int[4]);
            rb.Write(10);
            rb.Write(20);
            rb.Write(30);
            int[] dest = new int[3];
            rb.Drain(dest);
            return dest;
        }

        await Assert.That(Run()).IsEquivalentTo(new[] { 10, 20, 30 });
    }

    [Test]
    public async Task Drain_ResetsCountToZero()
    {
        static int Run()
        {
            var rb = new ValueRingBuffer<int>(new int[4]);
            rb.Write(1);
            rb.Write(2);
            int[] dest = new int[2];
            rb.Drain(dest);
            return rb.Count;
        }

        await Assert.That(Run()).IsEqualTo(0);
    }

    [Test]
    public async Task Drain_TooSmallDestination_ThrowsArgumentException()
    {
        static void Run()
        {
            var rb = new ValueRingBuffer<int>(new int[4]);
            rb.Write(1);
            rb.Write(2);
            rb.Write(3);
            rb.Drain(new int[2]);
        }

        await Assert.That(Run).ThrowsExactly<ArgumentException>();
    }

    [Test]
    public async Task Drain_SubsequentWriteStartsFromBeginning()
    {
        static (int count, int first) Run()
        {
            var rb = new ValueRingBuffer<int>(new int[4]);
            rb.Write(1);
            rb.Write(2);
            rb.Drain(new int[2]);
            rb.Write(99);
            return (rb.Count, rb[0]);
        }

        var (count, first) = Run();
        await Assert.That(count).IsEqualTo(1);
        await Assert.That(first).IsEqualTo(99);
    }

    // ── ToArray ───────────────────────────────────────────────────────────────

    [Test]
    public async Task ToArray_EmptyBuffer_ReturnsEmptyArray()
    {
        static int[] Run()
        {
            var rb = new ValueRingBuffer<int>(new int[4]);
            return rb.ToArray();
        }

        await Assert.That(Run()).IsEquivalentTo(Array.Empty<int>());
    }

    [Test]
    public async Task ToArray_FullBuffer_ReturnsCorrectFIFOOrder()
    {
        static int[] Run()
        {
            var rb = new ValueRingBuffer<int>(new int[4]);
            rb.Write(10);
            rb.Write(20);
            rb.Write(30);
            rb.Write(40);
            return rb.ToArray();
        }

        await Assert.That(Run()).IsEquivalentTo(new[] { 10, 20, 30, 40 });
    }

    [Test]
    public async Task ToArray_PartialFill_ReturnsOnlyWrittenElements()
    {
        static int[] Run()
        {
            var rb = new ValueRingBuffer<int>(new int[8]);
            rb.Write(5);
            rb.Write(6);
            rb.Write(7);
            return rb.ToArray();
        }

        await Assert.That(Run()).IsEquivalentTo(new[] { 5, 6, 7 });
    }

    [Test]
    public async Task ToArray_AfterWrapAround_ReturnsCorrectFIFOOrder()
    {
        static int[] Run()
        {
            var rb = new ValueRingBuffer<int>(new int[4]);
            rb.Write(1);
            rb.Write(2);
            rb.Write(3);
            rb.Write(4);
            rb.Write(5); // evicts 1
            rb.Write(6); // evicts 2
            return rb.ToArray();
        }

        await Assert.That(Run()).IsEquivalentTo(new[] { 3, 4, 5, 6 });
    }
}
