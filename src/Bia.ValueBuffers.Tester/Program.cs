using Bia.ValueBuffers;

Console.WriteLine($"Bia.ValueBuffers version: {typeof(ValueBuffers).Assembly.GetName().Version}");

Span<char> buf = stackalloc char[64];
var sb = new ValueStringBuilder(buf);
sb.Append("Hello, World!");
Console.WriteLine(sb.ToString());

Span<int> ring = stackalloc int[4];
var rb = new ValueRingBuffer<int>(ring);
rb.Write(1);
rb.Write(2);
Console.WriteLine($"Read: {rb.Read()}");

Console.WriteLine("OK");
