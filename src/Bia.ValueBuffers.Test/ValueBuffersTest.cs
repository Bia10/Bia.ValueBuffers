namespace Bia.ValueBuffers.Test;

/// <summary>
/// Smoke tests verifying the library assembly loads and the primary types are usable.
/// </summary>
public class ValueBuffersTest
{
    [Test]
    public async Task ValueStringBuilder_BasicRoundTrip()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[32]);
            vsb.Append("hello");
            vsb.Append(' ');
            vsb.Append("world");
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("hello world");
    }

    [Test]
    public async Task ValueRingBuffer_BasicRoundTrip()
    {
        static (int, int) Run()
        {
            var rb = new ValueRingBuffer<int>(new int[4]);
            rb.Write(1);
            rb.Write(2);
            return (rb.Read(), rb.Read());
        }

        var (a, b) = Run();
        await Assert.That(a).IsEqualTo(1);
        await Assert.That(b).IsEqualTo(2);
    }
}
