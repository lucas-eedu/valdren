using Valdren.Shared.Chat;

namespace Valdren.Tests;

/// <summary>
/// Linha digitada no chat (<see cref="ChatCommandParser"/>): texto local,
/// <c>/g</c>, <c>/convidar</c>, <c>/sair</c>, <c>/recolher</c>, <c>/cacar</c>, comandos desconhecidos ou sem
/// argumento e o limite de tamanho depois da limpeza.
/// </summary>
public class ChatCommandParserTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t \n")]
    public void EmptyOrBlank_IsEmpty(string? line)
    {
        Assert.Equal(ChatCommandKind.Empty, ChatCommandParser.Parse(line).Kind);
    }

    [Fact]
    public void PlainText_IsSay_Cleaned()
    {
        var command = ChatCommandParser.Parse("  olá, tudo bem?  ");

        Assert.Equal(new ChatCommand(ChatCommandKind.Say, "olá, tudo bem?"), command);
    }

    [Fact]
    public void SlashInTheMiddle_IsSay()
    {
        Assert.Equal(new ChatCommand(ChatCommandKind.Say, "olá /g"), ChatCommandParser.Parse("olá /g"));
    }

    [Fact]
    public void ControlCharacters_AreRemovedFromTheText()
    {
        Assert.Equal(new ChatCommand(ChatCommandKind.Say, "abc"), ChatCommandParser.Parse("a\u0001b\u007Fc"));
        Assert.Equal(new ChatCommand(ChatCommandKind.Party, "linhaoutra"), ChatCommandParser.Parse("/g linha\noutra"));
    }

    [Theory]
    [InlineData("/g vamos lá", "vamos lá")]
    [InlineData("/G vamos lá", "vamos lá")]
    [InlineData("  /g   espaços  ", "espaços")]
    public void PartyCommand_IsParty(string line, string text)
    {
        Assert.Equal(new ChatCommand(ChatCommandKind.Party, text), ChatCommandParser.Parse(line));
    }

    [Theory]
    [InlineData("/g")]
    [InlineData("/g   ")]
    [InlineData("/G")]
    public void PartyCommand_WithoutText_IsMissingArgument(string line)
    {
        Assert.Equal(new ChatCommand(ChatCommandKind.MissingArgument, "/g"), ChatCommandParser.Parse(line));
    }

    [Fact]
    public void LongerWordStartingWithG_IsUnknown()
    {
        Assert.Equal(new ChatCommand(ChatCommandKind.Unknown, "/grupo"), ChatCommandParser.Parse("/grupo x"));
    }

    [Theory]
    [InlineData("/convidar Aria", "Aria")]
    [InlineData("/Convidar Aria", "Aria")]
    [InlineData("/convidar  Aria  resto", "Aria")]
    public void InviteCommand_UsesTheFirstWord(string line, string name)
    {
        Assert.Equal(new ChatCommand(ChatCommandKind.Invite, name), ChatCommandParser.Parse(line));
    }

    [Theory]
    [InlineData("/convidar")]
    [InlineData("/convidar    ")]
    public void InviteCommand_WithoutName_IsMissingArgument(string line)
    {
        Assert.Equal(new ChatCommand(ChatCommandKind.MissingArgument, "/convidar"), ChatCommandParser.Parse(line));
    }

    [Theory]
    [InlineData("/sair")]
    [InlineData("/SAIR")]
    [InlineData("/sair qualquer coisa")]
    public void LeaveCommand_IsLeave(string line)
    {
        Assert.Equal(ChatCommandKind.Leave, ChatCommandParser.Parse(line).Kind);
    }

    [Theory]
    [InlineData("/recolher")]
    [InlineData("/RECOLHER")]
    [InlineData("/Recolher")]
    [InlineData("   /recolher")]
    [InlineData("/recolher agora mesmo")]
    public void AutoLootCommand_IsToggleAutoLoot_WithoutArgument(string line)
    {
        Assert.Equal(new ChatCommand(ChatCommandKind.ToggleAutoLoot, string.Empty), ChatCommandParser.Parse(line));
    }

    [Fact]
    public void AutoLootCommand_IsRecolher()
    {
        Assert.Equal("/recolher", ChatCommandParser.AutoLootCommand);
        Assert.Equal(ChatCommandKind.Unknown, ChatCommandParser.Parse("/recolherja").Kind);
    }

    [Theory]
    [InlineData("/cacar")]
    [InlineData("/CACAR")]
    [InlineData("/caçar")]
    [InlineData("/CAÇAR")]
    [InlineData("  /cacar")]
    [InlineData("/cacar algo")]
    public void HuntCommand_IsToggleHunt_WithoutArgument(string line)
    {
        Assert.Equal(new ChatCommand(ChatCommandKind.ToggleHunt, string.Empty), ChatCommandParser.Parse(line));
    }

    [Fact]
    public void HuntCommand_IsCacar_WithAndWithoutCedilla()
    {
        Assert.Equal("/cacar", ChatCommandParser.HuntCommand);
        Assert.Equal("/caçar", ChatCommandParser.HuntCommandAccented);
        Assert.Equal(ChatCommandKind.Unknown, ChatCommandParser.Parse("/cacarja").Kind);
    }

    [Theory]
    [InlineData("/trocar Aria", "Aria")]
    [InlineData("/TROCAR Aria", "Aria")]
    [InlineData("/Trocar Aria", "Aria")]
    [InlineData("   /trocar Aria", "Aria")]
    [InlineData("/trocar  Aria  resto da linha", "Aria")]
    public void TradeCommand_UsesTheFirstWord(string line, string name)
    {
        Assert.Equal(new ChatCommand(ChatCommandKind.Trade, name), ChatCommandParser.Parse(line));
    }

    [Theory]
    [InlineData("/trocar")]
    [InlineData("/trocar    ")]
    [InlineData("/TROCAR")]
    public void TradeCommand_WithoutName_IsMissingArgument(string line)
    {
        Assert.Equal(new ChatCommand(ChatCommandKind.MissingArgument, "/trocar"), ChatCommandParser.Parse(line));
    }

    [Fact]
    public void TradeCommand_IsTrocar()
    {
        Assert.Equal("/trocar", ChatCommandParser.TradeCommand);
        Assert.Equal(ChatCommandKind.Unknown, ChatCommandParser.Parse("/trocarja Aria").Kind);
    }

    [Theory]
    [InlineData("/loja")]
    [InlineData("/LOJA")]
    [InlineData("/Loja")]
    [InlineData("   /loja   ")]
    [InlineData("/loja resto da linha")]
    public void ShopCommand_IgnoresTheRestOfTheLine(string line)
    {
        Assert.Equal(new ChatCommand(ChatCommandKind.Shop, string.Empty), ChatCommandParser.Parse(line));
    }

    [Fact]
    public void ShopCommand_IsLoja()
    {
        Assert.Equal("/loja", ChatCommandParser.ShopCommand);
        Assert.Equal(ChatCommandKind.Unknown, ChatCommandParser.Parse("/lojas").Kind);
    }

    [Theory]
    [InlineData("/xyz", "/xyz")]
    [InlineData("/xyz algo", "/xyz")]
    [InlineData("/", "/")]
    [InlineData("/sairagora", "/sairagora")]
    public void OtherCommand_IsUnknown_WithTheCommand(string line, string command)
    {
        Assert.Equal(new ChatCommand(ChatCommandKind.Unknown, command), ChatCommandParser.Parse(line));
    }

    [Fact]
    public void LocalText_AtTheLimit_IsAccepted_AndAboveIt_IsTooLong()
    {
        var atLimit = new string('a', ChatRules.MaxLength);
        var above = new string('a', ChatRules.MaxLength + 1);

        Assert.Equal(new ChatCommand(ChatCommandKind.Say, atLimit), ChatCommandParser.Parse(atLimit));
        Assert.Equal(ChatCommandKind.TooLong, ChatCommandParser.Parse(above).Kind);
    }

    [Fact]
    public void PartyText_AtTheLimit_IsAccepted_AndAboveIt_IsTooLong()
    {
        var atLimit = new string('a', ChatRules.MaxLength);
        var above = new string('a', ChatRules.MaxLength + 1);

        Assert.Equal(new ChatCommand(ChatCommandKind.Party, atLimit), ChatCommandParser.Parse("/g " + atLimit));
        Assert.Equal(ChatCommandKind.TooLong, ChatCommandParser.Parse("/g " + above).Kind);
    }

    [Fact]
    public void Limit_IsCountedAfterCleaning()
    {
        var withControls = "  " + new string('a', ChatRules.MaxLength) + "\u0001\u0002  ";

        Assert.Equal(ChatCommandKind.Say, ChatCommandParser.Parse(withControls).Kind);
        Assert.Equal(ChatCommandKind.Party, ChatCommandParser.Parse("/g " + withControls).Kind);
    }
}
