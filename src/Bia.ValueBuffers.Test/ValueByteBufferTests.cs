using System.Buffers.Binary;
using Bia.ValueBuffers;

namespace Bia.ValueBuffers.Test;

/// <summary>
/// Tests for <see cref="ValueByteBuffer"/> covering all write methods,
/// growth, Clear, Dispose, CopyTo, and round-trip scenarios.
/// </summary>
public sealed class ValueByteBufferTests
{
    // ── IsEmpty on fresh buffer ───────────────────────────────────────────────

    [Test]
    public async Task WrittenSpan_FreshBuffer_IsEmpty()
    {
        static bool Run()
        {
            var buf = new ValueByteBuffer(new byte[16]);
            return buf.IsEmpty;
        }

        await Assert.That(Run()).IsTrue();
    }

    // ── Write(byte) ───────────────────────────────────────────────────────────

    [Test]
    public async Task WriteByte_AppearsAtCorrectIndex()
    {
        static (byte first, byte second, int len) Run()
        {
            var buf = new ValueByteBuffer(new byte[8]);
            buf.Write((byte)0xAA);
            buf.Write((byte)0xBB);
            return (buf.WrittenSpan[0], buf.WrittenSpan[1], buf.Length);
        }

        var (first, second, len) = Run();
        await Assert.That(first).IsEqualTo((byte)0xAA);
        await Assert.That(second).IsEqualTo((byte)0xBB);
        await Assert.That(len).IsEqualTo(2);
    }

    // ── Write(ReadOnlySpan<byte>) ─────────────────────────────────────────────

    [Test]
    public async Task WriteSpan_BulkDataMatchesInput()
    {
        static byte[] Run()
        {
            byte[] input = [1, 2, 3, 4, 5];
            var buf = new ValueByteBuffer(new byte[16]);
            buf.Write(input.AsSpan());
            return buf.ToArray();
        }

        await Assert.That(Run()).IsEquivalentTo(new byte[] { 1, 2, 3, 4, 5 });
    }

    // ── WriteUInt32LittleEndian ───────────────────────────────────────────────

    [Test]
    public async Task WriteUInt32LittleEndian_VerifiedViaBinaryPrimitives()
    {
        static uint Run()
        {
            var buf = new ValueByteBuffer(new byte[16]);
            buf.WriteUInt32LittleEndian(0xDEADBEEF);
            return BinaryPrimitives.ReadUInt32LittleEndian(buf.WrittenSpan);
        }

        await Assert.That(Run()).IsEqualTo(0xDEADBEEF);
    }

    // ── WriteInt32LittleEndian ────────────────────────────────────────────────

    [Test]
    public async Task WriteInt32LittleEndian_VerifiedViaBinaryPrimitives()
    {
        static int Run()
        {
            var buf = new ValueByteBuffer(new byte[16]);
            buf.WriteInt32LittleEndian(-42);
            return BinaryPrimitives.ReadInt32LittleEndian(buf.WrittenSpan);
        }

        await Assert.That(Run()).IsEqualTo(-42);
    }

    // ── WriteUnmanaged<int> matches WriteInt32LittleEndian ────────────────────

    [Test]
    public async Task WriteUnmanaged_Int_MatchesInt32LittleEndian()
    {
        static (byte[] unmanaged, byte[] explicit_) Run()
        {
            const int Value = 0x12345678;

            var bufA = new ValueByteBuffer(new byte[16]);
            int val = Value;
            bufA.WriteUnmanaged(in val);

            var bufB = new ValueByteBuffer(new byte[16]);
            bufB.WriteInt32LittleEndian(Value);

            return (bufA.ToArray(), bufB.ToArray());
        }

        var (unmanaged, explicit_) = Run();
        await Assert.That(unmanaged).IsEquivalentTo(explicit_);
    }

    // ── Growth past initial buffer ────────────────────────────────────────────

