using Valdren.Shared.Chat;

namespace Valdren.Tests;

/// <summary>
/// Limpeza de exibição e formato das linhas do chat (<see cref="ChatDisplay"/>).
/// </summary>
public class ChatDisplayTests
{
    // Códigos montados por número, para o arquivo não ter os caracteres crus.
    private const char LineSeparator = (char)0x2028;
    private const char ParagraphSeparator = (char)0x2029;
    private const char RightToLeftOverride = (char)0x202E;
    private const char ZeroWidthSpace = (char)0x200B;

    [Theory]
    [InlineData(0x2028)]
    [InlineData(0x2029)]
    [InlineData(0x000A)]
    [InlineData(0x000D)]
    [InlineData(0x0009)]
    [InlineData(0x0085)]
    [InlineData(0x0000)]
    public void LineBreaksAndControls_BecomeASpace(int code)
    {
        Assert.Equal("a b", ChatDisplay.Sanitize($"a{(char)code}b"));
    }

    [Fact]
    public void FormattingCharacters_StayAsTheyAre_UntilTheOwnerDecides()
    {
        // Comportamento atual, à espera da decisão do dono sobre a limpeza no servidor.
        var withOverride = $"a{RightToLeftOverride}b";
        var withZeroWidth = $"a{ZeroWidthSpace}b";

        Assert.Equal(withOverride, ChatDisplay.Sanitize(withOverride));
        Assert.Equal(withZeroWidth, ChatDisplay.Sanitize(withZeroWidth));
    }

    [Fact]
    public void Null_IsEmpty()
    {
        Assert.Equal(string.Empty, ChatDisplay.Sanitize(null));
    }

    [Fact]
    public void BbcodeLikeText_IsKeptAsPlainText()
    {
        Assert.Equal("[b]oi[/b]", ChatDisplay.Sanitize("[b]oi[/b]"));
    }

    [Fact]
    public void Format_EachKind()
    {
        Assert.Equal("Aria: olá", ChatDisplay.Format(new ChatLine(ChatLineKind.Local, "Aria", "olá")));
        Assert.Equal("[Grupo] Aria: vamos", ChatDisplay.Format(new ChatLine(ChatLineKind.Party, "Aria", "vamos")));
        Assert.Equal("[Grupo] Aria entrou no grupo.", ChatDisplay.Format(ChatLine.System("Aria entrou no grupo.")));
        Assert.Equal("O grupo está cheio.", ChatDisplay.Format(ChatLine.Notice("O grupo está cheio.")));
    }

    [Fact]
    public void Format_SanitizesNameAndText()
    {
        var line = new ChatLine(ChatLineKind.Local, $"A{LineSeparator}ria", $"o{ParagraphSeparator}i");

        Assert.Equal("A ria: o i", ChatDisplay.Format(line));
    }
}
