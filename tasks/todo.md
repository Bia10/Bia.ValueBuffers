# Current Task

- [x] Add `IEnumerable<T>` join overloads for `ISpanFormattable` values.
- [x] Add span-based `AppendHex` helpers for `ReadOnlySpan<byte>`.
- [x] Add UTF-8-first formatting helpers on `ValueByteBuffer`.
- [x] Expand README/changelog/public API output for the 0.6.0 APIs.
- [x] Run formatting and targeted validation, then capture the result.

# 0.6.0 Scope

- [x] `ValueStringBuilder.AppendJoin<T>(ReadOnlySpan<char>, IEnumerable<T>, ReadOnlySpan<char>, IFormatProvider?) where T : ISpanFormattable`
- [x] `ValueStringBuilder.AppendEnclosedJoin<T>(ReadOnlySpan<char>, ReadOnlySpan<char>, ReadOnlySpan<char>, IEnumerable<T>, ReadOnlySpan<char>, IFormatProvider?) where T : ISpanFormattable`
- [x] `ValueStringBuilder.AppendHex(ReadOnlySpan<byte>)`
- [x] `ValueStringBuilder.AppendHex(ReadOnlySpan<byte>, ReadOnlySpan<char> separator)`
- [x] `ValueByteBuffer.WriteUtf8<T>(T, ReadOnlySpan<char>, IFormatProvider?) where T : IUtf8SpanFormattable`

# Result

- [x] API changes implemented.
- [x] Tests added for joins, hex spans, and UTF-8 formatting.
- [x] README, changelog, and public API reference updated.
- [x] Formatting and targeted tests completed successfully.

- Targeted validation passed: 123 tests, 0 failures.