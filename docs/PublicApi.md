# Public API Reference

## Public API Reference

```csharp
[assembly: System.Reflection.AssemblyMetadata("IsAotCompatible", "True")]
[assembly: System.Reflection.AssemblyMetadata("IsTrimmable", "True")]
[assembly: System.Reflection.AssemblyMetadata("RepositoryUrl", "https://github.com/Bia10/Bia.ValueBuffers/")]
[assembly: System.Resources.NeutralResourcesLanguage("en")]
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Bia.ValueBuffers.Benchmarks")]
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Bia.ValueBuffers.ComparisonBenchmarks")]
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Bia.ValueBuffers.DocTest")]
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Bia.ValueBuffers.Test")]
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Bia.ValueBuffers.Tester")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETCoreApp,Version=v10.0", FrameworkDisplayName=".NET 10.0")]
namespace Bia.ValueBuffers
{
    public delegate void AppendElement<T>(ref Bia.ValueBuffers.ValueStringBuilder builder, T item);
    public interface IValueStringBuilderFormatter<T>
    {
        void Append(ref Bia.ValueBuffers.ValueStringBuilder builder, T value);
    }
    public ref struct ValueByteBuffer
    {
        public ValueByteBuffer(System.Span<byte> initialBuffer) { }
        public int Capacity { get; }
        public bool IsEmpty { get; }
        public int Length { get; }
        public System.ReadOnlySpan<byte> WrittenSpan { get; }
        public void AdvanceLength(int count) { }
        public void Clear() { }
        public void CopyTo(System.Span<byte> destination) { }
        public void Dispose() { }
        public void EnsureCapacity(int capacity) { }
        public System.Span<byte> GetWritableSpan(int count) { }
        public byte[] ToArray() { }
        public void Write(System.ReadOnlySpan<byte> data) { }
        public void Write(byte value) { }
        public void WriteAsciiEncoded(System.ReadOnlySpan<char> value) { }
        public void WriteDoubleLittleEndian(double value) { }
        public void WriteEncoded(System.ReadOnlySpan<char> value, System.Text.Encoding encoding) { }
        public void WriteInt16LittleEndian(short value) { }
        public void WriteInt32LittleEndian(int value) { }
        public void WriteInt32LittleEndianAll(System.ReadOnlySpan<int> values) { }
        public void WriteInt64LittleEndian(long value) { }
        public void WriteInt64LittleEndianAll(System.ReadOnlySpan<long> values) { }
        public void WriteSingleLittleEndian(float value) { }
        public void WriteTo(System.IO.Stream stream) { }
        public void WriteUInt16LittleEndian(ushort value) { }
        public void WriteUInt32LittleEndian(uint value) { }
        public void WriteUInt64LittleEndian(ulong value) { }
        public void WriteUnmanaged<T>(in T value)
            where T :  unmanaged { }
        public void WriteUtf8<T>(T value, System.ReadOnlySpan<char> format = default, System.IFormatProvider? provider = null)
            where T : System.IUtf8SpanFormattable { }
    }
    public ref struct ValueRingBuffer<T>
    {
        public ValueRingBuffer(System.Span<T> buffer) { }
        public int Capacity { get; }
        public int Count { get; }
        public bool IsEmpty { get; }
        public bool IsFull { get; }
        public T this[int index] { get; }
        public void Clear() { }
        public void CopyTo(System.Span<T> destination) { }
        public void Drain(System.Span<T> destination) { }
        public T Peek() { }
        public T Read() { }
        public T[] ToArray() { }
        public bool TryPeek(out T value) { }
        public bool TryRead(out T value) { }
        public void Write(System.ReadOnlySpan<T> values) { }
        public void Write(T value) { }
    }
    public ref struct ValueStringBuilder
    {
        public ValueStringBuilder(System.Span<char> initialBuffer) { }
        public int Capacity { get; }
        public int Length { get; }
        public System.ReadOnlySpan<char> WrittenSpan { get; }
        public void Append([System.Runtime.CompilerServices.InterpolatedStringHandlerArgument("")] ref Bia.ValueBuffers.ValueStringBuilderHandler handler) { }
        public void Append([System.Runtime.CompilerServices.ScopedRef] System.ReadOnlySpan<char> value) { }
        public void Append(char c) { }
        public void Append(string? value) { }
        public void Append(char value, int count) { }
        public void Append(decimal value, System.ReadOnlySpan<char> format = default, System.IFormatProvider? provider = null) { }
        public void Append(double value, System.ReadOnlySpan<char> format = default, System.IFormatProvider? provider = null) { }
        public void Append(float value, System.ReadOnlySpan<char> format = default, System.IFormatProvider? provider = null) { }
        public void Append(int value, System.ReadOnlySpan<char> format = default, System.IFormatProvider? provider = null) { }
        public void Append(long value, System.ReadOnlySpan<char> format = default, System.IFormatProvider? provider = null) { }
        public void Append(uint value, System.ReadOnlySpan<char> format = default, System.IFormatProvider? provider = null) { }
        public void Append(ulong value, System.ReadOnlySpan<char> format = default, System.IFormatProvider? provider = null) { }
        public void Append<T>(T value, System.ReadOnlySpan<char> format = default, System.IFormatProvider? provider = null)
            where T : System.ISpanFormattable { }
        public void AppendEnclosedJoin<T>(System.ReadOnlySpan<char> prefix, System.ReadOnlySpan<char> separator, System.ReadOnlySpan<char> suffix, System.Collections.Generic.IEnumerable<T> values, System.ReadOnlySpan<char> format = default, System.IFormatProvider? provider = null)
            where T : System.ISpanFormattable { }
        public void AppendEnclosedJoin<T>(System.ReadOnlySpan<char> prefix, System.ReadOnlySpan<char> separator, System.ReadOnlySpan<char> suffix, System.Collections.Generic.IEnumerable<T> values, int maxItems, System.ReadOnlySpan<char> overflowSuffix)
            where T : System.ISpanFormattable { }
        public void AppendEnclosedJoin<T>(System.ReadOnlySpan<char> prefix, System.ReadOnlySpan<char> separator, System.ReadOnlySpan<char> suffix, System.ReadOnlySpan<T> values, System.ReadOnlySpan<char> format = default, System.IFormatProvider? provider = null)
            where T : System.ISpanFormattable { }
        public void AppendEnclosedJoin<T>(System.ReadOnlySpan<char> prefix, char separator, System.ReadOnlySpan<char> suffix, System.Collections.Generic.IEnumerable<T> values, System.ReadOnlySpan<char> format = default, System.IFormatProvider? provider = null)
            where T : System.ISpanFormattable { }
        public void AppendEnclosedJoin<T>(System.ReadOnlySpan<char> prefix, char separator, System.ReadOnlySpan<char> suffix, System.Collections.Generic.IEnumerable<T> values, int maxItems, System.ReadOnlySpan<char> overflowSuffix)
            where T : System.ISpanFormattable { }
        public void AppendEnclosedJoin<T>(System.ReadOnlySpan<char> prefix, char separator, System.ReadOnlySpan<char> suffix, System.ReadOnlySpan<T> values, System.ReadOnlySpan<char> format = default, System.IFormatProvider? provider = null)
            where T : System.ISpanFormattable { }
        public void AppendEnclosedJoin<T, TFormatter>(System.ReadOnlySpan<char> prefix, System.ReadOnlySpan<char> separator, System.ReadOnlySpan<char> suffix, System.Collections.Generic.IEnumerable<T> values, TFormatter formatter)
            where TFormatter :  struct, Bia.ValueBuffers.IValueStringBuilderFormatter<T> { }
        public void AppendEnclosedJoin<T, TFormatter>(System.ReadOnlySpan<char> prefix, System.ReadOnlySpan<char> separator, System.ReadOnlySpan<char> suffix, System.ReadOnlySpan<T> values, TFormatter formatter)
            where TFormatter :  struct, Bia.ValueBuffers.IValueStringBuilderFormatter<T> { }
        public void AppendEnclosedJoin<T, TFormatter>(System.ReadOnlySpan<char> prefix, System.ReadOnlySpan<char> separator, System.ReadOnlySpan<char> suffix, System.Collections.Generic.IEnumerable<T> values, TFormatter formatter, int maxItems, System.ReadOnlySpan<char> overflowSuffix)
            where TFormatter :  struct, Bia.ValueBuffers.IValueStringBuilderFormatter<T> { }
        public void AppendEnclosedJoin<T, TFormatter>(System.ReadOnlySpan<char> prefix, char separator, System.ReadOnlySpan<char> suffix, System.Collections.Generic.IEnumerable<T> values, TFormatter formatter, int maxItems, System.ReadOnlySpan<char> overflowSuffix)
            where TFormatter :  struct, Bia.ValueBuffers.IValueStringBuilderFormatter<T> { }
        public void AppendHex(System.ReadOnlySpan<byte> bytes) { }
        public void AppendHex(byte value) { }
        public void AppendHex(uint value) { }
        public void AppendHex(ulong value) { }
        public void AppendHex(ushort value) { }
        public void AppendHex(System.ReadOnlySpan<byte> bytes, System.ReadOnlySpan<char> separator) { }
        public void AppendHex(byte value, System.ReadOnlySpan<char> prefix) { }
        public void AppendHex(uint value, System.ReadOnlySpan<char> prefix) { }
        public void AppendHex(uint value, int minWidth) { }
        public void AppendHex(ulong value, System.ReadOnlySpan<char> prefix) { }
        public void AppendHex(ulong value, int minWidth) { }
        public void AppendHex(ushort value, System.ReadOnlySpan<char> prefix) { }
        public void AppendHex(System.ReadOnlySpan<byte> bytes, System.ReadOnlySpan<char> prefix, System.ReadOnlySpan<char> separator) { }
        public void AppendHex(uint value, System.ReadOnlySpan<char> prefix, int minWidth) { }
        public void AppendHex(ulong value, System.ReadOnlySpan<char> prefix, int minWidth) { }
        public void AppendJoin(System.ReadOnlySpan<char> separator, System.Collections.Generic.IEnumerable<string?> values) { }
        public void AppendJoin(System.ReadOnlySpan<char> separator, System.ReadOnlySpan<string?> values) { }
        public void AppendJoin(char separator, System.Collections.Generic.IEnumerable<string?> values) { }
        public void AppendJoin(char separator, System.ReadOnlySpan<string?> values) { }
        public void AppendJoin<T>(System.ReadOnlySpan<char> separator, System.Collections.Generic.IEnumerable<T> values, Bia.ValueBuffers.AppendElement<T> append) { }
        public void AppendJoin<T>(char separator, System.Collections.Generic.IEnumerable<T> values, Bia.ValueBuffers.AppendElement<T> append) { }
        public void AppendJoin<T>(System.ReadOnlySpan<char> separator, System.Collections.Generic.IEnumerable<T> values, System.ReadOnlySpan<char> format = default, System.IFormatProvider? provider = null)
            where T : System.ISpanFormattable { }
        public void AppendJoin<T>(System.ReadOnlySpan<char> separator, System.Collections.Generic.IEnumerable<T> values, int maxItems, Bia.ValueBuffers.AppendElement<int>? appendOverflow = null)
            where T : System.ISpanFormattable { }
        public void AppendJoin<T>(System.ReadOnlySpan<char> separator, System.Collections.Generic.IEnumerable<T> values, int maxItems, System.ReadOnlySpan<char> overflowSuffix)
            where T : System.ISpanFormattable { }
        public void AppendJoin<T>(System.ReadOnlySpan<char> separator, System.ReadOnlySpan<T> values, System.ReadOnlySpan<char> format = default, System.IFormatProvider? provider = null)
            where T : System.ISpanFormattable { }
        public void AppendJoin<T>(char separator, System.Collections.Generic.IEnumerable<T> values, System.ReadOnlySpan<char> format = default, System.IFormatProvider? provider = null)
            where T : System.ISpanFormattable { }
        public void AppendJoin<T>(char separator, System.Collections.Generic.IEnumerable<T> values, int maxItems, Bia.ValueBuffers.AppendElement<int>? appendOverflow = null)
            where T : System.ISpanFormattable { }
        public void AppendJoin<T>(char separator, System.Collections.Generic.IEnumerable<T> values, int maxItems, System.ReadOnlySpan<char> overflowSuffix)
            where T : System.ISpanFormattable { }
        public void AppendJoin<T>(char separator, System.ReadOnlySpan<T> values, System.ReadOnlySpan<char> format = default, System.IFormatProvider? provider = null)
            where T : System.ISpanFormattable { }
        public void AppendJoin<T, TFormatter>(System.ReadOnlySpan<char> separator, System.Collections.Generic.IEnumerable<T> values, TFormatter formatter)
            where TFormatter :  struct, Bia.ValueBuffers.IValueStringBuilderFormatter<T> { }
        public void AppendJoin<T, TFormatter>(System.ReadOnlySpan<char> separator, System.ReadOnlySpan<T> values, TFormatter formatter)
            where TFormatter :  struct, Bia.ValueBuffers.IValueStringBuilderFormatter<T> { }
        public void AppendJoin<T, TFormatter>(char separator, System.Collections.Generic.IEnumerable<T> values, TFormatter formatter)
            where TFormatter :  struct, Bia.ValueBuffers.IValueStringBuilderFormatter<T> { }
        public void AppendJoin<T, TFormatter>(char separator, System.ReadOnlySpan<T> values, TFormatter formatter)
            where TFormatter :  struct, Bia.ValueBuffers.IValueStringBuilderFormatter<T> { }
        public void AppendLine() { }
        public void AppendLine([System.Runtime.CompilerServices.InterpolatedStringHandlerArgument("")] ref Bia.ValueBuffers.ValueStringBuilderHandler handler) { }
        public void AppendLine([System.Runtime.CompilerServices.ScopedRef] System.ReadOnlySpan<char> value) { }
        public void AppendLine(string? value) { }
        public void AppendLine(char value, int count) { }
        public void AppendLine<T>(T value, System.ReadOnlySpan<char> format = default, System.IFormatProvider? provider = null)
            where T : System.ISpanFormattable { }
        public void AppendPadded(System.ReadOnlySpan<char> value, int width, bool leftAlign = true, char padChar =  ) { }
        public void AppendPadded(int value, int width, bool leftAlign = true, char padChar =  ) { }
        public void AppendPadded(long value, int width, bool leftAlign = true, char padChar =  ) { }
        public void AppendPadded(string? value, int width, bool leftAlign = true, char padChar =  ) { }
        public void AppendPadded<T>(T value, int width, bool leftAlign = true, char padChar =  , System.ReadOnlySpan<char> format = default, System.IFormatProvider? provider = null)
            where T : System.ISpanFormattable { }
        public System.ReadOnlySpan<char> AsSpan() { }
        public void Clear() { }
        public void Dispose() { }
        public void EnsureCapacity(int capacity) { }
        public override string ToString() { }
        public void TrimEnd(System.ReadOnlySpan<char> trimChars) { }
        public void TrimEnd(char trimChar) { }
        public void WriteEncodedTo(System.Text.Encoding encoding, ref Bia.ValueBuffers.ValueByteBuffer buffer) { }
        public void WriteTo(System.IO.TextWriter writer) { }
    }
    [System.Runtime.CompilerServices.InterpolatedStringHandler]
    public ref struct ValueStringBuilderHandler
    {
        public ValueStringBuilderHandler(int literalLength, int formattedCount, Bia.ValueBuffers.ValueStringBuilder vsb) { }
        public void AppendFormatted(System.ReadOnlySpan<char> value) { }
        public void AppendFormatted(char value) { }
        public void AppendFormatted(string? value) { }
        public void AppendFormatted(System.ReadOnlySpan<char> value, int alignment) { }
        public void AppendFormatted(char value, int alignment) { }
        public void AppendFormatted(string? value, int alignment) { }
        public void AppendFormatted<T>(T value)
            where T : System.ISpanFormattable { }
        public void AppendFormatted<T>(T value, int alignment)
            where T : System.ISpanFormattable { }
        public void AppendFormatted<T>(T value, string? format)
            where T : System.ISpanFormattable { }
        public void AppendFormatted<T>(T value, int alignment, string? format)
            where T : System.ISpanFormattable { }
        public void AppendLiteral(string s) { }
    }
    public ref struct ValueTokenizer
    {
        public ValueTokenizer(System.ReadOnlySpan<char> input, char open = {, char close = }) { }
        public bool IsAtEnd { get; }
        public int Position { get; }
        public void Reset() { }
        public bool TryReadNested(out System.ReadOnlySpan<char> token) { }
        public bool TryReadNext(out System.ReadOnlySpan<char> token) { }
    }
}
```
