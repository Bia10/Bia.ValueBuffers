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
[assembly: System.Runtime.Versioning.TargetFramework(".NETCoreApp,Version=v10.0", FrameworkDisplayName=".NET 10.0")]
namespace Bia.ValueBuffers
{
    public static class ValueBuffers
    {
        public static void Empty() { }
    }
    public ref struct ValueRingBuffer<T>
    {
        public ValueRingBuffer(System.Span<T> buffer) { }
        public int Capacity { get; }
        public int Count { get; }
        public bool IsEmpty { get; }
        public bool IsFull { get; }
        public void Clear() { }
        public void CopyTo(System.Span<T> destination) { }
        public T Peek() { }
        public T Read() { }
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
        public void Append(System.ReadOnlySpan<char> value) { }
        public void Append(char c) { }
        public void Append(string? value) { }
        public void Append(decimal value, System.ReadOnlySpan<char> format = default, System.IFormatProvider? provider = null) { }
        public void Append(double value, System.ReadOnlySpan<char> format = default, System.IFormatProvider? provider = null) { }
        public void Append(float value, System.ReadOnlySpan<char> format = default, System.IFormatProvider? provider = null) { }
        public void Append(int value, System.ReadOnlySpan<char> format = default, System.IFormatProvider? provider = null) { }
        public void Append(long value, System.ReadOnlySpan<char> format = default, System.IFormatProvider? provider = null) { }
        public void Append(uint value, System.ReadOnlySpan<char> format = default, System.IFormatProvider? provider = null) { }
        public void Append(ulong value, System.ReadOnlySpan<char> format = default, System.IFormatProvider? provider = null) { }
        public void Append<T>(T value, System.ReadOnlySpan<char> format = default, System.IFormatProvider? provider = null)
            where T : System.ISpanFormattable { }
        public void AppendJoin(System.ReadOnlySpan<char> separator, System.Collections.Generic.IEnumerable<string?> values) { }
        public void AppendJoin(System.ReadOnlySpan<char> separator, System.ReadOnlySpan<string?> values) { }
        public void AppendJoin(char separator, System.Collections.Generic.IEnumerable<string?> values) { }
        public void AppendJoin(char separator, System.ReadOnlySpan<string?> values) { }
        public void AppendLine() { }
        public void AppendLine(System.ReadOnlySpan<char> value) { }
        public void AppendLine(string? value) { }
        public System.ReadOnlySpan<char> AsSpan() { }
        public void Clear() { }
        public void Dispose() { }
        public void EnsureCapacity(int capacity) { }
        public override string ToString() { }
        public void WriteTo(System.IO.TextWriter writer) { }
    }
}
```
