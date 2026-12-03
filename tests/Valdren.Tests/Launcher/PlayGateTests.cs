using Valdren.Launcher.Core;

namespace Valdren.Tests.Launcher;

public class PlayGateTests
{
    private static readonly ServerStatus Online21 = ServerStatus.Up(21);
    private static readonly ServerStatus Offline = ServerStatus.Down("não foi possível conectar");

    [Fact]
    public void AllGood_EnablesPlay()
    {
        var state = PlayGate.Evaluate(Online21, 21, clientExists: true);

        Assert.True(state.CanPlay);
        Assert.Equal(string.Empty, state.Message);
    }

    [Fact]
    public void MissingClient_AsksForFolder()
    {
        var state = PlayGate.Evaluate(Online21, 21, clientExists: false);

        Assert.False(state.CanPlay);
        Assert.Equal("Escolha a pasta do jogo em Opções", state.Message);
    }

    [Fact]
    public void Offline_SaysServerOffline()
    {
        var state = PlayGate.Evaluate(Offline, 21, clientExists: true);

        Assert.False(state.CanPlay);
        Assert.Equal("Servidor offline", state.Message);
    }

    [Theory]
    [InlineData(20)]
    [InlineData(22)]
    public void VersionMismatch_AsksToUpdate(int clientVersion)
    {
        var state = PlayGate.Evaluate(Online21, clientVersion, clientExists: true);

        Assert.False(state.CanPlay);
        Assert.Equal("Atualize o cliente", state.Message);
    }

    [Fact]
    public void MissingClient_WinsOverOfflineAndMismatch()
    {
        Assert.Equal(PlayGate.ChooseFolderText, PlayGate.Evaluate(Offline, 20, clientExists: false).Message);
        Assert.Equal(PlayGate.ChooseFolderText, PlayGate.Evaluate(Online21, 20, clientExists: false).Message);
    }

    [Fact]
    public void Offline_WinsOverMismatch()
    {
        Assert.Equal(PlayGate.ServerOfflineText, PlayGate.Evaluate(Offline, 20, clientExists: true).Message);
    }

    [Fact]
    public void Updating_DisablesPlay_AndWinsOverEverything()
    {
        Assert.Equal(new PlayState(false, PlayGate.UpdatingText), PlayGate.Evaluate(Online21, 21, clientExists: true, updating: true));
        Assert.Equal(new PlayState(false, "Atualizando…"), PlayGate.Evaluate(Offline, 20, clientExists: false, updating: true));
    }

    [Fact]
    public void AfterUpdate_RulesUseInstalledVersion()
    {
        Assert.True(PlayGate.Evaluate(Online21, 21, clientExists: true, updating: false).CanPlay);
        Assert.Equal(PlayGate.UpdateClientText, PlayGate.Evaluate(Online21, 20, clientExists: true, updating: false).Message);
    }

    [Fact]
    public void OnlineWithoutVersion_IsTreatedAsOffline()
    {
        var state = PlayGate.Evaluate(new ServerStatus(true, null, null), 21, clientExists: true);

        Assert.False(state.CanPlay);
        Assert.Equal(PlayGate.ServerOfflineText, state.Message);
    }
}
