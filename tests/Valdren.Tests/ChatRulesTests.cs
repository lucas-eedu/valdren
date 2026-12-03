using Valdren.Shared.Chat;
using Valdren.Shared.Messages;

namespace Valdren.Tests;

/// <summary>
/// Regras puras do chat (ver <c>docs/tecnico/chat.md</c>): limpeza, tamanho,
/// canal e o limite de mensagens em janela deslizante.
/// </summary>
public class ChatRulesTests
{
    [Fact]
    public void Constants_AreTheProvisionalValues()
    {
        Assert.Equal(20, ChatRules.LocalRangeTiles);
        Assert.Equal(200, ChatRules.MaxLength);
        Assert.Equal(5, ChatRules.RateLimitCount);
        Assert.Equal(TimeSpan.FromSeconds(5), ChatRules.RateLimitWindow);
    }

    // Limpeza

    [Theory]
    [InlineData(null, "")]
    [InlineData("", "")]
    [InlineData("   ", "")]
    [InlineData("\t\r\n", "")]
    [InlineData("  oi  ", "oi")]
    [InlineData("o\ni", "oi")]
    [InlineData("a\tb\r\nc", "abc")]
    [InlineData(" \n bom dia \n ", "bom dia")]
    [InlineData("Olá, Tharn!", "Olá, Tharn!")]
    public void Clean_RemovesControlsAndTrims(string? text, string expected)
    {
        Assert.Equal(expected, ChatRules.Clean(text));
    }

    [Fact]
    public void Clean_RemovesC0DelAndC1()
    {
        Assert.Equal("abcdef", ChatRules.Clean("\u0000a\u0007b\u001Bc\u007Fd\u0085e\u009Ff"));
    }

    [Fact]
    public void Clean_KeepsInnerSpacesAndDoesNotCut()
    {
        var longText = new string('a', 500);

        Assert.Equal("a  b", ChatRules.Clean("a  b"));
        Assert.Equal(longText, ChatRules.Clean(longText));
    }

    [Fact]
    public void Clean_RemovesBidirectionalControls()
    {
        Assert.Equal("abc", ChatRules.Clean(Chars('a', 0x200E, 'b', 0x200F, 'c')));
        Assert.Equal("abcdef", ChatRules.Clean(Chars(0x202A, 'a', 0x202B, 'b', 0x202C, 'c', 0x202D, 'd', 0x202E, 'e', 'f')));
        Assert.Equal("abcd", ChatRules.Clean(Chars('a', 0x2066, 'b', 0x2067, 'c', 0x2068, 'd', 0x2069)));
        Assert.Equal("gpj.exe", ChatRules.Clean("gpj" + Chars(0x202E) + ".exe"));
    }

    [Fact]
    public void Clean_RemovesZeroWidth()
    {
        Assert.Equal("abcdef", ChatRules.Clean(Chars('a', 0x200B, 'b', 0x200C, 'c', 0x200D, 'd', 0x2060, 'e', 0xFEFF, 'f')));
        Assert.Equal("oi", ChatRules.Clean(Chars(0xFEFF, 'o', 'i', 0x200B)));
    }

    [Fact]
    public void Clean_RemovesLineAndParagraphSeparatorsWithoutSpace()
    {
        Assert.Equal("ab", ChatRules.Clean(Chars('a', 0x2028, 'b')));
        Assert.Equal("ab", ChatRules.Clean(Chars('a', 0x2029, 'b')));
        Assert.Equal("bom dia", ChatRules.Clean(Chars(0x2029) + "bom dia" + Chars(0x2028)));
    }

    [Fact]
    public void Clean_RemovesBeforeTrimming()
    {
        Assert.Equal("oi", ChatRules.Clean(Chars(0x200B) + "  oi  " + Chars(0x200B)));
        Assert.Equal("a  b", ChatRules.Clean(Chars(0x202E, ' ', 'a', ' ', 0x200B, ' ', 'b', ' ', 0x2069)));
    }

    [Theory]
    [InlineData(0x200B)]
    [InlineData(0x202E, 0x2066, 0x200F)]
    [InlineData(0x200B, 0x20, 0x2028, 0x20, 0xFEFF)]
    [InlineData(0x20, 0x20, 0x2060, 0x2029, 0x20, 0x20)]
    [InlineData(0x200D, 0x0D, 0x0A, 0x202A, 0x09)]
    public void Clean_OnlyInvisibleBecomesEmpty(params int[] codes)
    {
        Assert.Equal(string.Empty, ChatRules.Clean(Chars(codes)));
    }

    [Fact]
    public void Clean_KeepsOtherCharacters()
    {
        const string text = "Ação, é já! «olá» — ok? 100%";

        Assert.Equal(text, ChatRules.Clean(text));
    }

    [Fact]
    public void Validate_LengthIsMeasuredAfterCleaning()
    {
        var withInvisible = new string('a', 100) + Chars(0x200B, 0x202E, 0x2066, 0xFEFF, 0x2028) + new string('a', 100);
        var cleaned = ChatRules.Clean(withInvisible);

        Assert.Equal(200, cleaned.Length);
        Assert.Null(ChatRules.Validate(ChatChannel.Local, cleaned));
        Assert.Equal(
            ChatRejectReason.TooLong,
            ChatRules.Validate(ChatChannel.Local, ChatRules.Clean(new string('a', 201) + Chars(0x200B))));
    }

