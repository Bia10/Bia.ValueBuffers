using Bia.ValueBuffers;

namespace Bia.ValueBuffers.Test;

/// <summary>
/// Tests for <see cref="ValueStringBuilder"/> covering the branches not reachable
/// through the public API: <c>Append(char)</c> with buffer growth, <c>Append(string?)</c>
/// with null, and the double-Grow path that returns the first rented array.
/// </summary>
public sealed class ValueStringBuilderTests
{
    // ── Append(char) triggers Grow ────────────────────────────────────────────

    [Test]
    public async Task AppendChar_ExceedsInitialBuffer_GrowsAndPreservesContent()
    {
        // Static local avoids async state-machine capture of ref struct.
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[4]);
            vsb.Append("ABCD"); // fills the 4-char initial buffer exactly
            vsb.Append('E'); // Length(4) >= _chars.Length(4) → Grow(1) executed
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("ABCDE");
    }

    // ── Append(string?) with null ─────────────────────────────────────────────

    [Test]
    public async Task AppendString_Null_IsIgnored()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[16]);
            vsb.Append("before");
            vsb.Append((string?)null); // early-return branch
            vsb.Append("after");
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("beforeafter");
    }

    // ── Append(ReadOnlySpan<char>) with empty span ────────────────────────────

    [Test]
    public async Task AppendSpan_Empty_IsIgnored()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[8]);
            vsb.Append("hello");
            vsb.Append(ReadOnlySpan<char>.Empty); // value.IsEmpty → early return
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("hello");
    }

    // ── Grow called twice — second Grow returns the first rented array ────────

    [Test]
    public async Task Grow_CalledTwice_ReturnsPreviousPoolBuffer()
    {
        // First Grow: _arrayFromPool was null → toReturn is null → no Return call.
        // Second Grow: _arrayFromPool != null → toReturn != null → Return(toReturn) executed.
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[4]);
            vsb.Append("ABCD"); // fill initial buffer
            vsb.Append('E'); // first Grow(1) → rents pool buffer (≥8 chars)
            vsb.Append("FGHIJKLMNOPQR"); // 13 chars: 5+13=18 > 8 → second Grow triggers Return of first rental
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("ABCDEFGHIJKLMNOPQR");
    }

    // ── AsSpan ────────────────────────────────────────────────────────────────

    [Test]
    public async Task AsSpan_ReturnsCurrentContentWithoutAllocating()
    {
        static bool Check()
        {
            var vsb = new ValueStringBuilder(new char[16]);
            vsb.Append("hello");
            ReadOnlySpan<char> span = vsb.AsSpan();
            bool result = span.SequenceEqual("hello".AsSpan());
            vsb.Dispose();
            return result;
        }

        await Assert.That(Check()).IsTrue();
    }

    // ── Clear ─────────────────────────────────────────────────────────────────

    [Test]
    public async Task Clear_ResetsLengthAndAllowsReuse()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[16]);
            vsb.Append("first");
            vsb.Clear(); // reset — does not dispose pool buffer
            vsb.Append("second");
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("second");
    }

    // ── Capacity ──────────────────────────────────────────────────────────────

    [Test]
    public async Task Capacity_ReflectsInitialBufferSize()
    {
        static int GetCapacity()
        {
            var vsb = new ValueStringBuilder(new char[32]);
            int cap = vsb.Capacity;
            vsb.Dispose();
            return cap;
        }

        // Capacity equals the initial buffer length before any growth.
        await Assert.That(GetCapacity()).IsEqualTo(32);
    }

    // ── AppendLine ────────────────────────────────────────────────────────────

    [Test]
    public async Task AppendLine_NoArg_AppendsNewline()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[16]);
            vsb.Append("hello");
            vsb.AppendLine();
            vsb.Append("world");
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("hello" + Environment.NewLine + "world");
    }

    [Test]
    public async Task AppendLine_String_AppendsValueThenNewline()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[32]);
            vsb.AppendLine("first");
            vsb.AppendLine("second");
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("first" + Environment.NewLine + "second" + Environment.NewLine);
    }

    [Test]
    public async Task AppendLine_NullString_AppendsOnlyNewline()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[16]);
            vsb.AppendLine((string?)null);
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo(Environment.NewLine);
    }

    [Test]
    public async Task AppendLine_Span_AppendsValueThenNewline()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[32]);
            vsb.AppendLine("hello".AsSpan());
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("hello" + Environment.NewLine);
    }

    // ── WriteTo ───────────────────────────────────────────────────────────────

    [Test]
    public async Task WriteTo_WritesContentToTextWriter_WithoutDisposing()
    {
        static string Write()
        {
            var vsb = new ValueStringBuilder(new char[32]);
            vsb.Append("hello world");
            using var sw = new StringWriter();
            vsb.WriteTo(sw);
            vsb.Dispose();
            return sw.ToString();
        }

        await Assert.That(Write()).IsEqualTo("hello world");
    }

    // ── Append<T> (ISpanFormattable) ──────────────────────────────────────────

    [Test]
    public async Task AppendSpanFormattable_Guid_FormatsWithoutAllocation()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[64]);
            var guid = new Guid("12345678-1234-1234-1234-123456789abc");
            vsb.Append(guid);
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo(new Guid("12345678-1234-1234-1234-123456789abc").ToString());
    }

    [Test]
    public async Task AppendSpanFormattable_RequiresGrow_SucceedsAfterGrow()
    {
        // Force the slow path by using a tiny initial buffer and appending a Guid (36 chars).
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[4]);
            var guid = new Guid("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");
            vsb.Append(guid);
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo(new Guid("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee").ToString());
    }

    // ── AppendJoin ────────────────────────────────────────────────────────────

    [Test]
    public async Task AppendJoin_CharSeparator_IEnumerable_JoinsCorrectly()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[32]);
            vsb.AppendJoin(',', new[] { "a", "b", "c" });
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("a,b,c");
    }

    [Test]
    public async Task AppendJoin_SpanSeparator_IEnumerable_JoinsCorrectly()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[32]);
            vsb.AppendJoin(" | ".AsSpan(), new[] { "Foo", "Bar", "Baz" });
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("Foo | Bar | Baz");
    }

    [Test]
    public async Task AppendJoin_CharSeparator_Span_JoinsCorrectly()
    {
        // Use a local static with an explicit array; collection-expression spans cannot
        // be passed to ref struct methods from inside async state machines.
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[32]);
            string?[] arr = ["x", "y", "z"];
            vsb.AppendJoin('-', (ReadOnlySpan<string?>)arr);
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("x-y-z");
    }

    [Test]
    public async Task AppendJoin_NullElement_TreatedAsEmptyString()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[32]);
            vsb.AppendJoin(',', new string?[] { "a", null, "c" });
            return vsb.ToString();
        }

        // Null is treated as empty string — separator is still emitted, matching string.Join.
        await Assert.That(Build()).IsEqualTo("a,,c");
    }
}