    [Test]
    public async Task Write_PastInitialBuffer_GrowsAndPreservesAllBytes()
    {
        static byte[] Run()
        {
            // 4-byte initial buffer, write 8 bytes → forces Grow
            var buf = new ValueByteBuffer(new byte[4]);
            byte[] data = [1, 2, 3, 4, 5, 6, 7, 8];
            buf.Write(data.AsSpan());
            return buf.ToArray();
        }

        await Assert.That(Run()).IsEquivalentTo(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 });
    }

    // ── Clear ──────────────────────────────────────────────────────────────────

    [Test]
    public async Task Clear_ResetsLength_SubsequentWritesStartFromZero()
    {
        static (int lenAfterClear, byte first) Run()
        {
            var buf = new ValueByteBuffer(new byte[16]);
            buf.Write((byte)0xFF);
            buf.Write((byte)0xFF);
            buf.Clear();
            buf.Write((byte)0x42);
            return (buf.Length, buf.WrittenSpan[0]);
        }

        var (len, first) = Run();
        await Assert.That(len).IsEqualTo(1);
        await Assert.That(first).IsEqualTo((byte)0x42);
    }

    // ── Dispose ───────────────────────────────────────────────────────────────

    [Test]
    public async Task Dispose_AfterPoolGraduation_DoesNotThrow()
    {
        static void Run()
        {
            // 1-byte initial buffer forces pool graduation
            var buf = new ValueByteBuffer(new byte[1]);
            buf.Write(new byte[512]);
            buf.Dispose();
        }

        await Assert.That(Run).ThrowsNothing();
    }

    // ── CopyTo ────────────────────────────────────────────────────────────────

    [Test]
    public async Task CopyTo_DestinationMatchesWrittenSpan()
    {
        static (byte[] dest, byte[] written) Run()
        {
            var buf = new ValueByteBuffer(new byte[16]);
            buf.WriteUInt32LittleEndian(0xCAFEBABE);
            byte[] dest = new byte[buf.Length];
            buf.CopyTo(dest);
            return (dest, buf.WrittenSpan.ToArray());
        }

        var (dest, written) = Run();
        await Assert.That(dest).IsEquivalentTo(written);
    }

    // ── Round-trip: multiple primitives ──────────────────────────────────────

    [Test]
    public async Task RoundTrip_MultiplePrimitives_CorrectOffsets()
    {
        static (uint u32, int i32, ulong u64) Run()
        {
            var buf = new ValueByteBuffer(new byte[64]);
            buf.WriteUInt32LittleEndian(0x01020304);
            buf.WriteInt32LittleEndian(-1);
            buf.WriteUInt64LittleEndian(0xFEDCBA9876543210UL);

            var span = buf.WrittenSpan;
            uint u32 = BinaryPrimitives.ReadUInt32LittleEndian(span[..4]);
            int i32 = BinaryPrimitives.ReadInt32LittleEndian(span[4..8]);
            ulong u64 = BinaryPrimitives.ReadUInt64LittleEndian(span[8..]);
            return (u32, i32, u64);
        }

        var (u32, i32, u64) = Run();
        await Assert.That(u32).IsEqualTo(0x01020304u);
        await Assert.That(i32).IsEqualTo(-1);
        await Assert.That(u64).IsEqualTo(0xFEDCBA9876543210UL);
    }

    // ── EnsureCapacity + GetWritableSpan + AdvanceLength ────────────────────

    [Test]
    public async Task GetWritableSpan_AdvanceLength_WritesCorrectly()
    {
        static byte[] Run()
        {
            var buf = new ValueByteBuffer(new byte[4]);
            buf.EnsureCapacity(8);
            Span<byte> slice = buf.GetWritableSpan(4);
            slice[0] = 0xAA;
            slice[1] = 0xBB;
            slice[2] = 0xCC;
            slice[3] = 0xDD;
            buf.AdvanceLength(4);
            return buf.ToArray();
        }

        await Assert.That(Run()).IsEquivalentTo(new byte[] { 0xAA, 0xBB, 0xCC, 0xDD });
    }
}
