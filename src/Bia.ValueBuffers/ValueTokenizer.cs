using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Bia.ValueBuffers;

/// <summary>
/// Zero-allocation tokenizer that scans a <see cref="ReadOnlySpan{T}"/> of characters
/// for delimiter-bounded tokens.
/// </summary>
/// <remarks>
/// Tokens are extracted as <see cref="ReadOnlySpan{T}"/> slices of the original input —
/// no heap allocations occur during scanning. Call <c>.ToString()</c> on a token only when
/// a heap string is genuinely required.
/// </remarks>
[StructLayout(LayoutKind.Auto)]
public ref struct ValueTokenizer
{
    private readonly ReadOnlySpan<char> _source;
    private int _pos;
    private readonly char _open;
    private readonly char _close;

    /// <summary>
    /// Initializes a new tokenizer over <paramref name="input"/>.
    /// </summary>
    /// <param name="input">The character data to scan.</param>
    /// <param name="open">Opening delimiter (default <c>'{'</c>).</param>
    /// <param name="close">Closing delimiter (default <c>'}'</c>).</param>
    public ValueTokenizer(ReadOnlySpan<char> input, char open = '{', char close = '}')
    {
        _source = input;
        _pos = 0;
        _open = open;
        _close = close;
    }

    /// <summary>Current scan index within the source span.</summary>
    public readonly int Position => _pos;

    /// <summary>Whether the scanner has reached the end of the source.</summary>
    public readonly bool IsAtEnd => _pos >= _source.Length;

    /// <summary>
    /// Finds the next flat (non-nested) token delimited by <c>open</c> … <c>close</c>.
    /// Advances the position past the closing delimiter.
    /// </summary>
    /// <param name="token">
    /// When this method returns <see langword="true"/>, contains the content between the
    /// delimiters (exclusive); otherwise an empty span.
    /// </param>
    /// <returns>
    /// <see langword="true"/> if a complete token was found; <see langword="false"/> if no
    /// further tokens exist or the closing delimiter is missing.
    /// </returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryReadNext(out ReadOnlySpan<char> token)
    {
        int openIdx = _source[_pos..].IndexOf(_open);
        if (openIdx < 0)
        {
            token = default;
            return false;
        }

        int absoluteOpen = _pos + openIdx;
        int start = absoluteOpen + 1;

        int closeOffset = _source[start..].IndexOf(_close);
        if (closeOffset < 0)
        {
            token = default;
            return false;
        }

        int closeIdx = start + closeOffset;
        token = _source[start..closeIdx];
        _pos = closeIdx + 1;
        return true;
    }

    /// <summary>
    /// Finds the next token that respects nested delimiter pairs.
    /// <c>{outer {inner} still outer}</c> is returned as a single token
    /// <c>outer {inner} still outer</c>.
    /// </summary>
    /// <param name="token">
    /// When this method returns <see langword="true"/>, contains the content between the
    /// outermost delimiters (exclusive); otherwise an empty span.
    /// </param>
    /// <returns>
    /// <see langword="true"/> if a complete nested token was found; <see langword="false"/>
    /// if no opening delimiter remains or the nesting is unbalanced.
    /// </returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryReadNested(out ReadOnlySpan<char> token)
    {
        int openOffset = _source[_pos..].IndexOf(_open);
        if (openOffset < 0)
        {
            token = default;
            return false;
        }

        int openIdx = _pos + openOffset;
        int depth = 1;
        int i = openIdx + 1;

        while (i < _source.Length)
        {
            if (_source[i] == _open)
                depth++;
            else if (_source[i] == _close)
            {
                depth--;
                if (depth == 0)
                    break;
            }

            i++;
        }

        if (depth != 0)
        {
            token = default;
            return false;
        }

        token = _source[(openIdx + 1)..i];
        _pos = i + 1;
        return true;
    }

    /// <summary>Resets the scan position to the beginning of the source.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Reset() => _pos = 0;
}
