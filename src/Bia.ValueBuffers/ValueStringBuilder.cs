using System.Buffers;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace Bia.ValueBuffers;

/// <summary>
/// Stack-allocated, <see cref="ArrayPool{T}"/>-backed string builder for zero-allocation
/// intermediate string assembly.
/// </summary>
/// <remarks>
/// Uses a caller-supplied initial <see cref="Span{T}"/> (typically <c>stackalloc char[N]</c>)
/// as the first backing store. When that span is exhausted the builder transparently graduates
/// to a rented <see cref="ArrayPool{T}"/> buffer, doubling capacity on each grow.
/// <para>
/// <b>Lifetime:</b> <see cref="ToString()"/> materializes the result <em>and</em> disposes the
/// builder. Call <see cref="Clear()"/> instead when you want to reuse the buffer.
/// </para>
/// <para>
/// <b>Performance tip:</b> if you know the approximate output size beforehand, call
/// <see cref="EnsureCapacity"/> before the append loop to avoid intermediate grows.
/// </para>
/// </remarks>
[StructLayout(LayoutKind.Auto)]
public ref struct ValueStringBuilder
{
    private char[]? _arrayFromPool;
    private Span<char> _chars;

    /// <summary>
    /// Initializes the builder with a caller-supplied initial buffer.
    /// </summary>
    /// <param name="initialBuffer">
    /// The initial backing storage — typically a <c>stackalloc char[N]</c> span.
    /// The builder takes ownership of this span for the duration of its lifetime.
    /// </param>
    public ValueStringBuilder(Span<char> initialBuffer)
    {
        _chars = initialBuffer;
        Length = 0;
    }

    /// <summary>Number of characters currently written.</summary>
    public int Length { readonly get; private set; }

    /// <summary>
    /// Returns the written characters as a <see cref="ReadOnlySpan{T}"/> without allocating a string.
    /// Use this to pass directly to APIs accepting <see cref="ReadOnlySpan{T}"/>
    /// (e.g. <c>Encoding.GetBytes</c>, <c>TextWriter.Write</c>).
    /// </summary>
    public readonly ReadOnlySpan<char> WrittenSpan => _chars[..Length];

    /// <summary>Total capacity of the current backing buffer.</summary>
    public readonly int Capacity => _chars.Length;

    /// <summary>Appends a single character.</summary>
    /// <param name="c">The character to append.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Append(char c)
    {
        if (Length >= _chars.Length)
            Grow(1);
        _chars[Length++] = c;
    }

    /// <summary>Appends a read-only span of characters.</summary>
    /// <param name="value">The span to append. An empty span is a no-op.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Append(scoped ReadOnlySpan<char> value) => AppendSpanCopy(value);

    /// <summary>Appends a string. A <see langword="null"/> value is a no-op.</summary>
    /// <param name="value">The string to append, or <see langword="null"/>.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Append(string? value)
    {
        if (value is null)
            return;
        Append(value.AsSpan());
    }

    /// <summary>
    /// Compiler terminus for <c>sb.Append($"...")</c> interpolated-string calls.
    /// Copies the handler's accumulated state (including any grown buffer) back to this instance.
    /// </summary>
    /// <param name="handler">The handler populated by the compiler during hole evaluation.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Append([InterpolatedStringHandlerArgument("")] ref ValueStringBuilderHandler handler)
    {
        this = handler._vsb;
    }

    /// <summary>
    /// Compiler terminus for <c>sb.AppendLine($"...")</c> interpolated-string calls.
    /// Copies the handler's accumulated state back to this instance, then appends a
    /// platform-appropriate newline (<see cref="Environment.NewLine"/>).
    /// </summary>
    /// <param name="handler">The handler populated by the compiler during hole evaluation.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void AppendLine([InterpolatedStringHandlerArgument("")] ref ValueStringBuilderHandler handler)
    {
        this = handler._vsb;
        Append(Environment.NewLine.AsSpan());
    }

    /// <summary>
    /// Formats <paramref name="value"/> directly into the backing buffer without allocating a
    /// temporary string.
    /// </summary>
    /// <param name="value">The value to format.</param>
    /// <param name="format">
    /// An optional standard numeric format string (e.g. <c>"N0"</c>, <c>"X"</c>). Pass
    /// <see langword="default"/> (or omit) for the default format.
    /// </param>
    /// <param name="provider">
    /// An optional culture-specific format provider. Pass <see langword="null"/> (or omit) to
    /// use the current culture.
    /// </param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Append(int value, ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
    {
        // sign + 10 digits = 11
        const int MaxChars = 11;
        if (Length + MaxChars > _chars.Length)
            Grow(MaxChars);
        if (value.TryFormat(_chars[Length..], out int written, format, provider))
            Length += written;
        else
            AppendSpanFormattableSlow(value, format, provider);
    }

    /// <summary>
    /// Formats <paramref name="value"/> directly into the backing buffer without allocating a
    /// temporary string.
    /// </summary>
    /// <param name="value">The value to format.</param>
    /// <param name="format">
    /// An optional standard numeric format string (e.g. <c>"N0"</c>, <c>"X"</c>). Pass
    /// <see langword="default"/> (or omit) for the default format.
    /// </param>
    /// <param name="provider">
    /// An optional culture-specific format provider. Pass <see langword="null"/> (or omit) to
    /// use the current culture.
    /// </param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Append(uint value, ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
    {
        // 10 digits
        const int MaxChars = 10;
        if (Length + MaxChars > _chars.Length)
            Grow(MaxChars);
        if (value.TryFormat(_chars[Length..], out int written, format, provider))
            Length += written;
        else
            AppendSpanFormattableSlow(value, format, provider);
    }

    /// <summary>
    /// Formats <paramref name="value"/> directly into the backing buffer without allocating a
    /// temporary string.
    /// </summary>
    /// <param name="value">The value to format.</param>
    /// <param name="format">
    /// An optional standard numeric format string (e.g. <c>"N0"</c>, <c>"X"</c>). Pass
    /// <see langword="default"/> (or omit) for the default format.
    /// </param>
    /// <param name="provider">
    /// An optional culture-specific format provider. Pass <see langword="null"/> (or omit) to
    /// use the current culture.
    /// </param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Append(long value, ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
    {
        // sign + 19 digits = 20
        const int MaxChars = 20;
        if (Length + MaxChars > _chars.Length)
            Grow(MaxChars);
        if (value.TryFormat(_chars[Length..], out int written, format, provider))
            Length += written;
        else
            AppendSpanFormattableSlow(value, format, provider);
    }

    /// <summary>
    /// Formats <paramref name="value"/> directly into the backing buffer without allocating a
    /// temporary string.
    /// </summary>
    /// <param name="value">The value to format.</param>
    /// <param name="format">
    /// An optional standard numeric format string (e.g. <c>"N0"</c>, <c>"X"</c>). Pass
    /// <see langword="default"/> (or omit) for the default format.
    /// </param>
    /// <param name="provider">
    /// An optional culture-specific format provider. Pass <see langword="null"/> (or omit) to
    /// use the current culture.
    /// </param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Append(ulong value, ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
    {
        // 20 digits
        const int MaxChars = 20;
        if (Length + MaxChars > _chars.Length)
            Grow(MaxChars);
        if (value.TryFormat(_chars[Length..], out int written, format, provider))
            Length += written;
        else
            AppendSpanFormattableSlow(value, format, provider);
    }

    /// <summary>
    /// Formats <paramref name="value"/> directly into the backing buffer without allocating a
    /// temporary string.
    /// </summary>
    /// <param name="value">The value to format.</param>
    /// <param name="format">
    /// An optional standard numeric format string (e.g. <c>"N0"</c>, <c>"E"</c>). Pass
    /// <see langword="default"/> (or omit) for the default format.
    /// </param>
    /// <param name="provider">
    /// An optional culture-specific format provider. Pass <see langword="null"/> (or omit) to
    /// use the current culture.
    /// </param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Append(float value, ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
    {
        // sign + G9 digits + exponent = 16
        const int MaxChars = 16;
        if (Length + MaxChars > _chars.Length)
            Grow(MaxChars);
        if (value.TryFormat(_chars[Length..], out int written, format, provider))
            Length += written;
        else
            AppendSpanFormattableSlow(value, format, provider);
    }

    /// <summary>
    /// Formats <paramref name="value"/> directly into the backing buffer without allocating a
    /// temporary string.
    /// </summary>
    /// <param name="value">The value to format.</param>
    /// <param name="format">
    /// An optional standard numeric format string (e.g. <c>"N0"</c>, <c>"E"</c>). Pass
    /// <see langword="default"/> (or omit) for the default format.
    /// </param>
    /// <param name="provider">
    /// An optional culture-specific format provider. Pass <see langword="null"/> (or omit) to
    /// use the current culture.
    /// </param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Append(double value, ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
    {
        // sign + G17 digits + exponent = 24; use 32 for safety
        const int MaxChars = 32;
        if (Length + MaxChars > _chars.Length)
            Grow(MaxChars);
        if (value.TryFormat(_chars[Length..], out int written, format, provider))
            Length += written;
        else
            AppendSpanFormattableSlow(value, format, provider);
    }

    /// <summary>
    /// Formats <paramref name="value"/> directly into the backing buffer without allocating a
    /// temporary string.
    /// </summary>
    /// <param name="value">The value to format.</param>
    /// <param name="format">
    /// An optional standard numeric format string (e.g. <c>"N0"</c>, <c>"C"</c>). Pass
    /// <see langword="default"/> (or omit) for the default format.
    /// </param>
    /// <param name="provider">
    /// An optional culture-specific format provider. Pass <see langword="null"/> (or omit) to
    /// use the current culture.
    /// </param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Append(decimal value, ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
    {
        // sign + 29 digits + decimal point = 31; use 32
        const int MaxChars = 32;
        if (Length + MaxChars > _chars.Length)
            Grow(MaxChars);
        if (value.TryFormat(_chars[Length..], out int written, format, provider))
            Length += written;
        else
            AppendSpanFormattableSlow(value, format, provider);
    }

    /// <summary>
    /// Formats any <see cref="ISpanFormattable"/> value directly into the backing buffer
    /// without allocating a temporary string.
    /// </summary>
    /// <typeparam name="T">
    /// Any type that implements <see cref="ISpanFormattable"/>, such as <see cref="Guid"/>,
    /// <see cref="DateTime"/>, <see cref="TimeSpan"/>, or a custom struct.
    /// Use this overload for types not covered by the typed overloads.
    /// </typeparam>
    /// <param name="value">The value to format.</param>
    /// <param name="format">
    /// An optional format string passed to <see cref="ISpanFormattable.TryFormat"/>. Pass
    /// <see langword="default"/> (or omit) for the default format.
    /// </param>
    /// <param name="provider">
    /// An optional culture-specific format provider. Pass <see langword="null"/> (or omit) to
    /// use the current culture.
    /// </param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Append<T>(T value, ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
        where T : ISpanFormattable
    {
        // Fast path: try to format into the remaining space directly.
        if (value.TryFormat(_chars[Length..], out int written, format, provider))
        {
            Length += written;
            return;
        }
        AppendSpanFormattableSlow(value, format, provider);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void AppendSpanFormattableSlow<T>(T value, ReadOnlySpan<char> format, IFormatProvider? provider)
        where T : ISpanFormattable
    {
        // Keep doubling until TryFormat succeeds.
        int written;
        Grow(32);
        while (!value.TryFormat(_chars[Length..], out written, format, provider))
            Grow(_chars.Length);
        Length += written;
    }

    /// <summary>
    /// Appends the two-digit uppercase hexadecimal representation of <paramref name="value"/>
    /// (e.g. <c>0x0A</c> → <c>"0A"</c>, <c>0xFF</c> → <c>"FF"</c>) without allocating a
    /// temporary string. Use this in hex-dump loops instead of <c>$"{b:X2}"</c>.
    /// </summary>
    /// <param name="value">The byte to format as two hex digits.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void AppendHex(byte value) => AppendHexCore(value, 2);

    /// <summary>
    /// Appends <paramref name="prefix"/>, then the two-digit uppercase hexadecimal
    /// representation of <paramref name="value"/> without allocating a temporary string.
    /// </summary>
    /// <param name="value">The byte to format as two hex digits.</param>
    /// <param name="prefix">Optional text written before the hexadecimal digits.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void AppendHex(byte value, ReadOnlySpan<char> prefix)
    {
        Append(prefix);
        AppendHexCore(value, 2);
    }

    /// <summary>
    /// Appends the four-digit uppercase hexadecimal representation of <paramref name="value"/>
    /// without allocating a temporary string.
    /// </summary>
    /// <param name="value">The value to format as four hex digits.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void AppendHex(ushort value) => AppendHexCore(value, 4);

    /// <summary>
    /// Appends <paramref name="prefix"/>, then the four-digit uppercase hexadecimal
    /// representation of <paramref name="value"/> without allocating a temporary string.
    /// </summary>
    /// <param name="value">The value to format as four hex digits.</param>
    /// <param name="prefix">Optional text written before the hexadecimal digits.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void AppendHex(ushort value, ReadOnlySpan<char> prefix)
    {
        Append(prefix);
        AppendHexCore(value, 4);
    }

    /// <summary>
    /// Appends the eight-digit uppercase hexadecimal representation of <paramref name="value"/>
    /// without allocating a temporary string.
    /// </summary>
    /// <param name="value">The value to format as eight hex digits.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void AppendHex(uint value) => AppendHexCore(value, 8);

    /// <summary>
    /// Appends <paramref name="prefix"/>, then the eight-digit uppercase hexadecimal
    /// representation of <paramref name="value"/> without allocating a temporary string.
    /// </summary>
    /// <param name="value">The value to format as eight hex digits.</param>
    /// <param name="prefix">Optional text written before the hexadecimal digits.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void AppendHex(uint value, ReadOnlySpan<char> prefix)
    {
        Append(prefix);
        AppendHexCore(value, 8);
    }

    /// <summary>
    /// Appends the sixteen-digit uppercase hexadecimal representation of <paramref name="value"/>
    /// without allocating a temporary string.
    /// </summary>
    /// <param name="value">The value to format as sixteen hex digits.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void AppendHex(ulong value) => AppendHexCore(value, 16);

    /// <summary>
    /// Appends <paramref name="prefix"/>, then the sixteen-digit uppercase hexadecimal
    /// representation of <paramref name="value"/> without allocating a temporary string.
    /// </summary>
    /// <param name="value">The value to format as sixteen hex digits.</param>
    /// <param name="prefix">Optional text written before the hexadecimal digits.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void AppendHex(ulong value, ReadOnlySpan<char> prefix)
    {
        Append(prefix);
        AppendHexCore(value, 16);
    }

    /// <summary>
    /// Appends the uppercase hexadecimal representation of <paramref name="value"/> using at
    /// least <paramref name="minWidth"/> digits, zero-padding on the left if the natural width
    /// is smaller.
    /// </summary>
    /// <param name="value">The value to format.</param>
    /// <param name="minWidth">
    /// The minimum number of hex digits to emit. Must be positive and no greater than 8.
    /// Use this instead of the full-width overload when the value is semantically variable-width
    /// (e.g. <c>:X</c> or <c>:X3</c> format specifiers).
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="minWidth"/> is less than 1 or greater than 8.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void AppendHex(uint value, int minWidth)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(minWidth, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(minWidth, 8);
        int naturalDigits = value == 0 ? 1 : (BitOperations.Log2(value) / 4) + 1;
        AppendHexCore((ulong)value, Math.Max(naturalDigits, minWidth));
    }

    /// <summary>
    /// Appends <paramref name="prefix"/>, then the uppercase hexadecimal representation of
    /// <paramref name="value"/> using at least <paramref name="minWidth"/> digits.
    /// </summary>
    /// <param name="value">The value to format.</param>
    /// <param name="prefix">Optional text written before the hexadecimal digits.</param>
    /// <param name="minWidth">The minimum number of hex digits to emit (1–8).</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="minWidth"/> is less than 1 or greater than 8.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void AppendHex(uint value, ReadOnlySpan<char> prefix, int minWidth)
    {
        Append(prefix);
        AppendHex(value, minWidth);
    }

    /// <summary>
    /// Appends the uppercase hexadecimal representation of <paramref name="value"/> using at
    /// least <paramref name="minWidth"/> digits, zero-padding on the left if the natural width
    /// is smaller.
    /// </summary>
    /// <param name="value">The value to format.</param>
    /// <param name="minWidth">
    /// The minimum number of hex digits to emit. Must be positive and no greater than 16.
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="minWidth"/> is less than 1 or greater than 16.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void AppendHex(ulong value, int minWidth)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(minWidth, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(minWidth, 16);
        int naturalDigits = value == 0 ? 1 : (BitOperations.Log2(value) / 4) + 1;
        AppendHexCore(value, Math.Max(naturalDigits, minWidth));
    }

    /// <summary>
    /// Appends <paramref name="prefix"/>, then the uppercase hexadecimal representation of
    /// <paramref name="value"/> using at least <paramref name="minWidth"/> digits.
    /// </summary>
    /// <param name="value">The value to format.</param>
    /// <param name="prefix">Optional text written before the hexadecimal digits.</param>
    /// <param name="minWidth">The minimum number of hex digits to emit (1–16).</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="minWidth"/> is less than 1 or greater than 16.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void AppendHex(ulong value, ReadOnlySpan<char> prefix, int minWidth)
    {
        Append(prefix);
        AppendHex(value, minWidth);
    }

    /// <summary>
    /// Appends the uppercase hexadecimal representation of each byte in <paramref name="bytes"/>
    /// without allocating a temporary string.
    /// </summary>
    /// <param name="bytes">The bytes to format as contiguous two-digit hex pairs. An empty span is a no-op.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void AppendHex(ReadOnlySpan<byte> bytes)
    {
        if (bytes.IsEmpty)
            return;

        int requiredChars = checked(bytes.Length * 2);
        if (Length + requiredChars > _chars.Length)
            Grow(requiredChars);

        AppendHexCore(bytes, default);
    }

    /// <summary>
    /// Appends the uppercase hexadecimal representation of each byte in <paramref name="bytes"/>,
    /// inserting <paramref name="separator"/> between consecutive bytes.
    /// </summary>
    /// <param name="bytes">The bytes to format. An empty span is a no-op.</param>
    /// <param name="separator">The text inserted between consecutive hex byte pairs. An empty separator produces contiguous output.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void AppendHex(ReadOnlySpan<byte> bytes, ReadOnlySpan<char> separator)
    {
        if (bytes.IsEmpty)
            return;
        if (separator.IsEmpty)
        {
            AppendHex(bytes);
            return;
        }

        int requiredChars = checked((bytes.Length * 2) + ((bytes.Length - 1) * separator.Length));
        if (Length + requiredChars > _chars.Length)
            Grow(requiredChars);

        AppendHexCore(bytes, separator);
    }

    /// <summary>
    /// Appends <paramref name="prefix"/>, then the uppercase hexadecimal representation of each
    /// byte in <paramref name="bytes"/>, inserting <paramref name="separator"/> between
    /// consecutive bytes.
    /// </summary>
    /// <param name="bytes">The bytes to format. An empty span is a no-op.</param>
    /// <param name="prefix">Optional text written before the hexadecimal output.</param>
    /// <param name="separator">The text inserted between consecutive hex byte pairs. An empty separator produces contiguous output.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void AppendHex(ReadOnlySpan<byte> bytes, ReadOnlySpan<char> prefix, ReadOnlySpan<char> separator)
    {
        if (bytes.IsEmpty)
            return;

        Append(prefix);
        if (separator.IsEmpty)
        {
            AppendHex(bytes);
            return;
        }

        AppendHex(bytes, separator);
    }

    /// <summary>
    /// Appends <paramref name="value"/> repeated <paramref name="count"/> times.
    /// </summary>
    /// <param name="value">The character to repeat.</param>
    /// <param name="count">The number of repetitions. Zero is a no-op.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="count"/> is negative.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Append(char value, int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        AppendPadding(count, value);
    }

    /// <summary>
    /// Appends <paramref name="value"/> repeated <paramref name="count"/> times, followed by
    /// a platform-appropriate newline (<see cref="Environment.NewLine"/>).
    /// </summary>
    /// <param name="value">The character to repeat.</param>
    /// <param name="count">The number of repetitions. Zero appends only the newline.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="count"/> is negative.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void AppendLine(char value, int count)
    {
        Append(value, count);
        Append(Environment.NewLine.AsSpan());
    }

    /// <summary>
    /// Appends a platform-appropriate newline (<see cref="Environment.NewLine"/>).
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void AppendLine() => Append(Environment.NewLine.AsSpan());

    /// <summary>
    /// Appends <paramref name="value"/> followed by a platform-appropriate newline
    /// (<see cref="Environment.NewLine"/>).
    /// A <see langword="null"/> value appends only the newline.
    /// </summary>
    /// <param name="value">The string to append, or <see langword="null"/>.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void AppendLine(string? value)
    {
        Append(value);
        Append(Environment.NewLine.AsSpan());
    }

    /// <summary>
    /// Appends <paramref name="value"/> followed by a platform-appropriate newline
    /// (<see cref="Environment.NewLine"/>).
    /// </summary>
    /// <param name="value">The span of characters to append.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void AppendLine(scoped ReadOnlySpan<char> value)
    {
        AppendSpanCopy(value);
        Append(Environment.NewLine.AsSpan());
    }

    /// <summary>
    /// Appends <paramref name="value"/> followed by a platform-appropriate newline
    /// (<see cref="Environment.NewLine"/>), formatting the value directly into the builder.
    /// </summary>
    /// <typeparam name="T">Any type that implements <see cref="ISpanFormattable"/>.</typeparam>
    /// <param name="value">The value to format and append.</param>
    /// <param name="format">An optional format string applied to the value.</param>
    /// <param name="provider">An optional culture-specific format provider.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void AppendLine<T>(T value, ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
        where T : ISpanFormattable
    {
        Append(value, format, provider);
        Append(Environment.NewLine.AsSpan());
    }

    /// <summary>
    /// Appends each element from <paramref name="values"/> separated by <paramref name="separator"/>.
    /// Null elements are treated as empty strings (the separator is still emitted), matching
    /// the behavior of <see cref="string.Join(char, string[])"/>.
    /// </summary>
    /// <param name="separator">The character placed between consecutive elements.</param>
    /// <param name="values">The sequence of strings to join.</param>
    public void AppendJoin(char separator, IEnumerable<string?> values)
    {
        bool first = true;
        foreach (var v in values)
        {
            if (!first)
                Append(separator);
            if (v is not null)
                Append(v);
            first = false;
        }
    }

    /// <summary>
    /// Appends each element from <paramref name="values"/> separated by <paramref name="separator"/>.
    /// Null elements are treated as empty strings (the separator is still emitted), matching
    /// the behavior of <see cref="string.Join(char, string[])"/>.
    /// </summary>
    /// <param name="separator">The string placed between consecutive elements.</param>
    /// <param name="values">The sequence of strings to join.</param>
    public void AppendJoin(ReadOnlySpan<char> separator, IEnumerable<string?> values)
    {
        bool first = true;
        foreach (var v in values)
        {
            if (!first)
                Append(separator);
            if (v is not null)
                Append(v);
            first = false;
        }
    }

    /// <summary>
    /// Appends each element from a span of strings separated by <paramref name="separator"/>.
    /// Null elements are treated as empty strings (the separator is still emitted), matching
    /// the behavior of <see cref="string.Join(char, string[])"/>.
    /// </summary>
    /// <param name="separator">The character placed between consecutive elements.</param>
    /// <param name="values">The span of strings to join.</param>
    public void AppendJoin(char separator, ReadOnlySpan<string?> values)
    {
        for (int i = 0; i < values.Length; i++)
        {
            if (i > 0)
                Append(separator);
            if (values[i] is { } s)
                Append(s);
        }
    }

    /// <summary>
    /// Appends each element from a span of strings separated by <paramref name="separator"/>.
    /// Null elements are treated as empty strings (the separator is still emitted), matching
    /// the behavior of <see cref="string.Join(char, string[])"/>.
    /// </summary>
    /// <param name="separator">The string placed between consecutive elements.</param>
    /// <param name="values">The span of strings to join.</param>
    public void AppendJoin(ReadOnlySpan<char> separator, ReadOnlySpan<string?> values)
    {
        for (int i = 0; i < values.Length; i++)
        {
            if (i > 0)
                Append(separator);
            if (values[i] is { } s)
                Append(s);
        }
    }

    /// <summary>
    /// Appends each element from <paramref name="values"/> separated by <paramref name="separator"/>,
    /// formatting each element directly into the builder.
    /// </summary>
    /// <typeparam name="T">The element type.</typeparam>
    /// <param name="separator">The character placed between consecutive elements.</param>
    /// <param name="values">The elements to join.</param>
    /// <param name="format">An optional format string applied to each element.</param>
    /// <param name="provider">An optional culture-specific format provider.</param>
    public void AppendJoin<T>(
        char separator,
        ReadOnlySpan<T> values,
        ReadOnlySpan<char> format = default,
        IFormatProvider? provider = null
    )
        where T : ISpanFormattable
    {
        for (int i = 0; i < values.Length; i++)
        {
            if (i > 0)
                Append(separator);
            Append(values[i], format, provider);
        }
    }

    /// <summary>
    /// Appends each element from <paramref name="values"/> separated by <paramref name="separator"/>,
    /// formatting each element directly into the builder.
    /// </summary>
    /// <typeparam name="T">The element type.</typeparam>
    /// <param name="separator">The string placed between consecutive elements.</param>
    /// <param name="values">The elements to join.</param>
    /// <param name="format">An optional format string applied to each element.</param>
    /// <param name="provider">An optional culture-specific format provider.</param>
    public void AppendJoin<T>(
        ReadOnlySpan<char> separator,
        ReadOnlySpan<T> values,
        ReadOnlySpan<char> format = default,
        IFormatProvider? provider = null
    )
        where T : ISpanFormattable
    {
        for (int i = 0; i < values.Length; i++)
        {
            if (i > 0)
                Append(separator);
            Append(values[i], format, provider);
        }
    }

    /// <summary>
    /// Appends each element from <paramref name="values"/> separated by <paramref name="separator"/>,
    /// formatting each element directly into the builder.
    /// </summary>
    /// <typeparam name="T">The element type.</typeparam>
    /// <param name="separator">The string placed between consecutive elements.</param>
    /// <param name="values">The elements to join.</param>
    /// <param name="format">An optional format string applied to each element.</param>
    /// <param name="provider">An optional culture-specific format provider.</param>
    public void AppendJoin<T>(
        ReadOnlySpan<char> separator,
        IEnumerable<T> values,
        ReadOnlySpan<char> format = default,
        IFormatProvider? provider = null
    )
        where T : ISpanFormattable
    {
        bool first = true;
        foreach (T item in values)
        {
            if (!first)
                Append(separator);
            Append(item, format, provider);
            first = false;
        }
    }

    /// <summary>
    /// Appends each element from <paramref name="values"/> separated by <paramref name="separator"/>,
    /// formatting each element directly into the builder.
    /// </summary>
    /// <typeparam name="T">The element type.</typeparam>
    /// <param name="separator">The character placed between consecutive elements.</param>
    /// <param name="values">The elements to join.</param>
    /// <param name="format">An optional format string applied to each element.</param>
    /// <param name="provider">An optional culture-specific format provider.</param>
    public void AppendJoin<T>(
        char separator,
        IEnumerable<T> values,
        ReadOnlySpan<char> format = default,
        IFormatProvider? provider = null
    )
        where T : ISpanFormattable
    {
        bool first = true;
        foreach (T item in values)
        {
            if (!first)
                Append(separator);
            Append(item, format, provider);
            first = false;
        }
    }

    /// <summary>
    /// Appends up to <paramref name="maxItems"/> elements from <paramref name="values"/> separated
    /// by <paramref name="separator"/>. When the sequence contains more elements than
    /// <paramref name="maxItems"/>, <paramref name="appendOverflow"/> is called with the remaining
    /// count so the caller can emit a <c>"+N more"</c>-style trailer.
    /// </summary>
    /// <typeparam name="T">The element type.</typeparam>
    /// <param name="separator">The character placed between consecutive elements.</param>
    /// <param name="values">The elements to join.</param>
    /// <param name="maxItems">The maximum number of elements to emit.</param>
    /// <param name="appendOverflow">
    /// Optional delegate invoked with the overflow count when the sequence exceeds
    /// <paramref name="maxItems"/>. If <see langword="null"/> the excess elements are silently discarded.
    /// </param>
    public void AppendJoin<T>(
        char separator,
        IEnumerable<T> values,
        int maxItems,
        AppendElement<int>? appendOverflow = null
    )
        where T : ISpanFormattable
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxItems);
        int count = 0;
        int overflow = 0;
        foreach (T item in values)
        {
            if (count < maxItems)
            {
                if (count > 0)
                    Append(separator);
                Append(item);
            }
            else
            {
                overflow++;
            }
            count++;
        }
        if (overflow > 0)
            appendOverflow?.Invoke(ref this, overflow);
    }

    /// <summary>
    /// Appends up to <paramref name="maxItems"/> elements from <paramref name="values"/> separated
    /// by <paramref name="separator"/>. When the sequence exceeds <paramref name="maxItems"/> elements,
    /// appends <paramref name="separator"/>, the overflow count, then <paramref name="overflowSuffix"/>.
    /// For example, with <paramref name="overflowSuffix"/> <c>" more"</c> and three excess items
    /// the trailer is <c>",+3 more"</c>.
    /// </summary>
    /// <typeparam name="T">The element type.</typeparam>
    /// <param name="separator">The character placed between consecutive elements.</param>
    /// <param name="values">The elements to join.</param>
    /// <param name="maxItems">The maximum number of elements to emit.</param>
    /// <param name="overflowSuffix">Text appended after the overflow count. An empty span suppresses the suffix.</param>
    public void AppendJoin<T>(char separator, IEnumerable<T> values, int maxItems, ReadOnlySpan<char> overflowSuffix)
        where T : ISpanFormattable
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxItems);
        int count = 0;
        int overflow = 0;
        foreach (T item in values)
        {
            if (count < maxItems)
            {
                if (count > 0)
                    Append(separator);
                Append(item);
            }
            else
            {
                overflow++;
            }
            count++;
        }
        if (overflow > 0)
            AppendOverflowTrailer(separator, overflow, overflowSuffix);
    }

    /// <summary>
    /// Appends up to <paramref name="maxItems"/> elements from <paramref name="values"/> separated
    /// by <paramref name="separator"/>. When the sequence contains more elements than
    /// <paramref name="maxItems"/>, <paramref name="appendOverflow"/> is called with the remaining
    /// count so the caller can emit a <c>"+N more"</c>-style trailer.
    /// </summary>
    /// <typeparam name="T">The element type.</typeparam>
    /// <param name="separator">The string placed between consecutive elements.</param>
    /// <param name="values">The elements to join.</param>
    /// <param name="maxItems">The maximum number of elements to emit.</param>
    /// <param name="appendOverflow">
    /// Optional delegate invoked with the overflow count when the sequence exceeds
    /// <paramref name="maxItems"/>. If <see langword="null"/> the excess elements are silently discarded.
    /// </param>
    public void AppendJoin<T>(
        ReadOnlySpan<char> separator,
        IEnumerable<T> values,
        int maxItems,
        AppendElement<int>? appendOverflow = null
    )
        where T : ISpanFormattable
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxItems);
        int count = 0;
        int overflow = 0;
        foreach (T item in values)
        {
            if (count < maxItems)
            {
                if (count > 0)
                    Append(separator);
                Append(item);
            }
            else
            {
                overflow++;
            }
            count++;
        }
        if (overflow > 0)
            appendOverflow?.Invoke(ref this, overflow);
    }

    /// <summary>
    /// Appends up to <paramref name="maxItems"/> elements from <paramref name="values"/> separated
    /// by <paramref name="separator"/>. When the sequence exceeds <paramref name="maxItems"/> elements,
    /// appends <paramref name="separator"/>, the overflow count, then <paramref name="overflowSuffix"/>.
    /// </summary>
    /// <typeparam name="T">The element type.</typeparam>
    /// <param name="separator">The string placed between consecutive elements.</param>
    /// <param name="values">The elements to join.</param>
    /// <param name="maxItems">The maximum number of elements to emit.</param>
    /// <param name="overflowSuffix">Text appended after the overflow count. An empty span suppresses the suffix.</param>
    public void AppendJoin<T>(
        ReadOnlySpan<char> separator,
        IEnumerable<T> values,
        int maxItems,
        ReadOnlySpan<char> overflowSuffix
    )
        where T : ISpanFormattable
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxItems);
        int count = 0;
        int overflow = 0;
        foreach (T item in values)
        {
            if (count < maxItems)
            {
                if (count > 0)
                    Append(separator);
                Append(item);
            }
            else
            {
                overflow++;
            }
            count++;
        }
        if (overflow > 0)
            AppendOverflowTrailer(separator, overflow, overflowSuffix);
    }

    /// <summary>
    /// Appends each element from <paramref name="values"/> separated by <paramref name="separator"/>,
    /// formatting each element via the caller-supplied <paramref name="formatter"/>.
    /// </summary>
    /// <typeparam name="T">The element type.</typeparam>
    /// <typeparam name="TFormatter">The formatter type.</typeparam>
    /// <param name="separator">The string placed between consecutive elements.</param>
    /// <param name="values">The elements to join.</param>
    /// <param name="formatter">Formatter that appends one element to this builder.</param>
    public void AppendJoin<T, TFormatter>(ReadOnlySpan<char> separator, ReadOnlySpan<T> values, TFormatter formatter)
        where TFormatter : struct, IValueStringBuilderFormatter<T>
    {
        for (int i = 0; i < values.Length; i++)
        {
            if (i > 0)
                Append(separator);
            formatter.Append(ref this, values[i]);
        }
    }

    /// <summary>
    /// Appends each element from <paramref name="values"/> separated by <paramref name="separator"/>,
    /// formatting each element via the caller-supplied <paramref name="formatter"/>.
    /// </summary>
    /// <typeparam name="T">The element type.</typeparam>
    /// <typeparam name="TFormatter">The formatter type.</typeparam>
    /// <param name="separator">A single character placed between consecutive elements.</param>
    /// <param name="values">The elements to join.</param>
    /// <param name="formatter">Formatter that appends one element to this builder.</param>
    public void AppendJoin<T, TFormatter>(char separator, ReadOnlySpan<T> values, TFormatter formatter)
        where TFormatter : struct, IValueStringBuilderFormatter<T>
    {
        for (int i = 0; i < values.Length; i++)
        {
            if (i > 0)
                Append(separator);
            formatter.Append(ref this, values[i]);
        }
    }

    /// <summary>
    /// Appends <paramref name="prefix"/>, then a separator-delimited list of <paramref name="values"/>,
    /// then <paramref name="suffix"/>.
    /// </summary>
    /// <typeparam name="T">The element type.</typeparam>
    /// <typeparam name="TFormatter">The formatter type.</typeparam>
    /// <param name="prefix">The text written before the joined values.</param>
    /// <param name="separator">The text placed between consecutive elements.</param>
    /// <param name="suffix">The text written after the joined values.</param>
    /// <param name="values">The elements to join.</param>
    /// <param name="formatter">Formatter that appends one element to this builder.</param>
    public void AppendEnclosedJoin<T, TFormatter>(
        ReadOnlySpan<char> prefix,
        ReadOnlySpan<char> separator,
        ReadOnlySpan<char> suffix,
        ReadOnlySpan<T> values,
        TFormatter formatter
    )
        where TFormatter : struct, IValueStringBuilderFormatter<T>
    {
        Append(prefix);
        AppendJoin(separator, values, formatter);
        Append(suffix);
    }

    /// <summary>
    /// Appends <paramref name="prefix"/>, then a separator-delimited list of <paramref name="values"/>,
    /// then <paramref name="suffix"/>.
    /// </summary>
    /// <typeparam name="T">The element type.</typeparam>
    /// <typeparam name="TFormatter">The formatter type.</typeparam>
    /// <param name="prefix">The text written before the joined values.</param>
    /// <param name="separator">The text placed between consecutive elements.</param>
    /// <param name="suffix">The text written after the joined values.</param>
    /// <param name="values">The elements to join.</param>
    /// <param name="formatter">Formatter that appends one element to this builder.</param>
    public void AppendEnclosedJoin<T, TFormatter>(
        ReadOnlySpan<char> prefix,
        ReadOnlySpan<char> separator,
        ReadOnlySpan<char> suffix,
        IEnumerable<T> values,
        TFormatter formatter
    )
        where TFormatter : struct, IValueStringBuilderFormatter<T>
    {
        Append(prefix);
        AppendJoin(separator, values, formatter);
        Append(suffix);
    }

    /// <summary>
    /// Appends <paramref name="prefix"/>, then a separator-delimited list of up to
    /// <paramref name="maxItems"/> formatted <paramref name="values"/>, then
    /// <paramref name="suffix"/>. When the sequence exceeds <paramref name="maxItems"/>,
    /// appends <paramref name="separator"/>, the overflow count, then
    /// <paramref name="overflowSuffix"/> before <paramref name="suffix"/>.
    /// </summary>
    /// <typeparam name="T">The element type.</typeparam>
    /// <typeparam name="TFormatter">The formatter type.</typeparam>
    /// <param name="prefix">The text written before the joined values.</param>
    /// <param name="separator">The text placed between consecutive elements.</param>
    /// <param name="suffix">The text written after the joined values.</param>
    /// <param name="values">The elements to join.</param>
    /// <param name="formatter">Formatter that appends one element to this builder.</param>
    /// <param name="maxItems">The maximum number of elements to emit.</param>
    /// <param name="overflowSuffix">Text appended after the overflow count. An empty span suppresses the suffix.</param>
    public void AppendEnclosedJoin<T, TFormatter>(
        ReadOnlySpan<char> prefix,
        ReadOnlySpan<char> separator,
        ReadOnlySpan<char> suffix,
        IEnumerable<T> values,
        TFormatter formatter,
        int maxItems,
        ReadOnlySpan<char> overflowSuffix
    )
        where TFormatter : struct, IValueStringBuilderFormatter<T>
    {
        Append(prefix);
        AppendJoinMaxItems(separator, values, formatter, maxItems, overflowSuffix);
        Append(suffix);
    }

    /// <summary>
    /// Appends <paramref name="prefix"/>, then a separator-delimited list of up to
    /// <paramref name="maxItems"/> formatted <paramref name="values"/>, then
    /// <paramref name="suffix"/>. When the sequence exceeds <paramref name="maxItems"/>,
    /// appends <paramref name="separator"/>, the overflow count, then
    /// <paramref name="overflowSuffix"/> before <paramref name="suffix"/>.
    /// </summary>
    /// <typeparam name="T">The element type.</typeparam>
    /// <typeparam name="TFormatter">The formatter type.</typeparam>
    /// <param name="prefix">The text written before the joined values.</param>
    /// <param name="separator">The character placed between consecutive elements.</param>
    /// <param name="suffix">The text written after the joined values.</param>
    /// <param name="values">The elements to join.</param>
    /// <param name="formatter">Formatter that appends one element to this builder.</param>
    /// <param name="maxItems">The maximum number of elements to emit.</param>
    /// <param name="overflowSuffix">Text appended after the overflow count. An empty span suppresses the suffix.</param>
    public void AppendEnclosedJoin<T, TFormatter>(
        ReadOnlySpan<char> prefix,
        char separator,
        ReadOnlySpan<char> suffix,
        IEnumerable<T> values,
        TFormatter formatter,
        int maxItems,
        ReadOnlySpan<char> overflowSuffix
    )
        where TFormatter : struct, IValueStringBuilderFormatter<T>
    {
        Append(prefix);
        AppendJoinMaxItems(separator, values, formatter, maxItems, overflowSuffix);
        Append(suffix);
    }

    /// <summary>
    /// Appends <paramref name="prefix"/>, then a separator-delimited list of <paramref name="values"/>,
    /// then <paramref name="suffix"/>.
    /// </summary>
    /// <typeparam name="T">The element type.</typeparam>
    /// <param name="prefix">The text written before the joined values.</param>
    /// <param name="separator">The text placed between consecutive elements.</param>
    /// <param name="suffix">The text written after the joined values.</param>
    /// <param name="values">The elements to join.</param>
    /// <param name="format">An optional format string applied to each element.</param>
    /// <param name="provider">An optional culture-specific format provider.</param>
    public void AppendEnclosedJoin<T>(
        ReadOnlySpan<char> prefix,
        ReadOnlySpan<char> separator,
        ReadOnlySpan<char> suffix,
        ReadOnlySpan<T> values,
        ReadOnlySpan<char> format = default,
        IFormatProvider? provider = null
    )
        where T : ISpanFormattable
    {
        Append(prefix);
        AppendJoin(separator, values, format, provider);
        Append(suffix);
    }

    /// <summary>
    /// Appends <paramref name="prefix"/>, then a separator-delimited list of <paramref name="values"/>,
    /// then <paramref name="suffix"/>.
    /// </summary>
    /// <typeparam name="T">The element type.</typeparam>
    /// <param name="prefix">The text written before the joined values.</param>
    /// <param name="separator">The text placed between consecutive elements.</param>
    /// <param name="suffix">The text written after the joined values.</param>
    /// <param name="values">The elements to join.</param>
    /// <param name="format">An optional format string applied to each element.</param>
    /// <param name="provider">An optional culture-specific format provider.</param>
    public void AppendEnclosedJoin<T>(
        ReadOnlySpan<char> prefix,
        ReadOnlySpan<char> separator,
        ReadOnlySpan<char> suffix,
        IEnumerable<T> values,
        ReadOnlySpan<char> format = default,
        IFormatProvider? provider = null
    )
        where T : ISpanFormattable
    {
        Append(prefix);
        AppendJoin(separator, values, format, provider);
        Append(suffix);
    }

    /// <summary>
    /// Appends <paramref name="prefix"/>, then a separator-delimited list of up to
    /// <paramref name="maxItems"/> formatted <paramref name="values"/>, then
    /// <paramref name="suffix"/>. When the sequence exceeds <paramref name="maxItems"/>,
    /// appends <paramref name="separator"/>, the overflow count, then
    /// <paramref name="overflowSuffix"/> before <paramref name="suffix"/>.
    /// </summary>
    /// <typeparam name="T">The element type.</typeparam>
    /// <param name="prefix">The text written before the joined values.</param>
    /// <param name="separator">The text placed between consecutive elements.</param>
    /// <param name="suffix">The text written after the joined values.</param>
    /// <param name="values">The elements to join.</param>
    /// <param name="maxItems">The maximum number of elements to emit.</param>
    /// <param name="overflowSuffix">Text appended after the overflow count. An empty span suppresses the suffix.</param>
    public void AppendEnclosedJoin<T>(
        ReadOnlySpan<char> prefix,
        ReadOnlySpan<char> separator,
        ReadOnlySpan<char> suffix,
        IEnumerable<T> values,
        int maxItems,
        ReadOnlySpan<char> overflowSuffix
    )
        where T : ISpanFormattable
    {
        Append(prefix);
        AppendJoin(separator, values, maxItems, overflowSuffix);
        Append(suffix);
    }

    /// <summary>
    /// Appends <paramref name="prefix"/>, then a separator-delimited list of <paramref name="values"/>,
    /// then <paramref name="suffix"/>.
    /// </summary>
    /// <typeparam name="T">The element type.</typeparam>
    /// <param name="prefix">The text written before the joined values.</param>
    /// <param name="separator">The character placed between consecutive elements.</param>
    /// <param name="suffix">The text written after the joined values.</param>
    /// <param name="values">The elements to join.</param>
    /// <param name="format">An optional format string applied to each element.</param>
    /// <param name="provider">An optional culture-specific format provider.</param>
    public void AppendEnclosedJoin<T>(
        ReadOnlySpan<char> prefix,
        char separator,
        ReadOnlySpan<char> suffix,
        ReadOnlySpan<T> values,
        ReadOnlySpan<char> format = default,
        IFormatProvider? provider = null
    )
        where T : ISpanFormattable
    {
        Append(prefix);
        AppendJoin(separator, values, format, provider);
        Append(suffix);
    }

    /// <summary>
    /// Appends <paramref name="prefix"/>, then a separator-delimited list of <paramref name="values"/>,
    /// then <paramref name="suffix"/>.
    /// </summary>
    /// <typeparam name="T">The element type.</typeparam>
    /// <param name="prefix">The text written before the joined values.</param>
    /// <param name="separator">The character placed between consecutive elements.</param>
    /// <param name="suffix">The text written after the joined values.</param>
    /// <param name="values">The elements to join.</param>
    /// <param name="format">An optional format string applied to each element.</param>
    /// <param name="provider">An optional culture-specific format provider.</param>
    public void AppendEnclosedJoin<T>(
        ReadOnlySpan<char> prefix,
        char separator,
        ReadOnlySpan<char> suffix,
        IEnumerable<T> values,
        ReadOnlySpan<char> format = default,
        IFormatProvider? provider = null
    )
        where T : ISpanFormattable
    {
        Append(prefix);
        AppendJoin(separator, values, format, provider);
        Append(suffix);
    }

    /// <summary>
    /// Appends <paramref name="prefix"/>, then a separator-delimited list of up to
    /// <paramref name="maxItems"/> formatted <paramref name="values"/>, then
    /// <paramref name="suffix"/>. When the sequence exceeds <paramref name="maxItems"/>,
    /// appends <paramref name="separator"/>, the overflow count, then
    /// <paramref name="overflowSuffix"/> before <paramref name="suffix"/>.
    /// </summary>
    /// <typeparam name="T">The element type.</typeparam>
    /// <param name="prefix">The text written before the joined values.</param>
    /// <param name="separator">The character placed between consecutive elements.</param>
    /// <param name="suffix">The text written after the joined values.</param>
    /// <param name="values">The elements to join.</param>
    /// <param name="maxItems">The maximum number of elements to emit.</param>
    /// <param name="overflowSuffix">Text appended after the overflow count. An empty span suppresses the suffix.</param>
    public void AppendEnclosedJoin<T>(
        ReadOnlySpan<char> prefix,
        char separator,
        ReadOnlySpan<char> suffix,
        IEnumerable<T> values,
        int maxItems,
        ReadOnlySpan<char> overflowSuffix
    )
        where T : ISpanFormattable
    {
        Append(prefix);
        AppendJoin(separator, values, maxItems, overflowSuffix);
        Append(suffix);
    }

    /// <summary>
    /// Appends each element from <paramref name="values"/> separated by <paramref name="separator"/>,
    /// formatting each element via the caller-supplied <paramref name="append"/> delegate.
    /// </summary>
    /// <typeparam name="T">The element type.</typeparam>
    /// <param name="separator">The string placed between consecutive elements.</param>
    /// <param name="values">The elements to join.</param>
    /// <param name="append">Delegate that appends one element to this builder.</param>
    public void AppendJoin<T>(ReadOnlySpan<char> separator, IEnumerable<T> values, AppendElement<T> append)
    {
        bool first = true;
        foreach (T item in values)
        {
            if (!first)
                Append(separator);
            append(ref this, item);
            first = false;
        }
    }

    /// <summary>
    /// Appends each element from <paramref name="values"/> separated by <paramref name="separator"/>,
    /// formatting each element via the caller-supplied <paramref name="formatter"/>.
    /// </summary>
    /// <typeparam name="T">The element type.</typeparam>
    /// <typeparam name="TFormatter">The formatter type.</typeparam>
    /// <param name="separator">The string placed between consecutive elements.</param>
    /// <param name="values">The elements to join.</param>
    /// <param name="formatter">Formatter that appends one element to this builder.</param>
    public void AppendJoin<T, TFormatter>(ReadOnlySpan<char> separator, IEnumerable<T> values, TFormatter formatter)
        where TFormatter : struct, IValueStringBuilderFormatter<T>
    {
        bool first = true;
        foreach (T item in values)
        {
            if (!first)
                Append(separator);
            formatter.Append(ref this, item);
            first = false;
        }
    }

    /// <summary>
    /// Appends each element from <paramref name="values"/> separated by <paramref name="separator"/>,
    /// formatting each element via the caller-supplied <paramref name="append"/> delegate.
    /// </summary>
    /// <typeparam name="T">The element type.</typeparam>
    /// <param name="separator">A single character placed between consecutive elements.</param>
    /// <param name="values">The elements to join.</param>
    /// <param name="append">Delegate that appends one element to this builder.</param>
    public void AppendJoin<T>(char separator, IEnumerable<T> values, AppendElement<T> append)
    {
        bool first = true;
        foreach (T item in values)
        {
            if (!first)
                Append(separator);
            append(ref this, item);
            first = false;
        }
    }

    /// <summary>
    /// Appends each element from <paramref name="values"/> separated by <paramref name="separator"/>,
    /// formatting each element via the caller-supplied <paramref name="formatter"/>.
    /// </summary>
    /// <typeparam name="T">The element type.</typeparam>
    /// <typeparam name="TFormatter">The formatter type.</typeparam>
    /// <param name="separator">A single character placed between consecutive elements.</param>
    /// <param name="values">The elements to join.</param>
    /// <param name="formatter">Formatter that appends one element to this builder.</param>
    public void AppendJoin<T, TFormatter>(char separator, IEnumerable<T> values, TFormatter formatter)
        where TFormatter : struct, IValueStringBuilderFormatter<T>
    {
        bool first = true;
        foreach (T item in values)
        {
            if (!first)
                Append(separator);
            formatter.Append(ref this, item);
            first = false;
        }
    }

    /// <summary>
    /// Ensures the backing buffer has at least <paramref name="capacity"/> characters of total
    /// capacity. Call this before an append loop when the final size is known upfront to avoid
    /// repeated grows and their associated copy cost.
    /// </summary>
    /// <param name="capacity">The minimum total number of characters the buffer must hold.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="capacity"/> is negative.
    /// </exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void EnsureCapacity(int capacity)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(capacity);
        if (capacity > _chars.Length)
            Grow(capacity - Length);
    }

    /// <summary>
    /// Returns a read-only view of the characters written so far without allocating or
    /// disposing the builder.
    /// </summary>
    /// <returns>
    /// A <see cref="ReadOnlySpan{T}"/> over the characters accumulated so far.
    /// The span is valid only for the lifetime of this builder.
    /// </returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly ReadOnlySpan<char> AsSpan() => _chars[..Length];

    /// <summary>
    /// Writes the accumulated characters directly to <paramref name="writer"/> without
    /// materializing a heap string.
    /// </summary>
    /// <param name="writer">The destination <see cref="TextWriter"/>.</param>
    /// <remarks>
    /// Use this in <c>Dump(TextWriter)</c> overloads to avoid the intermediate string
    /// allocation that <see cref="ToString()"/> produces.
    /// </remarks>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly void WriteTo(TextWriter writer) => writer.Write(AsSpan());

    /// <summary>
    /// Encodes the accumulated characters with <paramref name="encoding"/> and appends the
    /// resulting bytes to <paramref name="buffer"/>.
    /// </summary>
    /// <param name="encoding">The text encoding to use.</param>
    /// <param name="buffer">The destination byte buffer.</param>
    /// <remarks>
    /// Use this when a text payload is staged in a <see cref="ValueStringBuilder"/> but the
    /// final sink is byte-oriented. This avoids repeating the byte-count, grow, copy, and
    /// length-advance sequence at each call site.
    /// </remarks>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly void WriteEncodedTo(Encoding encoding, ref ValueByteBuffer buffer)
    {
        ArgumentNullException.ThrowIfNull(encoding);
        buffer.WriteEncoded(AsSpan(), encoding);
    }

    /// <summary>
    /// Appends <paramref name="value"/> and pads to at least <paramref name="width"/>
    /// characters with <paramref name="padChar"/>.
    /// </summary>
    /// <param name="value">The value to append.</param>
    /// <param name="width">The minimum total width of the appended field.</param>
    /// <param name="leftAlign"><see langword="true"/> to append padding after the value; otherwise before it.</param>
    /// <param name="padChar">The character used for padding.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void AppendPadded(int value, int width, bool leftAlign = true, char padChar = ' ') =>
        AppendPadded<int>(value, width, leftAlign, padChar);

    /// <summary>
    /// Appends <paramref name="value"/> and pads to at least <paramref name="width"/>
    /// characters with <paramref name="padChar"/>.
    /// </summary>
    /// <param name="value">The value to append.</param>
    /// <param name="width">The minimum total width of the appended field.</param>
    /// <param name="leftAlign"><see langword="true"/> to append padding after the value; otherwise before it.</param>
    /// <param name="padChar">The character used for padding.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void AppendPadded(long value, int width, bool leftAlign = true, char padChar = ' ') =>
        AppendPadded<long>(value, width, leftAlign, padChar);

    /// <summary>
    /// Appends <paramref name="value"/> and pads to at least <paramref name="width"/>
    /// characters with <paramref name="padChar"/>.
    /// </summary>
    /// <param name="value">The text to append. An empty span is allowed.</param>
    /// <param name="width">The minimum total width of the appended field.</param>
    /// <param name="leftAlign"><see langword="true"/> to append padding after the value; otherwise before it.</param>
    /// <param name="padChar">The character used for padding.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void AppendPadded(ReadOnlySpan<char> value, int width, bool leftAlign = true, char padChar = ' ')
    {
        ArgumentOutOfRangeException.ThrowIfNegative(width);
        int padCount = width - value.Length;

        if (!leftAlign && padCount > 0)
            AppendPadding(padCount, padChar);

        Append(value);

        if (leftAlign && padCount > 0)
            AppendPadding(padCount, padChar);
    }

    /// <summary>
    /// Appends <paramref name="value"/> and pads to at least <paramref name="width"/>
    /// characters with <paramref name="padChar"/>.
    /// </summary>
    /// <param name="value">The text to append. A <see langword="null"/> value is treated as empty text.</param>
    /// <param name="width">The minimum total width of the appended field.</param>
    /// <param name="leftAlign"><see langword="true"/> to append padding after the value; otherwise before it.</param>
    /// <param name="padChar">The character used for padding.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void AppendPadded(string? value, int width, bool leftAlign = true, char padChar = ' ') =>
        AppendPadded(value is null ? ReadOnlySpan<char>.Empty : value.AsSpan(), width, leftAlign, padChar);

    /// <summary>
    /// Formats <paramref name="value"/> directly into the builder and pads to at least
    /// <paramref name="width"/> characters with <paramref name="padChar"/>.
    /// </summary>
    /// <typeparam name="T">Any type that implements <see cref="ISpanFormattable"/>.</typeparam>
    /// <param name="value">The value to append.</param>
    /// <param name="width">The minimum total width of the appended field.</param>
    /// <param name="leftAlign"><see langword="true"/> to append padding after the value; otherwise before it.</param>
    /// <param name="padChar">The character used for padding.</param>
    /// <param name="format">An optional format string applied to the value.</param>
    /// <param name="provider">An optional culture-specific format provider.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void AppendPadded<T>(
        T value,
        int width,
        bool leftAlign = true,
        char padChar = ' ',
        ReadOnlySpan<char> format = default,
        IFormatProvider? provider = null
    )
        where T : ISpanFormattable
    {
        ArgumentOutOfRangeException.ThrowIfNegative(width);

        int start = Length;
        Append(value, format, provider);

        int padCount = width - (Length - start);
        if (padCount <= 0)
            return;

        if (leftAlign)
        {
            AppendPadding(padCount, padChar);
            return;
        }

        InsertPadding(start, padCount, padChar);
    }

    /// <summary>
    /// Resets the builder to empty, retaining the current backing buffer for reuse.
    /// Does not return any rented <see cref="ArrayPool{T}"/> buffer.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Clear() => Length = 0;

    /// <summary>
    /// Removes all trailing occurrences of <paramref name="trimChar"/> from the written
    /// characters. If the builder is empty or does not end with <paramref name="trimChar"/>,
    /// this is a no-op.
    /// </summary>
    /// <param name="trimChar">The character to remove from the end.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void TrimEnd(char trimChar)
    {
        while (Length > 0 && _chars[Length - 1] == trimChar)
            Length--;
    }

    /// <summary>
    /// Removes all trailing characters that are present in <paramref name="trimChars"/>.
    /// If the builder is empty or <paramref name="trimChars"/> is empty, this is a no-op.
    /// </summary>
    /// <param name="trimChars">The set of characters to remove from the end.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void TrimEnd(ReadOnlySpan<char> trimChars)
    {
        if (trimChars.IsEmpty)
            return;

        while (Length > 0 && trimChars.Contains(_chars[Length - 1]))
            Length--;
    }

    /// <summary>
    /// Materializes the accumulated characters into a new <see cref="string"/> and releases any
    /// rented <see cref="ArrayPool{T}"/> buffer back to the pool.
    /// </summary>
    /// <returns>A new string containing all characters appended so far.</returns>
    /// <remarks>
    /// This method disposes the builder. Do not use it after calling <see cref="ToString()"/>.
    /// To reuse the builder, call <see cref="Clear()"/> instead.
    /// </remarks>
    public override string ToString()
    {
        string s = new(_chars[..Length]);
        Dispose();
        return s;
    }

    /// <summary>
    /// Releases any <see cref="ArrayPool{T}"/> buffer rented by this builder and zeroes the
    /// internal span reference.
    /// </summary>
    /// <remarks>
    /// Calling <see cref="Dispose()"/> explicitly is only necessary when the builder is
    /// abandoned before <see cref="ToString()"/> is called (for example, in an early-exit
    /// path). <see cref="ToString()"/> calls <see cref="Dispose()"/> automatically.
    /// </remarks>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose()
    {
        char[]? toReturn = _arrayFromPool;
        // Zero both fields before returning to pool so a stale reference to this
        // struct cannot read from recycled memory (use-after-free defence).
        _arrayFromPool = null;
        _chars = default;
        if (toReturn is not null)
            ArrayPool<char>.Shared.Return(toReturn);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void Grow(int additionalCapacityBeyondPos)
    {
        int newCapacity = Math.Max(Length + additionalCapacityBeyondPos, _chars.Length * 2);
        char[] newArray = ArrayPool<char>.Shared.Rent(newCapacity);
        _chars[..Length].CopyTo(newArray);
        char[]? toReturn = _arrayFromPool;
        _chars = _arrayFromPool = newArray;
        if (toReturn is not null)
            ArrayPool<char>.Shared.Return(toReturn);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void AppendSpanCopy(scoped ReadOnlySpan<char> value)
    {
        if (value.IsEmpty)
            return;
        if (Length + value.Length > _chars.Length)
            Grow(value.Length);
        value.CopyTo(_chars[Length..]);
        Length += value.Length;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void AppendPadding(int count, char padChar)
    {
        if (count <= 0)
            return;
        if (Length + count > _chars.Length)
            Grow(count);

        _chars.Slice(Length, count).Fill(padChar);
        Length += count;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void InsertPadding(int start, int count, char padChar)
    {
        if (count <= 0)
            return;
        if (Length + count > _chars.Length)
            Grow(count);

        _chars[start..Length].CopyTo(_chars[(start + count)..]);
        _chars.Slice(start, count).Fill(padChar);
        Length += count;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void AppendOverflowTrailer(char separator, int overflow, ReadOnlySpan<char> overflowSuffix)
    {
        Append(separator);
        Append('+');
        Append(overflow);
        if (!overflowSuffix.IsEmpty)
            Append(overflowSuffix);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void AppendOverflowTrailer(ReadOnlySpan<char> separator, int overflow, ReadOnlySpan<char> overflowSuffix)
    {
        Append(separator);
        Append('+');
        Append(overflow);
        if (!overflowSuffix.IsEmpty)
            Append(overflowSuffix);
    }

    private void AppendJoinMaxItems<T, TFormatter>(
        char separator,
        IEnumerable<T> values,
        TFormatter formatter,
        int maxItems,
        ReadOnlySpan<char> overflowSuffix
    )
        where TFormatter : struct, IValueStringBuilderFormatter<T>
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxItems);
        int count = 0;
        int overflow = 0;
        foreach (T item in values)
        {
            if (count < maxItems)
            {
                if (count > 0)
                    Append(separator);
                formatter.Append(ref this, item);
            }
            else
            {
                overflow++;
            }

            count++;
        }

        if (overflow > 0)
            AppendOverflowTrailer(separator, overflow, overflowSuffix);
    }

    private void AppendJoinMaxItems<T, TFormatter>(
        ReadOnlySpan<char> separator,
        IEnumerable<T> values,
        TFormatter formatter,
        int maxItems,
        ReadOnlySpan<char> overflowSuffix
    )
        where TFormatter : struct, IValueStringBuilderFormatter<T>
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxItems);
        int count = 0;
        int overflow = 0;
        foreach (T item in values)
        {
            if (count < maxItems)
            {
                if (count > 0)
                    Append(separator);
                formatter.Append(ref this, item);
            }
            else
            {
                overflow++;
            }

            count++;
        }

        if (overflow > 0)
            AppendOverflowTrailer(separator, overflow, overflowSuffix);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void AppendHexCore(ulong value, int digits)
    {
        if (Length + digits > _chars.Length)
            Grow(digits);
        ReadOnlySpan<byte> table = "0123456789ABCDEF"u8;
        int destinationIndex = Length;
        for (int shift = (digits - 1) * 4; shift >= 0; shift -= 4)
            _chars[destinationIndex++] = (char)table[(int)((value >> shift) & 0xF)];
        Length = destinationIndex;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void AppendHexCore(ReadOnlySpan<byte> bytes, ReadOnlySpan<char> separator)
    {
        ReadOnlySpan<byte> table = "0123456789ABCDEF"u8;
        int destinationIndex = Length;

        for (int i = 0; i < bytes.Length; i++)
        {
            if (i > 0 && !separator.IsEmpty)
            {
                separator.CopyTo(_chars[destinationIndex..]);
                destinationIndex += separator.Length;
            }

            byte value = bytes[i];
            _chars[destinationIndex++] = (char)table[value >> 4];
            _chars[destinationIndex++] = (char)table[value & 0x0F];
        }

        Length = destinationIndex;
    }
}
