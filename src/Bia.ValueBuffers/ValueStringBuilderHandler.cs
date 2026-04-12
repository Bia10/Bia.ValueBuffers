using System.Runtime.CompilerServices;

namespace Bia.ValueBuffers;

/// <summary>
/// Interpolated-string handler for <see cref="ValueStringBuilder"/>.
/// Enables <c>sb.Append($"key={value}")</c> and <c>sb.AppendLine($"key={value}")</c>
/// to write directly into the builder without allocating a temporary string.
/// </summary>
/// <remarks>
/// The compiler automatically instantiates this handler when an interpolated string is
/// passed to <see cref="ValueStringBuilder.Append(ref ValueStringBuilderHandler)"/> or
/// <see cref="ValueStringBuilder.AppendLine(ref ValueStringBuilderHandler)"/>.
/// <para>
/// Because <see cref="ValueStringBuilder"/> is a <c>ref struct</c>, a <c>ref</c> field to it is
/// prohibited (CS9050). Instead the handler holds a value copy of the caller's builder.
/// All writes accumulate in that copy; the terminus methods
/// (<see cref="ValueStringBuilder.Append(ref ValueStringBuilderHandler)"/> and
/// <see cref="ValueStringBuilder.AppendLine(ref ValueStringBuilderHandler)"/>) copy the
/// mutated state back to the caller's instance via <c>this = handler._vsb</c>.
/// Both the handler copy and the original share the same backing buffer until a grow;
/// if a grow occurs inside the handler the old buffer is already returned to the pool
/// and the new one is propagated back at the terminus.
/// </para>
/// </remarks>
[InterpolatedStringHandler]
public ref struct ValueStringBuilderHandler
{
    // Value copy of the caller's builder. Writes go here; state is copied back in the terminus.
    internal ValueStringBuilder _vsb;

    /// <summary>
    /// Compiler-required constructor called when an interpolated string is passed to
    /// <see cref="ValueStringBuilder.Append(ref ValueStringBuilderHandler)"/> or
    /// <see cref="ValueStringBuilder.AppendLine(ref ValueStringBuilderHandler)"/>.
    /// </summary>
    /// <param name="literalLength">Total character count of all literal segments — used as a pre-grow hint.</param>
    /// <param name="formattedCount">Number of interpolation holes — required by the handler protocol.</param>
    /// <param name="vsb">The target builder. Its current state is copied into this handler by value.</param>
    public ValueStringBuilderHandler(int literalLength, int formattedCount, ValueStringBuilder vsb)
    {
        _vsb = vsb;
        if (literalLength > 0)
            _vsb.EnsureCapacity(_vsb.Length + literalLength);
    }

    /// <summary>Appends a string literal segment of the interpolated string.</summary>
    public void AppendLiteral(string s) => _vsb.Append(s);

    /// <summary>Appends a span-formattable value using its default format.</summary>
    public void AppendFormatted<T>(T value)
        where T : ISpanFormattable => _vsb.Append(value);

    /// <summary>Appends a span-formattable value using the specified format string.</summary>
    /// <param name="value">The value to format.</param>
    /// <param name="format">The format string, e.g. <c>"X3"</c>, <c>"F2"</c>.</param>
    public void AppendFormatted<T>(T value, string? format)
        where T : ISpanFormattable => _vsb.Append(value, format.AsSpan());

    /// <summary>Appends a span of characters.</summary>
    public void AppendFormatted(ReadOnlySpan<char> value) => _vsb.Append(value);

    /// <summary>Appends a string value, or nothing if <see langword="null"/>.</summary>
    public void AppendFormatted(string? value) => _vsb.Append(value);

    /// <summary>Appends a single character.</summary>
    public void AppendFormatted(char value) => _vsb.Append(value);
}
