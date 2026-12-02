namespace Valdren.Server.Chat;

/// <summary>
/// O que o <see cref="ChatManager"/> precisa saber dos jogadores em jogo:
/// quem fala (nome e id de entidade) e quem está perto (ver
/// <c>docs/tecnico/chat.md</c>).
/// </summary>
/// <remarks>Uso exclusivo da thread do ciclo.</remarks>
public interface IChatDirectory
{
    /// <summary>Lê o nome e o id de entidade do personagem em jogo da sessão.</summary>
    /// <returns><c>false</c> se a sessão não tem personagem em jogo numa zona.</returns>
    bool TryGetSpeaker(long sessionId, out string name, out int entityId);

    /// <summary>
    /// Sessões de jogador na mesma zona da sessão, a até
    /// <paramref name="rangeTiles"/> tiles (Chebyshev) do tile atual dela, ela
    /// incluída, em ordem crescente de id de entidade.
    /// </summary>
    /// <returns>Vazia se a sessão não está numa zona.</returns>
    IReadOnlyList<long> PlayersNear(long sessionId, int rangeTiles);
}
