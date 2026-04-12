# Changelog

All notable changes to this project are documented in [GitHub Releases](https://github.com/Bia10/Bia.ValueBuffers/releases).

This project uses [MinVer](https://github.com/adamralph/minver) for semantic versioning based on git tags.

## [Unreleased]

## [0.9.0] - 2026-04-12

### Added

- **`ValueStringBuilder.AppendEnclosedJoin<T>(..., IEnumerable<T>, int, ReadOnlySpan<char>)`** and matching **`char` separator** overloads — bounded enclosed joins now mirror the 0.8.0 max-count `AppendJoin` APIs, emitting `separator + "+" + overflowCount + overflowSuffix` before the closing suffix when the source exceeds `maxItems`.
- **`ValueStringBuilder.AppendEnclosedJoin<T, TFormatter>(..., IEnumerable<T>, TFormatter, int, ReadOnlySpan<char>)`** and matching **`char` separator** overloads — formatter-driven enclosed joins now support the same bounded-output behavior without falling back to manual loops.
- **`ValueStringBuilderHandler.AppendFormatted(..., int alignment)`** overloads for strings, spans, chars, and `ISpanFormattable` values — standard interpolation alignment now works directly against `ValueStringBuilder` handler calls, including format-plus-alignment holes such as `$"{value,6:X2}"`.

### Changed

- **`ValueStringBuilder.Append(scoped ReadOnlySpan<char>)`** and **`ValueStringBuilder.AppendLine(scoped ReadOnlySpan<char>)`** now express their non-escaping copy semantics directly in the public signature, enabling the tested `ref ValueStringBuilder` + `scoped ReadOnlySpan<char>` helper pattern to compile without changing runtime behavior.
- **`ValueByteBuffer.EnsureCapacity(int)`** now guarantees the requested total capacity even when the buffer already contains data, matching its public contract instead of under-allocating from partially filled buffers.
- **`ValueByteBuffer.GetWritableSpan(int)`** and **`ValueByteBuffer.AdvanceLength(int)`** now reject negative counts and invalid length advances so callers cannot silently corrupt the buffer's public invariants.

### Documentation

- README examples, the generated public API snapshot, and the ref-safety planning notes were refreshed for the 0.9.0 surface and terminology.
- `ValueStringBuilderHandler` remarks now clarify that copy-back occurs only on successful terminus completion and that callers should discard the original builder if an exception escapes after a handler-induced grow.

## [0.8.0] - 2026-04-12

### Added

- **`ValueStringBuilderHandler`** — `[InterpolatedStringHandler]` ref struct that enables `sb.Append($"...")` and `sb.AppendLine($"...")` to write directly into the builder without allocating a temporary string. Each literal segment and formatted hole is appended immediately through a by-value builder copy that is copied back at the compiler terminus.
- **`ValueStringBuilder.Append(ref ValueStringBuilderHandler)`** and **`ValueStringBuilder.AppendLine(ref ValueStringBuilderHandler)`** — compiler terminus overloads that accept the handler; the `AppendLine` variant appends the trailing newline after all hole writes.
- **`ValueStringBuilder.Append(char, int)`** — appends a character repeated `count` times. Eliminates manual indentation loops and any `new string(c, n)` heap allocations at call sites.
- **`ValueStringBuilder.AppendLine(char, int)`** — companion to `Append(char, int)` that also appends a platform newline; collapses horizontal-rule separator patterns from a two-call `Append` + `AppendLine()` sequence to a single call.
- **`ValueStringBuilder.AppendJoin<T>(char, IEnumerable<T>, int, AppendElement<int>?)`**, **`AppendJoin<T>(char, IEnumerable<T>, int, ReadOnlySpan<char>)`**, and matching **`ReadOnlySpan<char>` separator** overloads — max-count join variants that emit up to `maxItems` elements and then either invoke a caller delegate with the overflow count or append `separator + "+" + count + overflowSuffix`. Removes the need for manual `show N then +M more` loops.
- **`ValueStringBuilder.AppendHex(uint, int)`**, **`AppendHex(uint, ReadOnlySpan<char>, int)`**, **`AppendHex(ulong, int)`**, **`AppendHex(ulong, ReadOnlySpan<char>, int)`** — minimum-width hex overloads that zero-pad to `minWidth` digits when the natural digit count is smaller. Eliminates the remaining two-call `Append("0x"); Append(value, "X"/"X3")` patterns at sites needing variable-width output.

## [0.7.0] - 2026-04-11

### Added

- **`ValueStringBuilder.AppendJoin<T>(char, ReadOnlySpan<T>, ...)`**, **`AppendJoin<T>(char, IEnumerable<T>, ...)`**, and matching **`AppendEnclosedJoin<T>(..., char, ...)`** overloads for `ISpanFormattable` values — removes the remaining separator-symmetry gap for single-character joins.
- **`ValueStringBuilder.AppendPadded(...)`** — fixed-width append helpers for strings, spans, and `ISpanFormattable` values without dropping to interpolation or temporary strings.
- **`ValueStringBuilder.AppendLine<T>(T, ...) where T : ISpanFormattable`** — direct formatted line appends for numeric and other span-formattable values.
- **`ValueStringBuilder.AppendHex(..., ReadOnlySpan<char> prefix)`** overloads for integral values plus **`AppendHex(ReadOnlySpan<byte>, ReadOnlySpan<char> prefix, ReadOnlySpan<char> separator)`** — keeps common `0x`-style hex rendering inside the builder API.
- **`ValueStringBuilder.TrimEnd(ReadOnlySpan<char>)`** — trims any trailing character from a caller-supplied set.
- **`ValueByteBuffer.WriteTo(Stream)`** — writes the accumulated byte span directly to a synchronous stream without first materializing a new array.

## [0.6.0] - 2026-04-11

### Added

- **`ValueStringBuilder.AppendJoin<T>(ReadOnlySpan<char>, IEnumerable<T>, ...) where T : ISpanFormattable`** — formats non-span primitive and other `ISpanFormattable` sequences directly into the builder without forcing `ToArray()` materialization.
- **`ValueStringBuilder.AppendEnclosedJoin<T>(ReadOnlySpan<char>, ReadOnlySpan<char>, ReadOnlySpan<char>, IEnumerable<T>, ...) where T : ISpanFormattable`** — adds prefix/join/suffix support for enumerable `ISpanFormattable` sequences.
- **`ValueStringBuilder.AppendHex(ReadOnlySpan<byte>)`** and **`AppendHex(ReadOnlySpan<byte>, ReadOnlySpan<char>)`** — builder-side bulk hex helpers for contiguous byte spans and separated byte dumps.
- **`ValueByteBuffer.WriteUtf8<T>(T, ReadOnlySpan<char>, IFormatProvider?) where T : IUtf8SpanFormattable`** — formats UTF-8-first values directly into the byte buffer without a temporary char buffer.

## [0.5.0] - 2026-04-11

### Added

- **`ValueByteBuffer.WriteEncoded(ReadOnlySpan<char>, Encoding)`** — encodes span-backed text directly into the byte buffer using any `Encoding` without allocating an intermediate `string` or `byte[]`.
- **`ValueStringBuilder.WriteEncodedTo(Encoding, ref ValueByteBuffer)`** — builder-to-buffer bridge that appends the encoded `WrittenSpan` directly into a caller-owned `ValueByteBuffer`.

## [0.4.0] - 2026-04-11

### Added

- **`IValueStringBuilderFormatter<T>`** — reusable formatter contract for appending values directly into a `ValueStringBuilder` without delegate allocations or temporary strings.
- **`ValueStringBuilder.AppendJoin<T>(ReadOnlySpan<char>, ReadOnlySpan<T>, ...) where T : ISpanFormattable`** — span-first sequence formatting for numeric and other `ISpanFormattable` values.
- **`ValueStringBuilder.AppendJoin<T, TFormatter>(...)`** — formatter-driven join overloads for `ReadOnlySpan<T>` and `IEnumerable<T>` sources with both `char` and `ReadOnlySpan<char>` separators.
- **`ValueStringBuilder.AppendEnclosedJoin<T>(...)`** and **`AppendEnclosedJoin<T, TFormatter>(...)`** — prefix/join/suffix helpers for bracketed and otherwise enclosed sequence output.
- **`ValueStringBuilder.AppendHex(ushort)`**, **`AppendHex(uint)`**, and **`AppendHex(ulong)`** — fixed-width uppercase hexadecimal append helpers for packed integral values.

## [0.3.0] - 2026-04-11

### Added

- **`ValueByteBuffer.WriteAsciiEncoded(ReadOnlySpan<char>)`** — encodes characters as ASCII bytes directly into the buffer (1 byte per char). Eliminates the intermediate `byte[]` allocation previously required by `Encoding.ASCII.GetBytes(string)`. Non-ASCII characters produce the substitution byte `0x3F` (`'?'`), matching `Encoding.ASCII` behavior.
- **`ValueByteBuffer.WriteInt32LittleEndianAll(ReadOnlySpan<int>)`** — writes a span of `int` values as a contiguous little-endian block with a single capacity check, replacing per-element loop patterns that each called `WriteInt32LittleEndian`.
- **`ValueByteBuffer.WriteInt64LittleEndianAll(ReadOnlySpan<long>)`** — same as above for `long` values.
- **`ValueStringBuilder.TrimEnd(char)`** — removes all trailing occurrences of the specified character from the written content. Enables the build-with-separator-then-strip pattern without a separate string allocation.
- **`ValueStringBuilder.AppendHex(byte)`** — appends the two-digit uppercase hexadecimal representation of a byte (e.g. `0xDE` → `"DE"`) directly into the backing buffer. Replaces per-byte `$"{b:X2}"` interpolated-string allocations in hex-dump loops.

## [0.2.0] - 2026-04-11

### Added

- **`ValueByteBuffer`** — new `ref struct` byte buffer with stack-first, `ArrayPool<byte>`-fallback growth (mirrors `ValueStringBuilder`).
  Provides `Write(byte)`, `Write(ReadOnlySpan<byte>)`, little-endian write overloads for all primitive numeric types (`WriteInt32LittleEndian`, `WriteUInt32LittleEndian`, `WriteInt64LittleEndian`, `WriteUInt64LittleEndian`, `WriteInt16LittleEndian`, `WriteUInt16LittleEndian`, `WriteSingleLittleEndian`, `WriteDoubleLittleEndian`), `WriteUnmanaged<T>`, `EnsureCapacity`, `GetWritableSpan`, `AdvanceLength`, `ToArray`, `CopyTo`, `Clear`, and `Dispose`.
- **`ValueTokenizer`** — new zero-allocation `ref struct` that scans a `ReadOnlySpan<char>` for delimiter-bounded tokens.
  Supports flat token extraction (`TryReadNext`) and nested-delimiter parsing (`TryReadNested`), configurable open/close delimiters (default `{` / `}`), `Position`, `IsAtEnd`, and `Reset`.
- **`AppendElement<T>` delegate** — companion delegate for the new `AppendJoin` overloads.
- **`ValueStringBuilder.WrittenSpan`** — new `readonly` property returning the written characters as `ReadOnlySpan<char>` without allocating a string.
- **`ValueStringBuilder.AppendJoin<T>(char, IEnumerable<T>, AppendElement<T>)`** — delegate-based join overload with a single-char separator.
- **`ValueStringBuilder.AppendJoin<T>(ReadOnlySpan<char>, IEnumerable<T>, AppendElement<T>)`** — delegate-based join overload with a span separator.
- **`ValueRingBuffer<T>.this[int]`** — readonly FIFO-order indexer (0 = oldest); throws `ArgumentOutOfRangeException` on out-of-range access.
- **`ValueRingBuffer<T>.Drain(Span<T>)`** — copies all elements to a destination span in FIFO order and resets `Count` to zero.
- **`ValueRingBuffer<T>.ToArray()`** — returns a new array of all buffered elements in FIFO order.
