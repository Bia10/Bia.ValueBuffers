using Bia.ValueBuffers;

namespace Bia.ValueBuffers.Test;

/// <summary>
/// Tests for <see cref="ValueTokenizer"/> covering flat tokens, nested tokens,
/// position tracking, reset, edge cases, and default delimiters.
/// </summary>
public sealed class ValueTokenizerTests
{
    // ── Empty input ──────────────────────────────────────────────────────────

    [Test]
    public async Task TryReadNext_EmptyInput_ReturnsFalse()
    {
        static bool Run()
        {
            var t = new ValueTokenizer(ReadOnlySpan<char>.Empty);
            return t.TryReadNext(out _);
        }

        await Assert.That(Run()).IsFalse();
    }

    // ── Single token ──────────────────────────────────────────────────────────

    [Test]
    public async Task TryReadNext_SingleToken_YieldsContent()
    {
        static string Run()
        {
            var t = new ValueTokenizer("{hello}".AsSpan());
            t.TryReadNext(out var token);
            return token.ToString();
        }

        await Assert.That(Run()).IsEqualTo("hello");
    }

    // ── Multiple flat tokens ──────────────────────────────────────────────────

    [Test]
    public async Task TryReadNext_ThreeTokens_YieldsInOrder()
    {
        static (string a, string b, string c) Run()
        {
            var t = new ValueTokenizer("{1}{2}{3}".AsSpan());
            t.TryReadNext(out var tok0);
            t.TryReadNext(out var tok1);
            t.TryReadNext(out var tok2);
            return (tok0.ToString(), tok1.ToString(), tok2.ToString());
        }

        var (a, b, c) = Run();
        await Assert.That(a).IsEqualTo("1");
        await Assert.That(b).IsEqualTo("2");
        await Assert.That(c).IsEqualTo("3");
    }

    // ── Token with spaces ────────────────────────────────────────────────────

    [Test]
    public async Task TryReadNext_TokenWithSpaces_PreservesSpaces()
    {
        static string Run()
        {
            var t = new ValueTokenizer("{hello world}".AsSpan());
            t.TryReadNext(out var token);
            return token.ToString();
        }

        await Assert.That(Run()).IsEqualTo("hello world");
    }

    // ── Mixed text outside tokens ─────────────────────────────────────────────

    [Test]
    public async Task TryReadNext_MixedText_IgnoresNonTokenChars()
    {
        static (string a, string b) Run()
        {
            var t = new ValueTokenizer("prefix{one}middle{two}".AsSpan());
            t.TryReadNext(out var tok0);
            t.TryReadNext(out var tok1);
            return (tok0.ToString(), tok1.ToString());
        }

        var (a, b) = Run();
        await Assert.That(a).IsEqualTo("one");
        await Assert.That(b).IsEqualTo("two");
    }

    // ── TryReadNested: one level ──────────────────────────────────────────────

    [Test]
    public async Task TryReadNested_SingleNestedToken_YieldsOuterContents()
    {
        static string Run()
        {
            var t = new ValueTokenizer("{outer {inner} end}".AsSpan());
            t.TryReadNested(out var token);
            return token.ToString();
        }

        await Assert.That(Run()).IsEqualTo("outer {inner} end");
    }

    // ── TryReadNested: deeply nested ──────────────────────────────────────────

    [Test]
    public async Task TryReadNested_DeepNesting_YieldsFullContents()
    {
        static string Run()
        {
            var t = new ValueTokenizer("{a {b {c} b} a}".AsSpan());
            t.TryReadNested(out var token);
            return token.ToString();
        }

        await Assert.That(Run()).IsEqualTo("a {b {c} b} a");
    }

    // ── TryReadNested: missing close delimiter ────────────────────────────────

    [Test]
    public async Task TryReadNested_MissingCloseDelimiter_ReturnsFalse()
    {
        static bool Run()
        {
            var t = new ValueTokenizer("{unclosed".AsSpan());
            return t.TryReadNested(out _);
        }

        await Assert.That(Run()).IsFalse();
    }

    [Test]
    public async Task TryReadNested_NoOpenDelimiter_ReturnsFalse()
    {
        static bool Run()
        {
            var t = new ValueTokenizer("no delimiters here".AsSpan());
            return t.TryReadNested(out _);
        }

        await Assert.That(Run()).IsFalse();
    }

    // ── Position advances correctly ───────────────────────────────────────────

    [Test]
    public async Task Position_AdvancesAfterEachRead()
    {
        static (int pos0, int pos1, int pos2) Run()
        {
            var t = new ValueTokenizer("{ab}{cde}{f}".AsSpan());
            int pos0 = t.Position;
            t.TryReadNext(out _);
            int pos1 = t.Position;
            t.TryReadNext(out _);
            int pos2 = t.Position;
            return (pos0, pos1, pos2);
        }

        // "{ab}" = 4 chars → pos after read 1 = 4
        // "{ab}{cde}" = 9 chars → pos after read 2 = 9
        var (pos0, pos1, pos2) = Run();
        await Assert.That(pos0).IsEqualTo(0);
        await Assert.That(pos1).IsEqualTo(4);
        await Assert.That(pos2).IsEqualTo(9);
    }

    // ── IsAtEnd ───────────────────────────────────────────────────────────────

    [Test]
    public async Task IsAtEnd_TrueAfterAllTokensConsumed()
    {
        static bool Run()
        {
            var t = new ValueTokenizer("{x}".AsSpan());
            t.TryReadNext(out _);
            return t.IsAtEnd;
        }

        await Assert.That(Run()).IsTrue();
    }

    // ── Reset ─────────────────────────────────────────────────────────────────

    [Test]
    public async Task Reset_AllowsReReadingTokens()
    {
        static (string first, string second) Run()
        {
            var t = new ValueTokenizer("{token}".AsSpan());
            t.TryReadNext(out var tok0);
            t.Reset();
            t.TryReadNext(out var tok1);
            return (tok0.ToString(), tok1.ToString());
        }

        var (first, second) = Run();
        await Assert.That(first).IsEqualTo("token");
        await Assert.That(second).IsEqualTo("token");
    }

    // ── Default delimiters are { and } ───────────────────────────────────────

    [Test]
    public async Task DefaultDelimiters_AreCurlyBraces()
    {
        static bool Run()
        {
            var t = new ValueTokenizer("{test}".AsSpan());
            return t.TryReadNext(out var tok) && tok.SequenceEqual("test".AsSpan());
        }

        await Assert.That(Run()).IsTrue();
    }

    // ── TryReadNext: open found but close delimiter is absent ────────────────

    [Test]
    public async Task TryReadNext_OpenWithoutClose_ReturnsFalse()
    {
        static bool Run()
        {
            // Has '{' but no matching '}'
            var t = new ValueTokenizer("{no close here".AsSpan());
            return t.TryReadNext(out _);
        }

        await Assert.That(Run()).IsFalse();
    }
}
