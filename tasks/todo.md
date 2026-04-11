# Current Task

- [x] Finalize the 0.5.0 versus 0.6.0 split in the upstream improvements note.
- [x] Implement the 0.5.0 encoding bridge on the library surface.
- [x] Add tests and README/doc updates for the new API.
- [x] Run formatting and targeted validation, then capture the result.

# Release Split

- [x] 0.5.0: ship the encoded-bytes bridge as one cohesive improvement.
- [x] 0.5.0: update consumer-facing docs/examples for the bridge.
- [x] 0.6.0: follow with non-span `ISpanFormattable` joins, bulk hex span helpers, and UTF-8-first byte-buffer formatting.

# Result

- Implemented `ValueByteBuffer.WriteEncoded(ReadOnlySpan<char>, Encoding)`.
- Implemented `ValueStringBuilder.WriteEncodedTo(Encoding, ref ValueByteBuffer)`.
- Added tests for UTF-8, non-UTF8, empty-input, and null-encoding cases.
- Updated the upstream planning note, README examples, changelog, and public API reference.