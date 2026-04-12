using System.Buffers.Binary;
using System.Text;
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

    [Test]
    public async Task WriteTo_Stream_WritesWrittenSpan()
    {
        static byte[] Run()
        {
            var buf = new ValueByteBuffer(new byte[16]);
            buf.Write((byte)0xAA);
            buf.WriteUInt16LittleEndian(0x1234);

            using var stream = new MemoryStream();
            buf.WriteTo(stream);
            return stream.ToArray();
        }

        await Assert.That(Run()).IsEquivalentTo(new byte[] { 0xAA, 0x34, 0x12 });
    }

    [Test]
    public async Task WriteTo_NullStream_ThrowsArgumentNullException()
    {
        static void Run()
        {
            var buf = new ValueByteBuffer(new byte[8]);
            buf.WriteTo(null!);
        }

        await Assert.That(Run).ThrowsExactly<ArgumentNullException>();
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

    [Test]
    public async Task EnsureCapacity_PartiallyFilledBuffer_HonorsRequestedTotalCapacity()
    {
        static int Run()
        {
            var buf = new ValueByteBuffer(new byte[4]);
            buf.Write((byte)0xAA);
            buf.EnsureCapacity(20);
            return buf.Capacity;
        }

        await Assert.That(Run()).IsGreaterThanOrEqualTo(20);
    }

    [Test]
    public async Task EnsureCapacity_Negative_ThrowsArgumentOutOfRangeException()
    {
        static void Run()
        {
            var buf = new ValueByteBuffer(new byte[4]);
            buf.EnsureCapacity(-1);
        }

        await Assert.That(Run).ThrowsExactly<ArgumentOutOfRangeException>();
    }

    [Test]
    public async Task GetWritableSpan_NegativeCount_ThrowsArgumentOutOfRangeException()
    {
        static void Run()
        {
            var buf = new ValueByteBuffer(new byte[4]);
            _ = buf.GetWritableSpan(-1);
        }

        await Assert.That(Run).ThrowsExactly<ArgumentOutOfRangeException>();
    }

    [Test]
    public async Task AdvanceLength_NegativeCount_ThrowsArgumentOutOfRangeException()
    {
        static void Run()
        {
            var buf = new ValueByteBuffer(new byte[4]);
            buf.AdvanceLength(-1);
        }

        await Assert.That(Run).ThrowsExactly<ArgumentOutOfRangeException>();
    }

    [Test]
    public async Task AdvanceLength_BeyondCapacity_ThrowsArgumentOutOfRangeException()
    {
        static void Run()
        {
            var buf = new ValueByteBuffer(new byte[4]);
            buf.Write((byte)0xAA);
            buf.AdvanceLength(4);
        }

        await Assert.That(Run).ThrowsExactly<ArgumentOutOfRangeException>();
    }

    // ── Capacity property ───────────────────────────────────────────────────

    [Test]
    public async Task Capacity_ReflectsBackingBufferSize()
    {
        static int Run()
        {
            var buf = new ValueByteBuffer(new byte[32]);
            return buf.Capacity;
        }

        await Assert.That(Run()).IsEqualTo(32);
    }

    // ── Write(byte) grow path ───────────────────────────────────────────────

    [Test]
    public async Task WriteByte_ForcesGrow_AllBytesPreserved()
    {
        static byte[] Run()
        {
            // 2-byte initial buffer; writing 3 bytes forces Grow
            var buf = new ValueByteBuffer(new byte[2]);
            buf.Write((byte)0x01);
            buf.Write((byte)0x02);
            buf.Write((byte)0x03); // triggers Grow
            return buf.ToArray();
        }

        await Assert.That(Run()).IsEquivalentTo(new byte[] { 0x01, 0x02, 0x03 });
    }

    // ── Write(ReadOnlySpan<byte>) empty span is no-op ──────────────────────

    [Test]
    public async Task WriteSpan_EmptySpan_IsNoOp()
    {
        static int Run()
        {
            var buf = new ValueByteBuffer(new byte[8]);
            buf.Write(ReadOnlySpan<byte>.Empty);
            return buf.Length;
        }

        await Assert.That(Run()).IsEqualTo(0);
    }

    // ── WriteUInt16LittleEndian ─────────────────────────────────────────────

    [Test]
    public async Task WriteUInt16LittleEndian_VerifiedViaBinaryPrimitives()
    {
        static ushort Run()
        {
            var buf = new ValueByteBuffer(new byte[16]);
            buf.WriteUInt16LittleEndian(0xABCD);
            return BinaryPrimitives.ReadUInt16LittleEndian(buf.WrittenSpan);
        }

        await Assert.That(Run()).IsEqualTo((ushort)0xABCD);
    }

    // ── WriteInt16LittleEndian ─────────────────────────────────────────────

    [Test]
    public async Task WriteInt16LittleEndian_VerifiedViaBinaryPrimitives()
    {
        static short Run()
        {
            var buf = new ValueByteBuffer(new byte[16]);
            buf.WriteInt16LittleEndian(-1000);
            return BinaryPrimitives.ReadInt16LittleEndian(buf.WrittenSpan);
        }

        await Assert.That(Run()).IsEqualTo((short)-1000);
    }

    // ── WriteInt64LittleEndian ─────────────────────────────────────────────

    [Test]
    public async Task WriteInt64LittleEndian_VerifiedViaBinaryPrimitives()
    {
        static long Run()
        {
            var buf = new ValueByteBuffer(new byte[16]);
            buf.WriteInt64LittleEndian(long.MinValue);
            return BinaryPrimitives.ReadInt64LittleEndian(buf.WrittenSpan);
        }

        await Assert.That(Run()).IsEqualTo(long.MinValue);
    }

    // ── WriteSingleLittleEndian ────────────────────────────────────────────

    [Test]
    public async Task WriteSingleLittleEndian_VerifiedViaBinaryPrimitives()
    {
        static float Run()
        {
            var buf = new ValueByteBuffer(new byte[16]);
            buf.WriteSingleLittleEndian(3.14f);
            return BinaryPrimitives.ReadSingleLittleEndian(buf.WrittenSpan);
        }

        await Assert.That(Run()).IsEqualTo(3.14f);
    }

    // ── WriteDoubleLittleEndian ────────────────────────────────────────────

    [Test]
    public async Task WriteDoubleLittleEndian_VerifiedViaBinaryPrimitives()
    {
        static double Run()
        {
            var buf = new ValueByteBuffer(new byte[16]);
            buf.WriteDoubleLittleEndian(2.718281828);
            return BinaryPrimitives.ReadDoubleLittleEndian(buf.WrittenSpan);
        }

        await Assert.That(Run()).IsEqualTo(2.718281828);
    }

    // ── Grow path for primitive write methods ──────────────────────────────

    [Test]
    public async Task WriteUInt32LittleEndian_ForcesGrow_ValuePreserved()
    {
        static uint Run()
        {
            // 2-byte buffer forces Grow when writing 4 bytes
            var buf = new ValueByteBuffer(new byte[2]);
            buf.WriteUInt32LittleEndian(0xDEADBEEF);
            return BinaryPrimitives.ReadUInt32LittleEndian(buf.WrittenSpan);
        }

        await Assert.That(Run()).IsEqualTo(0xDEADBEEFu);
    }

    [Test]
    public async Task WriteInt32LittleEndian_ForcesGrow_ValuePreserved()
    {
        static int Run()
        {
            var buf = new ValueByteBuffer(new byte[2]);
            buf.WriteInt32LittleEndian(int.MinValue);
            return BinaryPrimitives.ReadInt32LittleEndian(buf.WrittenSpan);
        }

        await Assert.That(Run()).IsEqualTo(int.MinValue);
    }

    [Test]
    public async Task WriteUInt64LittleEndian_ForcesGrow_ValuePreserved()
    {
        static ulong Run()
        {
            var buf = new ValueByteBuffer(new byte[2]);
            buf.WriteUInt64LittleEndian(ulong.MaxValue);
            return BinaryPrimitives.ReadUInt64LittleEndian(buf.WrittenSpan);
        }

        await Assert.That(Run()).IsEqualTo(ulong.MaxValue);
    }

    [Test]
    public async Task WriteUnmanaged_ForcesGrow_ValuePreserved()
    {
        static int Run()
        {
            var buf = new ValueByteBuffer(new byte[2]);
            int val = 0x11223344;
            buf.WriteUnmanaged(in val);
            return BinaryPrimitives.ReadInt32LittleEndian(buf.WrittenSpan);
        }

        await Assert.That(Run()).IsEqualTo(0x11223344);
    }

    // ── GetWritableSpan grow path (without prior EnsureCapacity) ──────────

    [Test]
    public async Task GetWritableSpan_ForcesGrow_WritesCorrectly()
    {
        static byte[] Run()
        {
            // 2-byte buffer, request 8-byte span → forces Grow inside GetWritableSpan
            var buf = new ValueByteBuffer(new byte[2]);
            Span<byte> span = buf.GetWritableSpan(8);
            for (int i = 0; i < 8; i++)
                span[i] = (byte)(i + 1);
            buf.AdvanceLength(8);
            return buf.ToArray();
        }

        await Assert.That(Run()).IsEquivalentTo(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 });
    }

    // ── Grow → Grow (second pool-return path) ─────────────────────────────

    [Test]
    public async Task Grow_CalledTwice_SecondCallReturnsOldPoolArray()
    {
        static byte[] Run()
        {
            // 1-byte buffer: first write of 128 bytes promotes to pool,
            // second write of 512 bytes promotes again, returning the first rented array.
            var buf = new ValueByteBuffer(new byte[1]);
            buf.Write(new byte[128]);
            buf.Write(new byte[512]);
            return buf.ToArray();
        }

        // 640 bytes total must all survive the double grow
        await Assert.That(Run().Length).IsEqualTo(640);
    }

    // ── Grow paths for UInt16 / Int16 / Int64 / Single / Double ─────────────

    [Test]
    public async Task WriteUInt16LittleEndian_ForcesGrow_ValuePreserved()
    {
        static ushort Run()
        {
            var buf = new ValueByteBuffer(new byte[1]);
            buf.WriteUInt16LittleEndian(0x1234);
            return BinaryPrimitives.ReadUInt16LittleEndian(buf.WrittenSpan);
        }

        await Assert.That(Run()).IsEqualTo((ushort)0x1234);
    }

    [Test]
    public async Task WriteInt16LittleEndian_ForcesGrow_ValuePreserved()
    {
        static short Run()
        {
            var buf = new ValueByteBuffer(new byte[1]);
            buf.WriteInt16LittleEndian(short.MinValue);
            return BinaryPrimitives.ReadInt16LittleEndian(buf.WrittenSpan);
        }

        await Assert.That(Run()).IsEqualTo(short.MinValue);
    }

    [Test]
    public async Task WriteInt64LittleEndian_ForcesGrow_ValuePreserved()
    {
        static long Run()
        {
            var buf = new ValueByteBuffer(new byte[1]);
            buf.WriteInt64LittleEndian(long.MinValue);
            return BinaryPrimitives.ReadInt64LittleEndian(buf.WrittenSpan);
        }

        await Assert.That(Run()).IsEqualTo(long.MinValue);
    }

    [Test]
    public async Task WriteSingleLittleEndian_ForcesGrow_ValuePreserved()
    {
        static float Run()
        {
            var buf = new ValueByteBuffer(new byte[1]);
            buf.WriteSingleLittleEndian(float.MaxValue);
            return BinaryPrimitives.ReadSingleLittleEndian(buf.WrittenSpan);
        }

        await Assert.That(Run()).IsEqualTo(float.MaxValue);
    }

    [Test]
    public async Task WriteDoubleLittleEndian_ForcesGrow_ValuePreserved()
    {
        static double Run()
        {
            var buf = new ValueByteBuffer(new byte[1]);
            buf.WriteDoubleLittleEndian(double.MaxValue);
            return BinaryPrimitives.ReadDoubleLittleEndian(buf.WrittenSpan);
        }

        await Assert.That(Run()).IsEqualTo(double.MaxValue);
    }

    // ── WriteAsciiEncoded ─────────────────────────────────────────────────────

    [Test]
    public async Task WriteAsciiEncoded_AsciiString_BytesMatchAsciiValues()
    {
        static byte[] Run()
        {
            var buf = new ValueByteBuffer(new byte[16]);
            buf.WriteAsciiEncoded("Hello".AsSpan());
            return buf.ToArray();
        }

        await Assert.That(Run()).IsEquivalentTo(new byte[] { (byte)'H', (byte)'e', (byte)'l', (byte)'l', (byte)'o' });
    }

    [Test]
    public async Task WriteAsciiEncoded_EmptySpan_IsNoOp()
    {
        static int Run()
        {
            var buf = new ValueByteBuffer(new byte[8]);
            buf.WriteAsciiEncoded(ReadOnlySpan<char>.Empty);
            return buf.Length;
        }

        await Assert.That(Run()).IsEqualTo(0);
    }

    [Test]
    public async Task WriteAsciiEncoded_ForcesGrow_BytesPreserved()
    {
        static byte[] Run()
        {
            // 2-byte initial buffer, "ABCD" needs 4 bytes → forces Grow
            var buf = new ValueByteBuffer(new byte[2]);
            buf.WriteAsciiEncoded("ABCD".AsSpan());
            return buf.ToArray();
        }

        await Assert.That(Run()).IsEquivalentTo(new byte[] { (byte)'A', (byte)'B', (byte)'C', (byte)'D' });
    }

    [Test]
    public async Task WriteAsciiEncoded_LengthEqualsCharCount()
    {
        static int Run()
        {
            var buf = new ValueByteBuffer(new byte[32]);
            buf.WriteAsciiEncoded("Test123".AsSpan());
            return buf.Length;
        }

        await Assert.That(Run()).IsEqualTo(7);
    }

    // ── WriteEncoded ──────────────────────────────────────────────────────────

    [Test]
    public async Task WriteEncoded_Utf8Text_BytesMatchEncodingOutput()
    {
        static byte[] Run()
        {
            var buf = new ValueByteBuffer(new byte[4]);
            buf.WriteEncoded("Hello caf\u00E9".AsSpan(), Encoding.UTF8);
            return buf.ToArray();
        }

        await Assert.That(Run()).IsEquivalentTo(Encoding.UTF8.GetBytes("Hello caf\u00E9"));
    }

    [Test]
    public async Task WriteEncoded_NonUtf8Encoding_AppendsToExistingBytes()
    {
        static byte[] Run()
        {
            var buf = new ValueByteBuffer(new byte[4]);
            buf.Write((byte)0xFF);
            buf.WriteEncoded("Caf\u00E9".AsSpan(), Encoding.Latin1);
            return buf.ToArray();
        }

        await Assert.That(Run()).IsEquivalentTo(new byte[] { 0xFF, (byte)'C', (byte)'a', (byte)'f', 0xE9 });
    }

    [Test]
    public async Task WriteEncoded_EmptySpan_IsNoOp()
    {
        static int Run()
        {
            var buf = new ValueByteBuffer(new byte[8]);
            buf.WriteEncoded(ReadOnlySpan<char>.Empty, Encoding.UTF8);
            return buf.Length;
        }

        await Assert.That(Run()).IsEqualTo(0);
    }

    [Test]
    public async Task WriteEncoded_NullEncoding_ThrowsArgumentNullException()
    {
        static void Run()
        {
            var buf = new ValueByteBuffer(new byte[8]);
            buf.WriteEncoded("abc".AsSpan(), null!);
        }

        await Assert.That(Run).ThrowsExactly<ArgumentNullException>();
    }

    // ── WriteUtf8 ─────────────────────────────────────────────────────────────

    [Test]
    public async Task WriteUtf8_IntWithFormat_BytesMatchEncodingOutput()
    {
        static byte[] Run()
        {
            var buf = new ValueByteBuffer(new byte[4]);
            buf.WriteUtf8(255, "X4");
            return buf.ToArray();
        }

        await Assert.That(Run()).IsEquivalentTo(Encoding.UTF8.GetBytes(255.ToString("X4")));
    }

    [Test]
    public async Task WriteUtf8_WithProvider_AppendsToExistingBytes()
    {
        static byte[] Run()
        {
            var buf = new ValueByteBuffer(new byte[4]);
            buf.Write((byte)0x01);
            buf.WriteUtf8(1234567, "N0", System.Globalization.CultureInfo.InvariantCulture);
            return buf.ToArray();
        }

        byte[] expectedFormatted = Encoding.UTF8.GetBytes(
            1234567.ToString("N0", System.Globalization.CultureInfo.InvariantCulture)
        );
        byte[] expected = [0x01, .. expectedFormatted];
        await Assert.That(Run()).IsEquivalentTo(expected);
    }

    [Test]
    public async Task WriteUtf8_Guid_DefaultFormat_BytesMatchEncodingOutput()
    {
        static byte[] Run()
        {
            var value = new Guid("12345678-1234-1234-1234-123456789abc");
            var buf = new ValueByteBuffer(new byte[8]);
            buf.WriteUtf8(value);
            return buf.ToArray();
        }

        await Assert
            .That(Run())
            .IsEquivalentTo(Encoding.UTF8.GetBytes(new Guid("12345678-1234-1234-1234-123456789abc").ToString()));
    }

    [Test]
    public async Task WriteUtf8_LargeFormattedOutput_ForcesGrow()
    {
        static byte[] Run()
        {
            var buf = new ValueByteBuffer(new byte[1]);
            buf.WriteUtf8(1, "D50", System.Globalization.CultureInfo.InvariantCulture);
            return buf.ToArray();
        }

        await Assert
            .That(Run())
            .IsEquivalentTo(
                Encoding.UTF8.GetBytes(1.ToString("D50", System.Globalization.CultureInfo.InvariantCulture))
            );
    }

    // ── WriteInt32LittleEndianAll ─────────────────────────────────────────────

    [Test]
    public async Task WriteInt32LittleEndianAll_ValuesMatchIndividualWrites()
    {
        static (byte[] batch, byte[] individual) Run()
        {
            int[] values = [-1, 0, 1, int.MaxValue, int.MinValue];

            var bufBatch = new ValueByteBuffer(new byte[64]);
            bufBatch.WriteInt32LittleEndianAll(values.AsSpan());

            var bufIndividual = new ValueByteBuffer(new byte[64]);
            foreach (int v in values)
                bufIndividual.WriteInt32LittleEndian(v);

            return (bufBatch.ToArray(), bufIndividual.ToArray());
        }

        var (batch, individual) = Run();
        await Assert.That(batch).IsEquivalentTo(individual);
    }

    [Test]
    public async Task WriteInt32LittleEndianAll_EmptySpan_IsNoOp()
    {
        static int Run()
        {
            var buf = new ValueByteBuffer(new byte[8]);
            buf.WriteInt32LittleEndianAll(ReadOnlySpan<int>.Empty);
            return buf.Length;
        }

        await Assert.That(Run()).IsEqualTo(0);
    }

    [Test]
    public async Task WriteInt32LittleEndianAll_ForcesGrow_ValuesPreserved()
    {
        static byte[] Run()
        {
            // 1-byte initial buffer, 3 ints = 12 bytes → forces Grow
            var buf = new ValueByteBuffer(new byte[1]);
            buf.WriteInt32LittleEndianAll(new int[] { 1, 2, 3 }.AsSpan());
            return buf.ToArray();
        }

        var result = Run();
        await Assert.That(result.Length).IsEqualTo(12);
        await Assert.That(BinaryPrimitives.ReadInt32LittleEndian(result.AsSpan(0, 4))).IsEqualTo(1);
        await Assert.That(BinaryPrimitives.ReadInt32LittleEndian(result.AsSpan(4, 4))).IsEqualTo(2);
        await Assert.That(BinaryPrimitives.ReadInt32LittleEndian(result.AsSpan(8, 4))).IsEqualTo(3);
    }

    // ── WriteInt64LittleEndianAll ─────────────────────────────────────────────

    [Test]
    public async Task WriteInt64LittleEndianAll_ValuesMatchIndividualWrites()
    {
        static (byte[] batch, byte[] individual) Run()
        {
            long[] values = [-1L, 0L, 1L, long.MaxValue, long.MinValue];

            var bufBatch = new ValueByteBuffer(new byte[64]);
            bufBatch.WriteInt64LittleEndianAll(values.AsSpan());

            var bufIndividual = new ValueByteBuffer(new byte[64]);
            foreach (long v in values)
                bufIndividual.WriteInt64LittleEndian(v);

            return (bufBatch.ToArray(), bufIndividual.ToArray());
        }

        var (batch, individual) = Run();
        await Assert.That(batch).IsEquivalentTo(individual);
    }

    [Test]
    public async Task WriteInt64LittleEndianAll_EmptySpan_IsNoOp()
    {
        static int Run()
        {
            var buf = new ValueByteBuffer(new byte[8]);
            buf.WriteInt64LittleEndianAll(ReadOnlySpan<long>.Empty);
            return buf.Length;
        }

        await Assert.That(Run()).IsEqualTo(0);
    }

    [Test]
    public async Task WriteInt64LittleEndianAll_ForcesGrow_ValuesPreserved()
    {
        static byte[] Run()
        {
            // 1-byte initial buffer, 2 longs = 16 bytes → forces Grow
            var buf = new ValueByteBuffer(new byte[1]);
            buf.WriteInt64LittleEndianAll(new long[] { long.MinValue, long.MaxValue }.AsSpan());
            return buf.ToArray();
        }

        var result = Run();
        await Assert.That(result.Length).IsEqualTo(16);
        await Assert.That(BinaryPrimitives.ReadInt64LittleEndian(result.AsSpan(0, 8))).IsEqualTo(long.MinValue);
        await Assert.That(BinaryPrimitives.ReadInt64LittleEndian(result.AsSpan(8, 8))).IsEqualTo(long.MaxValue);
    }
}
