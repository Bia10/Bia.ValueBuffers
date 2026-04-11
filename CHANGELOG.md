# Changelog

All notable changes to this project are documented in [GitHub Releases](https://github.com/Bia10/Bia.ValueBuffers/releases).

This project uses [MinVer](https://github.com/adamralph/minver) for semantic versioning based on git tags.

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
