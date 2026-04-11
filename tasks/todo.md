# Current Task

- [x] Add the next formatting-ergonomics API batch to `ValueStringBuilder` and `ValueByteBuffer`.
- [x] Cover the new overloads with focused tests and README example updates.
- [x] Regenerate public API/docs output and update `CHANGELOG.md`.
- [x] Run formatting and targeted validation, then capture the result.

# Planned Scope

- [x] `ValueStringBuilder.AppendJoin<T>(char, ReadOnlySpan<T>, ReadOnlySpan<char>, IFormatProvider?) where T : ISpanFormattable`
- [x] `ValueStringBuilder.AppendJoin<T>(char, IEnumerable<T>, ReadOnlySpan<char>, IFormatProvider?) where T : ISpanFormattable`
- [x] `ValueStringBuilder.AppendEnclosedJoin<T>(ReadOnlySpan<char>, char, ReadOnlySpan<char>, ReadOnlySpan<T>, ReadOnlySpan<char>, IFormatProvider?) where T : ISpanFormattable`
- [x] `ValueStringBuilder.AppendEnclosedJoin<T>(ReadOnlySpan<char>, char, ReadOnlySpan<char>, IEnumerable<T>, ReadOnlySpan<char>, IFormatProvider?) where T : ISpanFormattable`
- [x] `ValueStringBuilder.AppendPadded(...)` overloads for strings, spans, and `ISpanFormattable` values.
- [x] `ValueStringBuilder.AppendLine<T>(T, ReadOnlySpan<char>, IFormatProvider?) where T : ISpanFormattable`
- [x] `ValueStringBuilder.AppendHex(..., ReadOnlySpan<char> prefix)` overloads.
- [x] `ValueStringBuilder.TrimEnd(ReadOnlySpan<char>)`
- [x] `ValueByteBuffer.WriteTo(Stream)`

# Result

- [x] API changes implemented.
- [x] Tests and docs updated.
- [x] Formatting and targeted tests completed successfully.

- Targeted validation passed: 143 tests, 0 failures.