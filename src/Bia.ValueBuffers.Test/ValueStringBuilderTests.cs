using System.IO;
using System.Text;
using Bia.ValueBuffers;

namespace Bia.ValueBuffers.Test;

/// <summary>
/// Tests for <see cref="ValueStringBuilder"/> covering the public surface and all
/// branches: buffer growth, null/empty guards, numeric formatting overloads,
/// AppendJoin variants, EnsureCapacity, and the ISpanFormattable slow-grow path.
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

    // ── EnsureCapacity ────────────────────────────────────────────────────────

    [Test]
    public async Task EnsureCapacity_BelowCurrentCapacity_NoGrow()
    {
        static int Run()
        {
            var vsb = new ValueStringBuilder(new char[64]);
            vsb.EnsureCapacity(32); // less than 64 → no grow
            int cap = vsb.Capacity;
            vsb.Dispose();
            return cap;
        }

        await Assert.That(Run()).IsEqualTo(64);
    }

    [Test]
    public async Task EnsureCapacity_AboveCurrentCapacity_GrowsBuffer()
    {
        static int Run()
        {
            var vsb = new ValueStringBuilder(new char[4]);
            vsb.EnsureCapacity(128); // forces a grow
            int cap = vsb.Capacity;
            vsb.Dispose();
            return cap;
        }

        await Assert.That(Run()).IsGreaterThanOrEqualTo(128);
    }

    [Test]
    public async Task EnsureCapacity_Negative_ThrowsArgumentOutOfRangeException()
    {
        static void Run()
        {
            var vsb = new ValueStringBuilder(new char[16]);
            vsb.EnsureCapacity(-1);
        }

        await Assert.That(Run).ThrowsExactly<ArgumentOutOfRangeException>();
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

    [Test]
    public async Task AppendLine_SpanFormattable_AppendsFormattedValueThenNewline()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[32]);
            vsb.AppendLine(255, "X4", System.Globalization.CultureInfo.InvariantCulture);
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("00FF" + Environment.NewLine);
    }

    [Test]
    public async Task AppendScopedSpan_FromRefHelper_AppendsCopiedText()
    {
        static string Build()
        {
            Span<char> initialBuffer = stackalloc char[16];
            var vsb = new ValueStringBuilder(initialBuffer);

            Span<char> prefix = stackalloc char[6];
            "prefix".AsSpan().CopyTo(prefix);

            AppendPrefix(ref vsb, prefix);
            return vsb.ToString();
        }

        static void AppendPrefix(ref ValueStringBuilder vsb, scoped ReadOnlySpan<char> prefix)
        {
            vsb.Append(prefix);
        }

        await Assert.That(Build()).IsEqualTo("prefix");
    }

    [Test]
    public async Task AppendLineScopedSpan_FromRefHelper_GrowsAndAppendsCopiedText()
    {
        static string Build()
        {
            Span<char> initialBuffer = stackalloc char[2];
            var vsb = new ValueStringBuilder(initialBuffer);

            Span<char> prefix = stackalloc char[5];
            "hello".AsSpan().CopyTo(prefix);

            AppendLinePrefix(ref vsb, prefix);
            return vsb.ToString();
        }

        static void AppendLinePrefix(ref ValueStringBuilder vsb, scoped ReadOnlySpan<char> prefix)
        {
            vsb.AppendLine(prefix);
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

    [Test]
    public async Task WriteEncodedTo_EncodesWrittenSpanIntoByteBuffer()
    {
        static byte[] Write()
        {
            var vsb = new ValueStringBuilder(new char[8]);
            vsb.Append("Hello caf\u00E9");

            var buffer = new ValueByteBuffer(new byte[4]);
            vsb.WriteEncodedTo(Encoding.UTF8, ref buffer);

            byte[] result = buffer.ToArray();
            vsb.Dispose();
            buffer.Dispose();
            return result;
        }

        await Assert.That(Write()).IsEquivalentTo(Encoding.UTF8.GetBytes("Hello caf\u00E9"));
    }

    [Test]
    public async Task WriteEncodedTo_NonUtf8Encoding_AppendsToExistingBuffer()
    {
        static byte[] Write()
        {
            var vsb = new ValueStringBuilder(new char[8]);
            vsb.Append("Caf\u00E9");

            var buffer = new ValueByteBuffer(new byte[4]);
            buffer.Write((byte)0x01);
            vsb.WriteEncodedTo(Encoding.Latin1, ref buffer);

            byte[] result = buffer.ToArray();
            vsb.Dispose();
            buffer.Dispose();
            return result;
        }

        await Assert.That(Write()).IsEquivalentTo(new byte[] { 0x01, (byte)'C', (byte)'a', (byte)'f', 0xE9 });
    }

    [Test]
    public async Task WriteEncodedTo_EmptyBuilder_IsNoOp()
    {
        static int Write()
        {
            var vsb = new ValueStringBuilder(new char[8]);
            var buffer = new ValueByteBuffer(new byte[8]);

            vsb.WriteEncodedTo(Encoding.UTF8, ref buffer);

            int length = buffer.Length;
            vsb.Dispose();
            buffer.Dispose();
            return length;
        }

        await Assert.That(Write()).IsEqualTo(0);
    }

    [Test]
    public async Task WriteEncodedTo_NullEncoding_ThrowsArgumentNullException()
    {
        static void Write()
        {
            var vsb = new ValueStringBuilder(new char[8]);
            var buffer = new ValueByteBuffer(new byte[8]);
            vsb.Append("abc");
            vsb.WriteEncodedTo(null!, ref buffer);
        }

        await Assert.That(Write).ThrowsExactly<ArgumentNullException>();
    }

    // ── AppendPadded ─────────────────────────────────────────────────────────

    [Test]
    public async Task AppendPadded_Span_LeftAlign_AppendsTrailingPadding()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[16]);
            vsb.AppendPadded("id".AsSpan(), 5, leftAlign: true, padChar: '.');
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("id...");
    }

    [Test]
    public async Task AppendPadded_SpanFormattable_RightAlign_InsertsLeadingPadding()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[16]);
            vsb.Append('[');
            vsb.AppendPadded(42, 5, leftAlign: false, padChar: '0');
            vsb.Append(']');
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("[00042]");
    }

    [Test]
    public async Task AppendPadded_NullString_TreatedAsEmptyText()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[16]);
            vsb.AppendPadded((string?)null, 3, leftAlign: false, padChar: '_');
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("___");
    }

    [Test]
    public async Task AppendPadded_NegativeWidth_ThrowsArgumentOutOfRangeException()
    {
        static void Build()
        {
            var vsb = new ValueStringBuilder(new char[16]);
            vsb.AppendPadded("x".AsSpan(), -1);
        }

        await Assert.That(Build).ThrowsExactly<ArgumentOutOfRangeException>();
    }

    // ── Append numeric types ──────────────────────────────────────────────────

    [Test]
    public async Task AppendInt_FormatsCorrectly()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[32]);
            vsb.Append(-42);
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("-42");
    }

    [Test]
    public async Task AppendInt_WithFormat_FormatsCorrectly()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[32]);
            vsb.Append(255, "X");
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("FF");
    }

    [Test]
    public async Task AppendUInt_FormatsCorrectly()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[32]);
            vsb.Append(4294967295u);
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("4294967295");
    }

    [Test]
    public async Task AppendLong_FormatsCorrectly()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[32]);
            vsb.Append(-9000000000L);
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("-9000000000");
    }

    [Test]
    public async Task AppendULong_FormatsCorrectly()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[32]);
            vsb.Append(18446744073709551615uL);
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("18446744073709551615");
    }

    [Test]
    public async Task AppendFloat_FormatsCorrectly()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[32]);
            // Pass InvariantCulture so the test is locale-independent.
            vsb.Append(3.14f, provider: System.Globalization.CultureInfo.InvariantCulture);
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("3.14");
    }

    [Test]
    public async Task AppendDouble_FormatsCorrectly()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[32]);
            vsb.Append(2.718281828d, provider: System.Globalization.CultureInfo.InvariantCulture);
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("2.718281828");
    }

    [Test]
    public async Task AppendDecimal_FormatsCorrectly()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[32]);
            vsb.Append(123.456m, provider: System.Globalization.CultureInfo.InvariantCulture);
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("123.456");
    }

    // ── Append numeric types — buffer overflow (triggers Grow) ───────────────

    [Test]
    public async Task AppendInt_ExceedsBuffer_GrowsAndFormatsCorrectly()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[4]);
            vsb.Append("ABCD"); // fill initial buffer; next Append must grow
            vsb.Append(-9999);
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("ABCD-9999");
    }

    [Test]
    public async Task AppendLong_ExceedsBuffer_GrowsAndFormatsCorrectly()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[4]);
            vsb.Append("ABCD");
            vsb.Append(long.MinValue);
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("ABCD" + long.MinValue.ToString());
    }

    // ── Append numeric types — custom format exceeding MaxChars ─────────────────
    // When TryFormat fails because the formatted output exceeds the pre-grown
    // MaxChars budget, the overload must fall back to AppendSpanFormattableSlow.

    [Test]
    public async Task AppendInt_CustomFormatExceedsMaxChars_FallsBackAndFormatsCorrectly()
    {
        // "N0" on int.MinValue → "-2,147,483,648" (14 chars) > MaxChars (11).
        // Buffer is pre-filled so Grow fires and leaves exactly MaxChars free slots.
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[4]);
            vsb.Append("ABCD");
            vsb.Append(int.MinValue, "N0", System.Globalization.CultureInfo.InvariantCulture);
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("ABCD-2,147,483,648");
    }

    [Test]
    public async Task AppendUint_CustomFormatExceedsMaxChars_FallsBackAndFormatsCorrectly()
    {
        // "N0" on uint.MaxValue → "4,294,967,295" (13 chars) > MaxChars (10).
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[4]);
            vsb.Append("ABCD");
            vsb.Append(uint.MaxValue, "N0", System.Globalization.CultureInfo.InvariantCulture);
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("ABCD4,294,967,295");
    }

    [Test]
    public async Task AppendLong_CustomFormatExceedsMaxChars_FallsBackAndFormatsCorrectly()
    {
        // "N0" on long.MinValue → "-9,223,372,036,854,775,808" (26 chars) > MaxChars (20).
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[4]);
            vsb.Append("ABCD");
            vsb.Append(long.MinValue, "N0", System.Globalization.CultureInfo.InvariantCulture);
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("ABCD-9,223,372,036,854,775,808");
    }

    [Test]
    public async Task AppendUlong_CustomFormatExceedsMaxChars_FallsBackAndFormatsCorrectly()
    {
        // "N0" on ulong.MaxValue → "18,446,744,073,709,551,615" (26 chars) > MaxChars (20).
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[4]);
            vsb.Append("ABCD");
            vsb.Append(ulong.MaxValue, "N0", System.Globalization.CultureInfo.InvariantCulture);
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("ABCD18,446,744,073,709,551,615");
    }

    [Test]
    public async Task AppendFloat_CustomFormatExceedsMaxChars_FallsBackAndFormatsCorrectly()
    {
        // "F20" on a float → 23 chars > MaxChars (16).
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[4]);
            vsb.Append("ABCD");
            vsb.Append(3.14159f, "F20", System.Globalization.CultureInfo.InvariantCulture);
            return vsb.ToString();
        }

        await Assert
            .That(Build())
            .IsEqualTo("ABCD" + (3.14159f).ToString("F20", System.Globalization.CultureInfo.InvariantCulture));
    }

    [Test]
    public async Task AppendDouble_CustomFormatExceedsMaxChars_FallsBackAndFormatsCorrectly()
    {
        // "F40" on a double → 42 chars > MaxChars (32).
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[4]);
            vsb.Append("ABCD");
            vsb.Append(3.141592653589793, "F40", System.Globalization.CultureInfo.InvariantCulture);
            return vsb.ToString();
        }

        await Assert
            .That(Build())
            .IsEqualTo("ABCD" + (3.141592653589793).ToString("F40", System.Globalization.CultureInfo.InvariantCulture));
    }

    [Test]
    public async Task AppendDecimal_CustomFormatExceedsMaxChars_FallsBackAndFormatsCorrectly()
    {
        // "F40" on decimal.MaxValue → well over 32 chars > MaxChars (32).
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[4]);
            vsb.Append("ABCD");
            vsb.Append(123.456m, "F40", System.Globalization.CultureInfo.InvariantCulture);
            return vsb.ToString();
        }

        await Assert
            .That(Build())
            .IsEqualTo("ABCD" + (123.456m).ToString("F40", System.Globalization.CultureInfo.InvariantCulture));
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
            IEnumerable<string?> values = Yield("a", "b", "c");
            vsb.AppendJoin(',', values);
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
            IEnumerable<string?> values = Yield("Foo", "Bar", "Baz");
            vsb.AppendJoin(" | ".AsSpan(), values);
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
    public async Task AppendJoin_SpanSeparator_Span_JoinsCorrectly()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[32]);
            string?[] arr = ["one", "two", "three"];
            vsb.AppendJoin(", ".AsSpan(), (ReadOnlySpan<string?>)arr);
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("one, two, three");
    }

    [Test]
    public async Task AppendJoin_SpanSeparator_SpanFormattableSpan_FormatsEachElement()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[32]);
            int[] values = [10, 20, 30];
            vsb.AppendJoin(
                ", ".AsSpan(),
                (ReadOnlySpan<int>)values,
                "X4",
                System.Globalization.CultureInfo.InvariantCulture
            );
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("000A, 0014, 001E");
    }

    [Test]
    public async Task AppendJoin_CharSeparator_SpanFormattableSpan_FormatsEachElement()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[32]);
            int[] values = [10, 20, 30];
            vsb.AppendJoin('|', (ReadOnlySpan<int>)values, "D2", System.Globalization.CultureInfo.InvariantCulture);
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("10|20|30");
    }

    [Test]
    public async Task AppendJoin_SpanSeparator_SpanFormattableSpan_EmptySequence_ProducesEmptyString()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[16]);
            vsb.AppendJoin(", ".AsSpan(), ReadOnlySpan<int>.Empty);
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task AppendJoin_SpanSeparator_SpanFormattableEnumerable_FormatsEachElement()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[32]);
            IEnumerable<int> values = Yield(10, 20, 30);
            vsb.AppendJoin(", ".AsSpan(), values, "X4", System.Globalization.CultureInfo.InvariantCulture);
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("000A, 0014, 001E");
    }

    [Test]
    public async Task AppendJoin_CharSeparator_SpanFormattableEnumerable_FormatsEachElement()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[32]);
            IEnumerable<int> values = Yield(10, 20, 30);
            vsb.AppendJoin('|', values, "D2", System.Globalization.CultureInfo.InvariantCulture);
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("10|20|30");
    }

    [Test]
    public async Task AppendJoin_SpanSeparator_SpanFormattableEnumerable_EmptySequence_ProducesEmptyString()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[16]);
            vsb.AppendJoin(
                ", ".AsSpan(),
                Array.Empty<int>(),
                provider: System.Globalization.CultureInfo.InvariantCulture
            );
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task AppendJoin_NullElement_TreatedAsEmptyString()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[32]);
            IEnumerable<string?> values = Yield("a", null, "c");
            vsb.AppendJoin(',', values);
            return vsb.ToString();
        }

        // Null is treated as empty string — separator is still emitted, matching string.Join.
        await Assert.That(Build()).IsEqualTo("a,,c");
    }

    [Test]
    public async Task AppendJoin_SpanSeparator_NullElement_TreatedAsEmptyString()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[32]);
            string?[] arr = ["a", null, "c"];
            vsb.AppendJoin(":".AsSpan(), (ReadOnlySpan<string?>)arr);
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("a::c");
    }

    // ── WrittenSpan ───────────────────────────────────────────────────────────

    [Test]
    public async Task WrittenSpan_ReturnsCorrectSliceWithoutToString()
    {
        static bool Run()
        {
            var vsb = new ValueStringBuilder(new char[16]);
            vsb.Append("hello");
            return vsb.WrittenSpan.SequenceEqual("hello".AsSpan());
        }

        await Assert.That(Run()).IsTrue();
    }

    [Test]
    public async Task WrittenSpan_WhenEmpty_ReturnsEmptySpan()
    {
        static bool Run()
        {
            var vsb = new ValueStringBuilder(new char[16]);
            return vsb.WrittenSpan.IsEmpty;
        }

        await Assert.That(Run()).IsTrue();
    }

    [Test]
    public async Task AppendJoinFormatter_CharSeparator_Span_JoinsUsingCustomFormatter()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[32]);
            int[] values = [1, 2, 3];
            vsb.AppendJoin('|', (ReadOnlySpan<int>)values, new OffsetIntFormatter(10));
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("11|12|13");
    }

    [Test]
    public async Task AppendJoinFormatter_SpanSeparator_Span_JoinsUsingCustomFormatter()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[64]);
            uint[] values = [0xAu, 0x10u, 0xFFu];
            vsb.AppendJoin(", ".AsSpan(), (ReadOnlySpan<uint>)values, new HexUInt32Formatter());
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("0x0000000A, 0x00000010, 0x000000FF");
    }

    [Test]
    public async Task AppendJoinFormatter_CharSeparator_IEnumerable_JoinsUsingCustomFormatter()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[32]);
            IEnumerable<string> values = Yield("a", "b");
            vsb.AppendJoin(';', values, new WrappedStringFormatter());
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("<a>;<b>");
    }

    [Test]
    public async Task AppendJoinFormatter_SpanSeparator_IEnumerable_JoinsUsingStatefulFormatter()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[32]);
            IEnumerable<int> values = Yield(1, 2, 3);
            vsb.AppendJoin(" / ".AsSpan(), values, new OffsetIntFormatter(100));
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("101 / 102 / 103");
    }

    [Test]
    public async Task AppendEnclosedJoin_SpanFormattableSpan_AddsPrefixAndSuffix()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[32]);
            int[] values = [1, 2, 3];
            vsb.AppendEnclosedJoin("[".AsSpan(), ", ".AsSpan(), "]".AsSpan(), (ReadOnlySpan<int>)values, "D2");
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("[01, 02, 03]");
    }

    [Test]
    public async Task AppendEnclosedJoin_CharSeparator_SpanFormattableSpan_AddsPrefixAndSuffix()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[32]);
            int[] values = [1, 2, 3];
            vsb.AppendEnclosedJoin("[".AsSpan(), '|', "]".AsSpan(), (ReadOnlySpan<int>)values, "D2");
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("[01|02|03]");
    }

    [Test]
    public async Task AppendEnclosedJoin_SpanFormattableSpan_EmptySequence_StillWritesEnclosure()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[8]);
            vsb.AppendEnclosedJoin("[".AsSpan(), ", ".AsSpan(), "]".AsSpan(), ReadOnlySpan<int>.Empty);
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("[]");
    }

    [Test]
    public async Task AppendEnclosedJoin_SpanFormattableEnumerable_AddsPrefixAndSuffix()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[32]);
            IEnumerable<int> values = Yield(1, 2, 3);
            vsb.AppendEnclosedJoin(
                "[".AsSpan(),
                ", ".AsSpan(),
                "]".AsSpan(),
                values,
                "D2",
                System.Globalization.CultureInfo.InvariantCulture
            );
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("[01, 02, 03]");
    }

    [Test]
    public async Task AppendEnclosedJoin_CharSeparator_SpanFormattableEnumerable_AddsPrefixAndSuffix()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[32]);
            IEnumerable<int> values = Yield(1, 2, 3);
            vsb.AppendEnclosedJoin(
                "[".AsSpan(),
                '|',
                "]".AsSpan(),
                values,
                "D2",
                System.Globalization.CultureInfo.InvariantCulture
            );
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("[01|02|03]");
    }

    [Test]
    public async Task AppendEnclosedJoin_SpanFormattableEnumerable_EmptySequence_StillWritesEnclosure()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[8]);
            vsb.AppendEnclosedJoin("[".AsSpan(), ", ".AsSpan(), "]".AsSpan(), Array.Empty<int>());
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("[]");
    }

    [Test]
    public async Task AppendEnclosedJoinFormatter_Span_UsesCustomFormatter()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[64]);
            uint[] values = [0xABCDu, 0x10u];
            vsb.AppendEnclosedJoin(
                "[".AsSpan(),
                ", ".AsSpan(),
                "]".AsSpan(),
                (ReadOnlySpan<uint>)values,
                new HexUInt32Formatter()
            );
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("[0x0000ABCD, 0x00000010]");
    }

    [Test]
    public async Task AppendEnclosedJoinFormatter_IEnumerable_UsesCustomFormatter()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[32]);
            IEnumerable<int> values = Yield(1, 2);
            vsb.AppendEnclosedJoin("(".AsSpan(), " | ".AsSpan(), ")".AsSpan(), values, new OffsetIntFormatter(-1));
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("(0 | 1)");
    }

    [Test]
    public async Task AppendEnclosedJoin_MaxItems_SpanSeparator_ExactLimit()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[64]);
            vsb.AppendEnclosedJoin(
                "[".AsSpan(),
                ", ".AsSpan(),
                "]".AsSpan(),
                Yield(1, 2, 3),
                maxItems: 3,
                " more".AsSpan()
            );
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("[1, 2, 3]");
    }

    [Test]
    public async Task AppendEnclosedJoin_MaxItems_SpanSeparator_OverflowWithSuffix()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[64]);
            vsb.AppendEnclosedJoin(
                "[".AsSpan(),
                ", ".AsSpan(),
                "]".AsSpan(),
                Yield(1, 2, 3, 4, 5),
                maxItems: 3,
                " more".AsSpan()
            );
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("[1, 2, 3, +2 more]");
    }

    [Test]
    public async Task AppendEnclosedJoin_MaxItems_SpanSeparator_EmptySuffix_JustCount()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[64]);
            vsb.AppendEnclosedJoin(
                "[".AsSpan(),
                ", ".AsSpan(),
                "]".AsSpan(),
                Yield(1, 2, 3, 4),
                maxItems: 2,
                ReadOnlySpan<char>.Empty
            );
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("[1, 2, +2]");
    }

    [Test]
    public async Task AppendEnclosedJoin_MaxItems_CharSeparator_ExactLimit()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[64]);
            vsb.AppendEnclosedJoin("[".AsSpan(), '|', "]".AsSpan(), Yield(1, 2, 3), maxItems: 3, " more".AsSpan());
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("[1|2|3]");
    }

    [Test]
    public async Task AppendEnclosedJoin_MaxItems_CharSeparator_OverflowWithSuffix()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[64]);
            vsb.AppendEnclosedJoin("[".AsSpan(), '|', "]".AsSpan(), Yield(1, 2, 3, 4), maxItems: 2, " more".AsSpan());
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("[1|2|+2 more]");
    }

    [Test]
    public async Task AppendEnclosedJoinFormatter_MaxItems_SpanSeparator_UsesCustomFormatter()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[64]);
            vsb.AppendEnclosedJoin(
                "(".AsSpan(),
                " | ".AsSpan(),
                ")".AsSpan(),
                Yield(1, 2, 3, 4),
                new OffsetIntFormatter(10),
                maxItems: 2,
                " more".AsSpan()
            );
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("(11 | 12 | +2 more)");
    }

    [Test]
    public async Task AppendEnclosedJoinFormatter_MaxItems_CharSeparator_UsesCustomFormatter()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[64]);
            vsb.AppendEnclosedJoin(
                "(".AsSpan(),
                '|',
                ")".AsSpan(),
                Yield(1, 2, 3),
                new OffsetIntFormatter(-1),
                maxItems: 2,
                " more".AsSpan()
            );
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("(0|1|+1 more)");
    }

    [Test]
    public async Task AppendEnclosedJoin_MaxItems_EmptySequence_StillWritesEnclosure()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[32]);
            vsb.AppendEnclosedJoin(
                "[".AsSpan(),
                ", ".AsSpan(),
                "]".AsSpan(),
                Array.Empty<int>(),
                maxItems: 3,
                " more".AsSpan()
            );
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("[]");
    }

    [Test]
    public async Task AppendEnclosedJoin_MaxItems_Zero_Throws()
    {
        static void Act()
        {
            var vsb = new ValueStringBuilder(new char[16]);
            vsb.AppendEnclosedJoin(
                "[".AsSpan(),
                ", ".AsSpan(),
                "]".AsSpan(),
                Yield(1, 2, 3),
                maxItems: 0,
                " more".AsSpan()
            );
        }

        await Assert.That(Act).Throws<ArgumentOutOfRangeException>();
    }

    [Test]
    public async Task AppendEnclosedJoin_MaxItems_Negative_Throws()
    {
        static void Act()
        {
            var vsb = new ValueStringBuilder(new char[16]);
            vsb.AppendEnclosedJoin("[".AsSpan(), '|', "]".AsSpan(), Yield(1, 2, 3), maxItems: -1, " more".AsSpan());
        }

        await Assert.That(Act).Throws<ArgumentOutOfRangeException>();
    }

    // ── AppendJoin<T> delegate overloads ─────────────────────────────────────

    [Test]
    public async Task AppendJoinDelegate_CharSeparator_JoinsIntegers()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[32]);
            vsb.AppendJoin(',', [1, 2, 3], static (ref ValueStringBuilder b, int v) => b.Append(v));
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("1,2,3");
    }

    [Test]
    public async Task AppendJoinDelegate_SpanSeparator_JoinsStrings()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[64]);
            vsb.AppendJoin(" | ".AsSpan(), ["a", "b", "c"], static (ref ValueStringBuilder b, string v) => b.Append(v));
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("a | b | c");
    }

    [Test]
    public async Task AppendJoinDelegate_EmptySequence_ProducesEmptyString()
    {
        static string BuildChar()
        {
            var vsb = new ValueStringBuilder(new char[16]);
            vsb.AppendJoin(',', Array.Empty<int>(), static (ref ValueStringBuilder b, int v) => b.Append(v));
            return vsb.ToString();
        }

        static string BuildSpan()
        {
            var vsb = new ValueStringBuilder(new char[16]);
            vsb.AppendJoin(
                " | ".AsSpan(),
                Array.Empty<string>(),
                static (ref ValueStringBuilder b, string v) => b.Append(v)
            );
            return vsb.ToString();
        }

        await Assert.That(BuildChar()).IsEqualTo(string.Empty);
        await Assert.That(BuildSpan()).IsEqualTo(string.Empty);
    }

    // ── AppendSpanFormattableSlow — slow paths for typed Append overloads ──
    // Strategy: use a format string requiring >MaxChars output so TryFormat fails
    // even after Grow(MaxChars) has inflated the buffer (Grow ensures only MaxChars
    // headroom, not an arbitrary large format width).

    [Test]
    public async Task AppendLong_SlowPath_ForcesGrow()
    {
        // long MaxChars=20 → Grow→pool gives 32 chars; "D50" needs 50 → TryFormat fails
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[1]);
            vsb.Append(1L, "D50");
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo(1L.ToString("D50"));
    }

    [Test]
    public async Task AppendULong_SlowPath_ForcesGrow()
    {
        // ulong MaxChars=20 → pool gives 32 chars; "D50" needs 50 → TryFormat fails
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[1]);
            vsb.Append(1UL, "D50");
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo(1UL.ToString("D50"));
    }

    [Test]
    public async Task AppendFloat_SlowPath_ForcesGrow()
    {
        // float MaxChars=16 → pool gives 16 chars; "F20" needs 23 chars → TryFormat fails
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[1]);
            vsb.Append(1.0f, "F20");
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo(1.0f.ToString("F20"));
    }

    [Test]
    public async Task AppendDouble_SlowPath_ForcesGrow()
    {
        // double MaxChars=32 → pool gives 32 chars; "F50" needs 53 chars → TryFormat fails
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[1]);
            vsb.Append(1.0, "F50");
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo(1.0.ToString("F50"));
    }

    [Test]
    public async Task AppendDecimal_SlowPath_ForcesGrow()
    {
        // decimal MaxChars=32 → pool gives 32 chars; "F50" needs 53 chars → TryFormat fails
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[1]);
            vsb.Append(1m, "F50");
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo(1m.ToString("F50"));
    }

    // ── TrimEnd(char) ─────────────────────────────────────────────────────────

    [Test]
    public async Task TrimEnd_RemovesAllTrailingMatchingChars()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[16]);
            vsb.Append("hello,,,");
            vsb.TrimEnd(',');
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("hello");
    }

    [Test]
    public async Task TrimEnd_NoMatchingChar_LeavesContentUnchanged()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[16]);
            vsb.Append("hello");
            vsb.TrimEnd(',');
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("hello");
    }

    [Test]
    public async Task TrimEnd_AllCharsMatch_ProducesEmptyString()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[16]);
            vsb.Append(",,,,");
            vsb.TrimEnd(',');
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task TrimEnd_EmptyBuilder_IsNoOp()
    {
        static int Run()
        {
            var vsb = new ValueStringBuilder(new char[8]);
            vsb.TrimEnd(',');
            int len = vsb.Length;
            vsb.Dispose();
            return len;
        }

        await Assert.That(Run()).IsEqualTo(0);
    }

    [Test]
    public async Task TrimEnd_OnlyTrimsEnd_NotMiddleOrStart()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[16]);
            vsb.Append(",a,b,c,");
            vsb.TrimEnd(',');
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo(",a,b,c");
    }

    [Test]
    public async Task TrimEnd_TrimSet_RemovesAllTrailingMatches()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[16]);
            vsb.Append("value |, ");
            vsb.TrimEnd(" |,".AsSpan());
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("value");
    }

    [Test]
    public async Task TrimEnd_TrimSet_EmptySet_IsNoOp()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[16]);
            vsb.Append("hello");
            vsb.TrimEnd(ReadOnlySpan<char>.Empty);
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("hello");
    }

    // ── AppendHex(byte) ───────────────────────────────────────────────────────

    [Test]
    public async Task AppendHex_ZeroByte_ProducesTwoZeros()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[8]);
            vsb.AppendHex(0x00);
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("00");
    }

    [Test]
    public async Task AppendHex_MaxByte_ProducesFF()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[8]);
            vsb.AppendHex(0xFF);
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("FF");
    }

    [Test]
    public async Task AppendHex_0x0A_ProducesZeroA()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[8]);
            vsb.AppendHex(0x0A);
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("0A");
    }

    [Test]
    public async Task AppendHex_ByteWithPrefix_AppendsPrefix()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[8]);
            vsb.AppendHex((byte)0x0A, "0x".AsSpan());
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("0x0A");
    }

    [Test]
    public async Task AppendHex_MultipleBytes_MatchesX2Format()
    {
        static string Build()
        {
            byte[] data = [0x00, 0x0F, 0x10, 0xAB, 0xFF];
            var vsb = new ValueStringBuilder(new char[16]);
            foreach (byte b in data)
                vsb.AppendHex(b);
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("000F10ABFF");
    }

    [Test]
    public async Task AppendHex_ByteSpan_FormatsContiguousOutput()
    {
        static string Build()
        {
            byte[] data = [0x00, 0x0F, 0x10, 0xAB, 0xFF];
            var vsb = new ValueStringBuilder(new char[16]);
            vsb.AppendHex((ReadOnlySpan<byte>)data);
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("000F10ABFF");
    }

    [Test]
    public async Task AppendHex_ByteSpanWithSeparator_FormatsSeparatedOutput()
    {
        static string Build()
        {
            byte[] data = [0xDE, 0xAD, 0xBE, 0xEF];
            var vsb = new ValueStringBuilder(new char[16]);
            vsb.AppendHex((ReadOnlySpan<byte>)data, "-".AsSpan());
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("DE-AD-BE-EF");
    }

    [Test]
    public async Task AppendHex_ByteSpanWithPrefixAndSeparator_FormatsOutput()
    {
        static string Build()
        {
            byte[] data = [0xDE, 0xAD];
            var vsb = new ValueStringBuilder(new char[16]);
            vsb.AppendHex((ReadOnlySpan<byte>)data, "0x".AsSpan(), "-".AsSpan());
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("0xDE-AD");
    }

    [Test]
    public async Task AppendHex_ByteSpan_EmptySpan_IsNoOp()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[8]);
            vsb.AppendHex(ReadOnlySpan<byte>.Empty);
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task AppendHex_ByteSpanWithSeparator_ForcesGrow_OutputPreserved()
    {
        static string Build()
        {
            byte[] data = [0xDE, 0xAD];
            var vsb = new ValueStringBuilder(new char[2]);
            vsb.AppendHex((ReadOnlySpan<byte>)data, " ".AsSpan());
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("DE AD");
    }

    [Test]
    public async Task AppendHex_ForcesGrow_OutputPreserved()
    {
        static string Build()
        {
            // 1-char initial buffer, appending 2 hex chars forces Grow
            var vsb = new ValueStringBuilder(new char[1]);
            vsb.AppendHex(0xDE);
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("DE");
    }

    [Test]
    public async Task AppendHex_UShort_IsFixedWidth()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[8]);
            vsb.AppendHex((ushort)0x0A);
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("000A");
    }

    [Test]
    public async Task AppendHex_UInt_IsFixedWidth()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[16]);
            vsb.AppendHex(0xDEADBEEFu);
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("DEADBEEF");
    }

    [Test]
    public async Task AppendHex_UIntWithPrefix_AppendsPrefix()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[16]);
            vsb.AppendHex(0xDEADBEEFu, "0x".AsSpan());
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("0xDEADBEEF");
    }

    [Test]
    public async Task AppendHex_ULong_IsFixedWidth()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[32]);
            vsb.AppendHex(0x0123456789ABCDEFuL);
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("0123456789ABCDEF");
    }

    [Test]
    public async Task AppendHex_UInt_ForcesGrow_OutputPreserved()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[2]);
            vsb.AppendHex(0x12345678u);
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("12345678");
    }

    readonly struct HexUInt32Formatter : IValueStringBuilderFormatter<uint>
    {
        public void Append(ref ValueStringBuilder builder, uint value)
        {
            builder.Append("0x");
            builder.AppendHex(value);
        }
    }

    readonly struct OffsetIntFormatter : IValueStringBuilderFormatter<int>
    {
        readonly int _offset;

        public OffsetIntFormatter(int offset) => _offset = offset;

        public void Append(ref ValueStringBuilder builder, int value) => builder.Append(value + _offset);
    }

    readonly struct WrappedStringFormatter : IValueStringBuilderFormatter<string>
    {
        public void Append(ref ValueStringBuilder builder, string value)
        {
            builder.Append('<');
            builder.Append(value);
            builder.Append('>');
        }
    }

    static IEnumerable<T> Yield<T>(params T[] values)
    {
        foreach (T value in values)
            yield return value;
    }

    // ── Append(char, int) ─────────────────────────────────────────────────────

    [Test]
    public async Task AppendChar_WithCount_RepeatsCharacter()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[16]);
            vsb.Append(' ', 3);
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("   ");
    }

    [Test]
    public async Task AppendChar_WithCountZero_IsNoOp()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[16]);
            vsb.Append('X');
            vsb.Append('Y', 0);
            vsb.Append('Z');
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("XZ");
    }

    [Test]
    public async Task AppendChar_NegativeCount_Throws()
    {
        static void Act()
        {
            var vsb = new ValueStringBuilder(new char[16]);
            vsb.Append('A', -1);
        }

        await Assert.That(Act).Throws<ArgumentOutOfRangeException>();
    }

    [Test]
    public async Task AppendChar_ExceedsBuffer_GrowsCorrectly()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[4]);
            vsb.Append('=', 10);
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("==========");
    }

    // ── AppendLine(char, int) ─────────────────────────────────────────────────

    [Test]
    public async Task AppendLineChar_WithCount_AppendsCharsAndNewline()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[32]);
            vsb.AppendLine('=', 5);
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("=====" + Environment.NewLine);
    }

    [Test]
    public async Task AppendLineChar_WithCountZero_AppendsOnlyNewline()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[16]);
            vsb.AppendLine('=', 0);
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo(Environment.NewLine);
    }

    // ── Append(ref ValueStringBuilderHandler) — interpolated string ───────────

    [Test]
    public async Task AppendInterpolated_LiteralOnly_WritesText()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[16]);
            vsb.Append($"hello");
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("hello");
    }

    [Test]
    public async Task AppendInterpolated_IntHole_NoHeapString()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[32]);
            int x = 42;
            vsb.Append($"x={x}");
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("x=42");
    }

    [Test]
    public async Task AppendInterpolated_FormatSpecifier_Respected()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[32]);
            uint v = 0xFF;
            vsb.Append($"0x{v:X2}");
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("0xFF");
    }

    [Test]
    public async Task AppendLineInterpolated_AddsTrailingNewline()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[32]);
            int n = 7;
            vsb.AppendLine($"count={n}");
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("count=7" + Environment.NewLine);
    }

    [Test]
    public async Task AppendInterpolated_SpanHole_WritesSpan()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[32]);
            ReadOnlySpan<char> tag = "abc";
            vsb.Append($"[{tag}]");
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("[abc]");
    }

    [Test]
    public async Task AppendInterpolated_StringHole_Null_WritesNothing()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[32]);
            string? s = null;
            vsb.Append($"a{s}b");
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("ab");
    }

    [Test]
    public async Task AppendInterpolated_ThrowingHole_DoesNotCopyBackPartialState()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[32]);
            vsb.Append("seed");

            try
            {
                vsb.Append($"prefix {ThrowingValue()}");
            }
            catch (InvalidOperationException) { }

            return vsb.ToString();
        }

        static int ThrowingValue() => throw new InvalidOperationException("boom");

        await Assert.That(Build()).IsEqualTo("seed");
    }

    [Test]
    public async Task AppendInterpolated_StringAlignment_RightAligns()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[32]);
            string text = "id";
            vsb.Append($"[{text, 6}]");
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("[    id]");
    }

    [Test]
    public async Task AppendInterpolated_StringAlignment_LeftAligns()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[32]);
            string text = "id";
            vsb.Append($"[{text, -6}]");
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("[id    ]");
    }

    [Test]
    public async Task AppendInterpolated_SpanAlignment_RightAligns()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[32]);
            ReadOnlySpan<char> text = "id";
            vsb.Append($"<{text, 4}>");
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("<  id>");
    }

    [Test]
    public async Task AppendInterpolated_CharAlignment_RightAligns()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[32]);
            vsb.Append($"[{'X', 4}]");
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("[   X]");
    }

    [Test]
    public async Task AppendInterpolated_FormatAndAlignment_UsesHandlerPadding()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[32]);
            int value = 255;
            vsb.Append($"[{value, 6:X2}]");
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("[    FF]");
    }

    [Test]
    public async Task AppendInterpolated_NullStringAlignment_TreatedAsEmptyText()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[32]);
            string? text = null;
            vsb.Append($"[{text, 3}]");
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("[   ]");
    }

    [Test]
    public async Task AppendInterpolated_AlignmentNarrowerThanContent_LeavesValueUnchanged()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[32]);
            string text = "abcdef";
            vsb.Append($"[{text, 3}]");
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("[abcdef]");
    }

    [Test]
    public async Task AppendInterpolated_AlignmentGrowPath_PreservesOutput()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[2]);
            string text = "xy";
            vsb.Append($"[{text, 6}]");
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("[    xy]");
    }

    [Test]
    public async Task AppendInterpolated_AlignmentIntMinValue_ThrowsArgumentOutOfRangeException()
    {
        static void Act()
        {
            var vsb = new ValueStringBuilder(new char[32]);
            var handler = new ValueStringBuilderHandler(0, 1, vsb);
            handler.AppendFormatted("id".AsSpan(), int.MinValue);
        }

        await Assert.That(Act).ThrowsExactly<ArgumentOutOfRangeException>();
    }

    // ── AppendJoin with maxItems ──────────────────────────────────────────────

    [Test]
    public async Task AppendJoin_MaxItems_TruncatesAtLimit()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[64]);
            vsb.AppendJoin(',', Yield(1, 2, 3, 4, 5), maxItems: 3);
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("1,2,3");
    }

    [Test]
    public async Task AppendJoin_MaxItems_FewerThanMax_NoOverflow()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[64]);
            vsb.AppendJoin(',', Yield(1, 2), maxItems: 5);
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("1,2");
    }

    [Test]
    public async Task AppendJoin_MaxItems_DelegateOverflow_CalledWithCount()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[64]);
            vsb.AppendJoin(
                ',',
                Yield(1, 2, 3, 4, 5),
                maxItems: 3,
                appendOverflow: static (ref ValueStringBuilder sb, int n) =>
                {
                    sb.Append(',');
                    sb.Append('+');
                    sb.Append(n);
                    sb.Append(" more");
                }
            );
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("1,2,3,+2 more");
    }

    [Test]
    public async Task AppendJoin_MaxItems_SuffixVariant_FormatsOverflow()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[64]);
            vsb.AppendJoin(',', Yield(10, 20, 30, 40, 50), maxItems: 3, overflowSuffix: " more".AsSpan());
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("10,20,30,+2 more");
    }

    [Test]
    public async Task AppendJoin_MaxItems_SuffixVariant_EmptySuffix_JustCount()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[64]);
            vsb.AppendJoin(',', Yield(1, 2, 3, 4), maxItems: 2, overflowSuffix: ReadOnlySpan<char>.Empty);
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("1,2,+2");
    }

    [Test]
    public async Task AppendJoin_MaxItems_SpanSeparator_DelegateOverflow()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[64]);
            vsb.AppendJoin(
                ", ".AsSpan(),
                Yield(1, 2, 3, 4),
                maxItems: 2,
                appendOverflow: static (ref ValueStringBuilder sb, int n) =>
                {
                    sb.Append(" [+");
                    sb.Append(n);
                    sb.Append(']');
                }
            );
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("1, 2 [+2]");
    }

    [Test]
    public async Task AppendJoin_MaxItems_Zero_Throws()
    {
        static void Act()
        {
            var vsb = new ValueStringBuilder(new char[16]);
            vsb.AppendJoin(',', Yield(1, 2, 3), maxItems: 0);
        }

        await Assert.That(Act).Throws<ArgumentOutOfRangeException>();
    }

    // ── AppendHex with minWidth ───────────────────────────────────────────────

    [Test]
    public async Task AppendHex_UInt_MinWidthPads_WhenNaturalWidthSmaller()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[16]);
            vsb.AppendHex(0x1u, 4);
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("0001");
    }

    [Test]
    public async Task AppendHex_UInt_MinWidthNoChange_WhenNaturalWidthLarger()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[16]);
            vsb.AppendHex(0x1234u, 2);
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("1234");
    }

    [Test]
    public async Task AppendHex_UInt_MinWidthOne_NaturalOutput()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[16]);
            vsb.AppendHex(0xABu, 1);
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("AB");
    }

    [Test]
    public async Task AppendHex_UInt_Zero_MinWidthPads()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[16]);
            vsb.AppendHex(0u, 3);
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("000");
    }

    [Test]
    public async Task AppendHex_UInt_WithPrefix_MinWidth()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[16]);
            vsb.AppendHex(0x1u, "0x".AsSpan(), 4);
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("0x0001");
    }

    [Test]
    public async Task AppendHex_ULong_MinWidthPads()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[32]);
            vsb.AppendHex(0xABCDul, 8);
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("0000ABCD");
    }

    [Test]
    public async Task AppendHex_ULong_WithPrefix_MinWidth()
    {
        static string Build()
        {
            var vsb = new ValueStringBuilder(new char[32]);
            vsb.AppendHex(0xAul, "0x".AsSpan(), 3);
            return vsb.ToString();
        }

        await Assert.That(Build()).IsEqualTo("0x00A");
    }

    [Test]
    public async Task AppendHex_UInt_MinWidthZero_Throws()
    {
        static void Act()
        {
            var vsb = new ValueStringBuilder(new char[16]);
            vsb.AppendHex(0x1u, 0);
        }

        await Assert.That(Act).Throws<ArgumentOutOfRangeException>();
    }

    [Test]
    public async Task AppendHex_UInt_MinWidthExceedsMax_Throws()
    {
        static void Act()
        {
            var vsb = new ValueStringBuilder(new char[16]);
            vsb.AppendHex(0x1u, 9);
        }

        await Assert.That(Act).Throws<ArgumentOutOfRangeException>();
    }
}
