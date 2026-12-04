namespace Valdren.Launcher.Core;

/// <summary>Estado do botão Jogar.</summary>
/// <param name="CanPlay">O botão fica habilitado.</param>
/// <param name="Message">Motivo de estar desabilitado; vazio quando habilitado.</param>
public sealed record PlayState(bool CanPlay, string Message);

/// <summary>
/// Decide se o botão Jogar fica habilitado. A prioridade é: atualização em
/// andamento, executável do cliente não encontrado, servidor offline,
/// versões diferentes.
/// </summary>
public static class PlayGate
{
    /// <summary>Texto com a atualização do cliente em andamento.</summary>
    public const string UpdatingText = "Atualizando…";

    /// <summary>Texto com o executável do cliente não encontrado.</summary>
    public const string ChooseFolderText = "Escolha a pasta do jogo em Opções";

    /// <summary>Texto com o servidor fora do ar.</summary>
    public const string ServerOfflineText = "Servidor offline";

    /// <summary>Texto com as versões de protocolo diferentes.</summary>
    public const string UpdateClientText = "Atualize o cliente";

    /// <summary>Calcula o estado do botão Jogar.</summary>
    /// <param name="status">Status do servidor.</param>
    /// <param name="clientProtocolVersion">Versão de protocolo do cliente instalado.</param>
    /// <param name="clientExists">O executável do cliente existe na pasta do jogo.</param>
    /// <param name="updating">
    /// A atualização do cliente está em andamento. Depois dela, com sucesso ou
    /// falha, as outras regras valem com a versão que ficou instalada.
    /// </param>
    public static PlayState Evaluate(ServerStatus status, int clientProtocolVersion, bool clientExists, bool updating = false)
    {
        ArgumentNullException.ThrowIfNull(status);

        if (updating)
        {
            return new PlayState(false, UpdatingText);
        }

        if (!clientExists)
        {
            return new PlayState(false, ChooseFolderText);
        }

        if (!status.Online || status.ProtocolVersion is null)
        {
            return new PlayState(false, ServerOfflineText);
        }

        if (status.ProtocolVersion.Value != clientProtocolVersion)
        {
            return new PlayState(false, UpdateClientText);
        }

        return new PlayState(true, string.Empty);
    }
}
