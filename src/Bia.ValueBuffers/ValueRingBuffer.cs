using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Bia.ValueBuffers;

/// <summary>
/// Stack-allocated, fixed-capacity ring (circular) buffer backed by a caller-supplied
/// <see cref="Span{T}"/> (typically <c>stackalloc T[N]</c>).
/// </summary>
/// <typeparam name="T">The element type stored in the buffer.</typeparam>
/// <remarks>
/// When the buffer is full, writing a new element silently overwrites the oldest one.
/// All reads are FIFO (oldest element first).
/// </remarks>
[StructLayout(LayoutKind.Auto)]
public ref struct ValueRingBuffer<T>
{
    private readonly Span<T> _buffer;
    private int _head; // index of the next slot to write
    private int _tail; // index of the oldest element to read

    /// <summary>
    /// Initializes the ring buffer with a caller-supplied backing span.
    /// </summary>
    /// <param name="buffer">
    /// The backing storage — typically a <c>stackalloc T[N]</c> span. Must not be empty.
    /// The buffer takes ownership of this span for the duration of its lifetime.
    /// </param>
    /// <exception cref="ArgumentException"><paramref name="buffer"/> is empty.</exception>
    public ValueRingBuffer(Span<T> buffer)
    {
        if (buffer.IsEmpty)
            throw new ArgumentException("Buffer must have a non-zero capacity.", nameof(buffer));
        _buffer = buffer;
        _head = 0;
        _tail = 0;
        Count = 0;
    }

    /// <summary>Number of elements currently in the buffer.</summary>
    public int Count { readonly get; private set; }

    /// <summary>Total capacity of the buffer.</summary>
    public readonly int Capacity => _buffer.Length;

    /// <summary>Whether the buffer contains no elements.</summary>
    public readonly bool IsEmpty => Count == 0;

    /// <summary>Whether the buffer is at capacity.</summary>
    public readonly bool IsFull => Count == _buffer.Length;

    /// <summary>
    /// Gets the element at <paramref name="index"/> in FIFO order (0 = oldest).
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="index"/> is negative or &gt;= <see cref="Count"/>.
    /// </exception>
    public readonly T this[int index]
    {
        get
        {
            if ((uint)index >= (uint)Count)
                throw new ArgumentOutOfRangeException(
                    nameof(index),
                    index,
                    "Index must be non-negative and less than Count."
                );
            return _buffer[(_tail + index) % _buffer.Length];
        }
    }

    /// <summary>
    /// Writes <paramref name="value"/> to the buffer.
    /// If the buffer is full, the oldest element is silently overwritten.
    /// </summary>
    /// <param name="value">The element to write.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Write(T value)
    {
        _buffer[_head] = value;
        _head = (_head + 1) % _buffer.Length;

        if (Count == _buffer.Length)
            _tail = _head; // advance tail past the overwritten element
        else
            Count++;
    }

    /// <summary>
    /// Writes all elements from <paramref name="values"/> into the buffer in order.
    /// If writing more elements than <see cref="Capacity"/>, only the last
    /// <see cref="Capacity"/> elements are retained.
    /// </summary>
    /// <param name="values">The elements to write.</param>
    public void Write(ReadOnlySpan<T> values)
    {
        // If the input exceeds capacity, only the last Capacity elements can survive.
        if (values.Length > _buffer.Length)
            values = values[^_buffer.Length..];

        int capacity = _buffer.Length;

        // Two-segment bulk copy: fill from _head to end of buffer, wrap remainder to front.
        int slotsToEnd = capacity - _head;
        if (values.Length <= slotsToEnd)
        {
            values.CopyTo(_buffer[_head..]);
        }
        else
        {
            values[..slotsToEnd].CopyTo(_buffer[_head..]);
            values[slotsToEnd..].CopyTo(_buffer);
        }

        // Update head, tail, and count using the invariant head = (tail + Count) % capacity.
        int overwritten = Math.Max(0, Count + values.Length - capacity);
        _head = (_head + values.Length) % capacity;
        _tail = (_tail + overwritten) % capacity;
        Count = Math.Min(Count + values.Length, capacity);
    }

    /// <summary>
    /// Reads and removes the oldest element from the buffer.
    /// </summary>
    /// <returns>The oldest element.</returns>
    /// <exception cref="InvalidOperationException">The buffer is empty.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public T Read()
    {
        if (Count == 0)
            throw new InvalidOperationException("The buffer is empty.");

        T value = _buffer[_tail];
        _tail = (_tail + 1) % _buffer.Length;
        Count--;
        return value;
    }

    /// <summary>
    /// Returns the oldest element without removing it.
    /// </summary>
    /// <returns>The oldest element.</returns>
    /// <exception cref="InvalidOperationException">The buffer is empty.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly T Peek()
    {
        if (Count == 0)
            throw new InvalidOperationException("The buffer is empty.");

        return _buffer[_tail];
    }

    /// <summary>
    /// Attempts to read the oldest element.
    /// </summary>
    /// <param name="value">
    /// When this method returns <see langword="true"/>, contains the oldest element;
    /// otherwise <see langword="default"/>.
    /// </param>
    /// <returns>
    /// <see langword="true"/> if an element was read; <see langword="false"/> if the buffer
    /// is empty.
    /// </returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryRead(out T value)
    {
        if (Count == 0)
        {
            value = default!;
            return false;
        }

        value = Read();
        return true;
    }

    /// <summary>
    /// Attempts to peek at the oldest element without removing it.
    /// </summary>
    /// <param name="value">
    /// When this method returns <see langword="true"/>, contains the oldest element;
    /// otherwise <see langword="default"/>.
    /// </param>
    /// <returns>
    /// <see langword="true"/> if an element was found; <see langword="false"/> if the buffer
    /// is empty.
    /// </returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly bool TryPeek(out T value)
    {
        if (Count == 0)
        {
            value = default!;
            return false;
        }

        value = _buffer[_tail];
        return true;
    }

    /// <summary>
    /// Copies the buffered elements in insertion order (oldest first) into
    /// <paramref name="destination"/> without removing them.
    /// </summary>
    /// <param name="destination">
    /// The destination span. Must be at least <see cref="Count"/> elements long.
    /// </param>
    /// <exception cref="ArgumentException">
    /// <paramref name="destination"/> has fewer than <see cref="Count"/> elements.
    /// </exception>
    public readonly void CopyTo(Span<T> destination)
    {
        if (destination.Length < Count)
            throw new ArgumentException($"Destination must be at least {Count} elements long.", nameof(destination));

        // Two-segment bulk copy avoids per-element modulo arithmetic.
        // Segment 1: from _tail to the end of the buffer (or end of data if no wrap).
        // Segment 2: from index 0 to _head (only present when the data wraps around).
        int firstLen = Math.Min(Count, _buffer.Length - _tail);
        _buffer.Slice(_tail, firstLen).CopyTo(destination);
        if (firstLen < Count)
            _buffer[..(Count - firstLen)].CopyTo(destination[firstLen..]);
    }

    /// <summary>
    /// Copies all buffered elements in FIFO order (oldest first) into
    /// <paramref name="destination"/> and resets <see cref="Count"/> to zero.
    /// </summary>
    /// <param name="destination">
    /// The destination span. Must be at least <see cref="Count"/> elements long.
    /// </param>
    /// <exception cref="ArgumentException">
    /// <paramref name="destination"/> has fewer than <see cref="Count"/> elements.
    /// </exception>
    public void Drain(Span<T> destination)
    {
        CopyTo(destination);
        _head = 0;
        _tail = 0;
        Count = 0;
    }

    /// <summary>
    /// Returns a new array containing all buffered elements in FIFO order (oldest first).
    /// </summary>
    public readonly T[] ToArray()
    {
        if (Count == 0)
            return [];
        var result = new T[Count];
        CopyTo(result);
        return result;
    }

    /// <summary>
    /// Resets the buffer to empty without clearing the underlying memory.
    /// </summary>
    public void Clear()
    {
        _head = 0;
        _tail = 0;
        Count = 0;
    }
}
