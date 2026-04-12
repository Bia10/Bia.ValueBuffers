using System.Buffers;
using System.Buffers.Binary;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace Bia.ValueBuffers;

/// <summary>
/// Stack-allocated, <see cref="ArrayPool{T}"/>-backed byte buffer for zero-allocation
/// binary data assembly.
/// </summary>
/// <remarks>
/// Uses a caller-supplied initial <see cref="Span{T}"/> (typically <c>stackalloc byte[N]</c>)
/// as the first backing store. When that span is exhausted the buffer transparently graduates
/// to a rented <see cref="ArrayPool{T}"/> buffer, doubling capacity on each grow.
/// <para>
/// <b>Lifetime:</b> Call <see cref="Dispose()"/> or use <c>using var</c> to return any rented
/// pool buffer. <see cref="ToArray()"/> does <em>not</em> dispose the buffer.
/// </para>
/// </remarks>
[StructLayout(LayoutKind.Auto)]
public ref struct ValueByteBuffer
{
    private byte[]? _arrayFromPool;
    private Span<byte> _bytes;

    /// <summary>
    /// Initializes the buffer with a caller-supplied initial backing store.
    /// </summary>
    /// <param name="initialBuffer">
    /// The initial backing storage — typically a <c>stackalloc byte[N]</c> span.
    /// The buffer takes ownership of this span for the duration of its lifetime.
    /// </param>
    public ValueByteBuffer(Span<byte> initialBuffer)
    {
        _bytes = initialBuffer;
        Length = 0;
    }

    /// <summary>Number of bytes currently written.</summary>
    public int Length { readonly get; private set; }

    /// <summary>Total capacity of the current backing buffer.</summary>
    public readonly int Capacity => _bytes.Length;

    /// <summary>Returns the written bytes as a read-only span.</summary>
    public readonly ReadOnlySpan<byte> WrittenSpan => _bytes[..Length];

    /// <summary>Whether no bytes have been written.</summary>
    public readonly bool IsEmpty => Length == 0;

    /// <summary>Writes a single byte.</summary>
    /// <param name="value">The byte to write.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Write(byte value)
    {
        if (Length >= _bytes.Length)
            Grow(1);
        _bytes[Length++] = value;
    }

    /// <summary>Writes all bytes from <paramref name="data"/>.</summary>
    /// <param name="data">The bytes to write. An empty span is a no-op.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Write(ReadOnlySpan<byte> data)
    {
        if (data.IsEmpty)
            return;
        if (Length + data.Length > _bytes.Length)
            Grow(data.Length);
        data.CopyTo(_bytes[Length..]);
        Length += data.Length;
    }

    /// <summary>
    /// Encodes <paramref name="value"/> as ASCII bytes and writes them into the buffer.
    /// Each source character maps to exactly one byte. Non-ASCII characters produce the
    /// ASCII substitution byte <c>0x3F</c> (<c>'?'</c>), matching the behavior of
    /// <see cref="Encoding.ASCII"/>.
    /// </summary>
    /// <param name="value">The characters to ASCII-encode. An empty span is a no-op.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void WriteAsciiEncoded(ReadOnlySpan<char> value)
    {
        if (value.IsEmpty)
            return;
        int byteCount = value.Length; // ASCII: exactly 1 byte per char
        if (Length + byteCount > _bytes.Length)
            Grow(byteCount);
        Encoding.ASCII.GetBytes(value, _bytes[Length..]);
        Length += byteCount;
    }

    /// <summary>
    /// Encodes <paramref name="value"/> with <paramref name="encoding"/> and writes the
    /// resulting bytes into the buffer without allocating an intermediate <see cref="string"/>
    /// or <c>byte[]</c>.
    /// </summary>
    /// <param name="value">The characters to encode. An empty span is a no-op.</param>
    /// <param name="encoding">The text encoding to use.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void WriteEncoded(ReadOnlySpan<char> value, Encoding encoding)
    {
        ArgumentNullException.ThrowIfNull(encoding);
        if (value.IsEmpty)
            return;

        int byteCount = encoding.GetByteCount(value);
        int written = encoding.GetBytes(value, GetWritableSpan(byteCount));
        AdvanceLength(written);
    }

    /// <summary>
    /// Formats any <see cref="IUtf8SpanFormattable"/> value directly into the backing buffer
    /// as UTF-8 bytes without going through a temporary char buffer.
    /// </summary>
    /// <typeparam name="T">
    /// Any type that implements <see cref="IUtf8SpanFormattable"/>, such as numeric primitives,
    /// <see cref="Guid"/>, <see cref="DateTime"/>, or a custom struct.
    /// </typeparam>
    /// <param name="value">The value to format.</param>
    /// <param name="format">
    /// An optional format string passed to <see cref="IUtf8SpanFormattable.TryFormat"/>. Pass
    /// <see langword="default"/> (or omit) for the default format.
    /// </param>
    /// <param name="provider">
    /// An optional culture-specific format provider. Pass <see langword="null"/> (or omit) to
    /// use the current culture.
    /// </param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void WriteUtf8<T>(T value, ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
        where T : IUtf8SpanFormattable
    {
        if (value.TryFormat(_bytes[Length..], out int written, format, provider))
        {
            Length += written;
            return;
        }

        WriteUtf8Slow(value, format, provider);
    }

    /// <summary>Writes a <see cref="ushort"/> in little-endian byte order.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void WriteUInt16LittleEndian(ushort value)
    {
        const int Size = sizeof(ushort);
        if (Length + Size > _bytes.Length)
            Grow(Size);
        BinaryPrimitives.WriteUInt16LittleEndian(_bytes[Length..], value);
        Length += Size;
    }

    /// <summary>Writes a <see cref="short"/> in little-endian byte order.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void WriteInt16LittleEndian(short value)
    {
        const int Size = sizeof(short);
        if (Length + Size > _bytes.Length)
            Grow(Size);
        BinaryPrimitives.WriteInt16LittleEndian(_bytes[Length..], value);
        Length += Size;
    }

    /// <summary>Writes a <see cref="uint"/> in little-endian byte order.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void WriteUInt32LittleEndian(uint value)
    {
        const int Size = sizeof(uint);
        if (Length + Size > _bytes.Length)
            Grow(Size);
        BinaryPrimitives.WriteUInt32LittleEndian(_bytes[Length..], value);
        Length += Size;
    }

    /// <summary>Writes an <see cref="int"/> in little-endian byte order.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void WriteInt32LittleEndian(int value)
    {
        const int Size = sizeof(int);
        if (Length + Size > _bytes.Length)
            Grow(Size);
        BinaryPrimitives.WriteInt32LittleEndian(_bytes[Length..], value);
        Length += Size;
    }

    /// <summary>Writes a <see cref="ulong"/> in little-endian byte order.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void WriteUInt64LittleEndian(ulong value)
    {
        const int Size = sizeof(ulong);
        if (Length + Size > _bytes.Length)
            Grow(Size);
        BinaryPrimitives.WriteUInt64LittleEndian(_bytes[Length..], value);
        Length += Size;
    }

    /// <summary>Writes a <see cref="long"/> in little-endian byte order.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void WriteInt64LittleEndian(long value)
    {
        const int Size = sizeof(long);
        if (Length + Size > _bytes.Length)
            Grow(Size);
        BinaryPrimitives.WriteInt64LittleEndian(_bytes[Length..], value);
        Length += Size;
    }

    /// <summary>
    /// Writes all <see cref="int"/> values from <paramref name="values"/> in little-endian byte
    /// order as a contiguous block. Equivalent to calling
    /// <see cref="WriteInt32LittleEndian"/> for each element but performs a single capacity
    /// check, making it significantly faster for batch writes.
    /// </summary>
    /// <param name="values">The values to write. An empty span is a no-op.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void WriteInt32LittleEndianAll(ReadOnlySpan<int> values)
    {
        if (values.IsEmpty)
            return;
        int required = values.Length * sizeof(int);
        if (Length + required > _bytes.Length)
            Grow(required);
        Span<byte> dest = _bytes[Length..];
        for (int i = 0; i < values.Length; i++)
            BinaryPrimitives.WriteInt32LittleEndian(dest[(i * sizeof(int))..], values[i]);
        Length += required;
    }

    /// <summary>
    /// Writes all <see cref="long"/> values from <paramref name="values"/> in little-endian byte
    /// order as a contiguous block. Equivalent to calling
    /// <see cref="WriteInt64LittleEndian"/> for each element but performs a single capacity
    /// check, making it significantly faster for batch writes.
    /// </summary>
    /// <param name="values">The values to write. An empty span is a no-op.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void WriteInt64LittleEndianAll(ReadOnlySpan<long> values)
    {
        if (values.IsEmpty)
            return;
        int required = values.Length * sizeof(long);
        if (Length + required > _bytes.Length)
            Grow(required);
        Span<byte> dest = _bytes[Length..];
        for (int i = 0; i < values.Length; i++)
            BinaryPrimitives.WriteInt64LittleEndian(dest[(i * sizeof(long))..], values[i]);
        Length += required;
    }

    /// <summary>Writes a <see cref="float"/> in little-endian byte order.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void WriteSingleLittleEndian(float value)
    {
        const int Size = sizeof(float);
        if (Length + Size > _bytes.Length)
            Grow(Size);
        BinaryPrimitives.WriteSingleLittleEndian(_bytes[Length..], value);
        Length += Size;
    }

    /// <summary>Writes a <see cref="double"/> in little-endian byte order.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void WriteDoubleLittleEndian(double value)
    {
        const int Size = sizeof(double);
        if (Length + Size > _bytes.Length)
            Grow(Size);
        BinaryPrimitives.WriteDoubleLittleEndian(_bytes[Length..], value);
        Length += Size;
    }

    /// <summary>
    /// Writes an unmanaged value by copying its raw memory representation into the buffer.
    /// </summary>
    /// <typeparam name="T">An unmanaged value type.</typeparam>
    /// <param name="value">The value to write.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void WriteUnmanaged<T>(in T value)
        where T : unmanaged
    {
        int size = Unsafe.SizeOf<T>();
        if (Length + size > _bytes.Length)
            Grow(size);
        MemoryMarshal.Write(_bytes[Length..], in value);
        Length += size;
    }

    /// <summary>
    /// Ensures the buffer can hold at least <paramref name="capacity"/> bytes total.
    /// </summary>
    /// <param name="capacity">The minimum required total capacity in bytes.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="capacity"/> is negative.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void EnsureCapacity(int capacity)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(capacity);
        if (capacity > _bytes.Length)
            Grow(capacity - Length);
    }

    /// <summary>
    /// Returns a writable slice of <paramref name="count"/> bytes starting at <see cref="Length"/>.
    /// Does NOT advance <see cref="Length"/>; call <see cref="AdvanceLength"/> after writing.
    /// </summary>
    /// <param name="count">The number of bytes to reserve.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="count"/> is negative.</exception>
    public Span<byte> GetWritableSpan(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        if (count > _bytes.Length - Length)
            Grow(count);
        return _bytes[Length..(Length + count)];
    }

    /// <summary>Advances <see cref="Length"/> by <paramref name="count"/> bytes.</summary>
    /// <param name="count">The number of bytes that were written to the span returned by <see cref="GetWritableSpan"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="count"/> is negative or would advance beyond <see cref="Capacity"/>.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void AdvanceLength(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(count, _bytes.Length - Length);
        Length += count;
    }

    /// <summary>Returns a new array containing the bytes written so far.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly byte[] ToArray() => WrittenSpan.ToArray();

    /// <summary>Copies the written bytes to <paramref name="destination"/>.</summary>
    /// <param name="destination">The target span. Must be at least <see cref="Length"/> bytes long.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly void CopyTo(Span<byte> destination) => WrittenSpan.CopyTo(destination);

    /// <summary>
    /// Writes the accumulated bytes directly to <paramref name="stream"/> without creating an
    /// intermediate <c>byte[]</c> snapshot.
    /// </summary>
    /// <param name="stream">The destination stream.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly void WriteTo(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        stream.Write(WrittenSpan);
    }

    /// <summary>Resets <see cref="Length"/> to zero without returning any rented pool buffer.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Clear() => Length = 0;

    /// <summary>
    /// Returns any rented <see cref="ArrayPool{T}"/> buffer and resets <see cref="Length"/> to zero.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose()
    {
        byte[]? toReturn = _arrayFromPool;
        _arrayFromPool = null;
        _bytes = default;
        Length = 0;
        if (toReturn is not null)
            ArrayPool<byte>.Shared.Return(toReturn);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void Grow(int additionalBytes)
    {
        int newCapacity = Math.Max(Length + additionalBytes, _bytes.Length * 2);
        byte[] newArray = ArrayPool<byte>.Shared.Rent(newCapacity);
        _bytes[..Length].CopyTo(newArray);
        byte[]? toReturn = _arrayFromPool;
        _bytes = _arrayFromPool = newArray;
        if (toReturn is not null)
            ArrayPool<byte>.Shared.Return(toReturn);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void WriteUtf8Slow<T>(T value, ReadOnlySpan<char> format, IFormatProvider? provider)
        where T : IUtf8SpanFormattable
    {
        int written;
        Grow(32);
        while (!value.TryFormat(_bytes[Length..], out written, format, provider))
            Grow(_bytes.Length);
        Length += written;
    }
}
