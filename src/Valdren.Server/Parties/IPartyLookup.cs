using System.Diagnostics.CodeAnalysis;
using Valdren.Shared.Messages;

namespace Valdren.Server.Parties;

/// <summary>
/// Consulta de grupos usada pela zona no abate (ver <c>docs/tecnico/grupo.md</c>).
/// </summary>
public interface IPartyLookup
{
    /// <summary>
    /// Sessões do grupo da sessão, em ordem de entrada (a própria incluída);
    /// vazia fora de grupo.
    /// </summary>
    IReadOnlyList<long> MembersOf(long sessionId);
}

/// <summary>
/// O que o <see cref="PartyManager"/> precisa saber dos jogadores em jogo:
/// quem está no jogo, nome, id de entidade, quem é o jogador de uma entidade
/// na zona de quem convida, quem tem um nome e o estado de um membro.
/// </summary>
/// <remarks>Uso exclusivo da thread do ciclo.</remarks>
public interface IPartyDirectory
{
    /// <summary>Lê o nome e o id de entidade do personagem em jogo da sessão.</summary>
    /// <returns><c>false</c> se a sessão não tem personagem em jogo numa zona.</returns>
    bool TryGetPlayer(long sessionId, out string name, out int entityId);

    /// <summary>
    /// Acha a sessão do jogador com o id de entidade na mesma zona da sessão
    /// de quem pergunta.
    /// </summary>
    /// <returns><c>false</c> se não há jogador em jogo com esse id na zona.</returns>
    bool TryFindByEntity(long askingSessionId, int entityId, out long sessionId);

    /// <summary>Acha a sessão do personagem em jogo pelo nome normalizado, em qualquer zona.</summary>
    /// <returns><c>false</c> se não há personagem em jogo com esse nome.</returns>
    bool TryFindByName(string name, out long sessionId);

    /// <summary>Monta o estado do membro para o <see cref="PartyState"/>.</summary>
    /// <returns><c>false</c> se a sessão não tem personagem em jogo numa zona.</returns>
    bool TryGetMemberState(long sessionId, [NotNullWhen(true)] out PartyMemberState? state);
}