    /// <summary>Texto a partir de pontos de código, para escrever os invisíveis sem colá-los no fonte.</summary>
    private static string Chars(params int[] codes) => new(Array.ConvertAll(codes, c => (char)c));

    // Validação

    [Fact]
    public void Validate_UpTo200IsAccepted()
    {
        Assert.Null(ChatRules.Validate(ChatChannel.Local, "a"));
        Assert.Null(ChatRules.Validate(ChatChannel.Party, new string('a', 200)));
        Assert.Null(ChatRules.Validate(ChatChannel.Local, new string('a', 200)));
    }

    [Fact]
    public void Validate_201OrMoreIsTooLong()
    {
        Assert.Equal(ChatRejectReason.TooLong, ChatRules.Validate(ChatChannel.Local, new string('a', 201)));
        Assert.Equal(ChatRejectReason.TooLong, ChatRules.Validate(ChatChannel.Party, new string('a', 1000)));
    }

    [Theory]
    [InlineData(ChatChannel.Unknown)]
    [InlineData((ChatChannel)3)]
    [InlineData((ChatChannel)200)]
    public void Validate_InvalidChannel_ComesBeforeTheLength(ChatChannel channel)
    {
        Assert.Equal(ChatRejectReason.InvalidChannel, ChatRules.Validate(channel, "oi"));
        Assert.Equal(ChatRejectReason.InvalidChannel, ChatRules.Validate(channel, new string('a', 201)));
    }

    // Limite de mensagens

    [Fact]
    public void RateLimiter_FiveAcceptedThenTheSixthIsRefused()
    {
        var limiter = new ChatRateLimiter();
        var now = TimeSpan.FromSeconds(10);

        for (var i = 0; i < 5; i++)
        {
            Assert.True(limiter.TryAcquire(1, now + TimeSpan.FromMilliseconds(i * 100)));
        }

        Assert.False(limiter.TryAcquire(1, now + TimeSpan.FromSeconds(1)));
    }

    [Fact]
    public void RateLimiter_AcceptsAgainWhenTheOldestCompletesTheWindow()
    {
        var limiter = new ChatRateLimiter();
        var start = TimeSpan.FromSeconds(10);
        for (var i = 0; i < 5; i++)
        {
            Assert.True(limiter.TryAcquire(1, start + TimeSpan.FromSeconds(i)));
        }

        // A mais antiga (10 s) ainda conta a 1 ms dos 5 s.
        Assert.False(limiter.TryAcquire(1, start + TimeSpan.FromSeconds(5) - TimeSpan.FromMilliseconds(1)));

        // Exatamente 5 s depois da mais antiga ela já não conta.
        Assert.True(limiter.TryAcquire(1, start + TimeSpan.FromSeconds(5)));

        // A segunda (11 s) ainda conta.
        Assert.False(limiter.TryAcquire(1, start + TimeSpan.FromSeconds(5.5)));
        Assert.True(limiter.TryAcquire(1, start + TimeSpan.FromSeconds(6)));
    }

    [Fact]
    public void RateLimiter_RefusedIsNotRecorded()
    {
        var limiter = new ChatRateLimiter();
        for (var i = 0; i < 5; i++)
        {
            Assert.True(limiter.TryAcquire(1, TimeSpan.Zero));
        }

        // Muitas recusas no meio da janela não empurram a liberação.
        for (var i = 0; i < 20; i++)
        {
            Assert.False(limiter.TryAcquire(1, TimeSpan.FromSeconds(4)));
        }

        Assert.True(limiter.TryAcquire(1, TimeSpan.FromSeconds(5)));
    }

    [Fact]
    public void RateLimiter_SessionsAreIndependent()
    {
        var limiter = new ChatRateLimiter();
        for (var i = 0; i < 5; i++)
        {
            Assert.True(limiter.TryAcquire(1, TimeSpan.Zero));
        }

        Assert.False(limiter.TryAcquire(1, TimeSpan.Zero));
        Assert.True(limiter.TryAcquire(2, TimeSpan.Zero));
        Assert.Equal(2, limiter.SessionCount);
    }

    [Fact]
    public void RateLimiter_RemoveForgetsTheSession()
    {
        var limiter = new ChatRateLimiter();
        for (var i = 0; i < 5; i++)
        {
            Assert.True(limiter.TryAcquire(1, TimeSpan.Zero));
        }

        limiter.Remove(1);

        Assert.Equal(0, limiter.SessionCount);
        Assert.True(limiter.TryAcquire(1, TimeSpan.Zero));
    }

    // Textos de sistema

    [Fact]
    public void Texts_PartySystemMessages()
    {
        Assert.Equal("Ana entrou no grupo.", ChatTexts.PartyJoined("Ana"));
        Assert.Equal("Ana saiu do grupo.", ChatTexts.PartyLeft("Ana"));
        Assert.Equal("Ana foi expulso do grupo.", ChatTexts.PartyKicked("Ana"));
        Assert.Equal("Ana agora lidera o grupo.", ChatTexts.PartyNewLeader("Ana"));
    }
}
