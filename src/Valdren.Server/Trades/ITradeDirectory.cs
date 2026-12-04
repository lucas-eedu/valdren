using System.Diagnostics.CodeAnalysis;
using Valdren.Server.Characters;
using Valdren.Shared.Items;

namespace Valdren.Server.Trades;

/// <summary>
/// O que o <see cref="TradeManager"/> lê de um jogador em jogo: nome, id de
/// entidade, id do personagem, o inventário (a mesma instância do
/// personagem em jogo e da zona), a zona, o tile, se está morto e se está em
/// combate.
/// </summary>
/// <param name="Name">Nome do personagem.</param>
/// <param name="EntityId">Id da entidade na zona.</param>
/// <param name="CharacterId">Id do personagem no banco.</param>
/// <param name="Inventory">Inventário (instância real, mutável só na thread do ciclo).</param>
/// <param name="ZoneId">Zona em que está.</param>
/// <param name="X">Coluna do tile.</param>
/// <param name="Y">Fileira do tile.</param>
/// <param name="IsDead">Se está morto (vida 0).</param>
/// <param name="InCombat">Se está em combate (atacou ou foi atacado há pouco).</param>
public sealed record TraderInfo(
    string Name,
    int EntityId,
    long CharacterId,
    Inventory Inventory,
    string ZoneId,
    int X,
    int Y,
    bool IsDead,
    bool InCombat);

/// <summary>
/// A consulta do <see cref="TradeManager"/> ao mundo (ver
/// <c>docs/tecnico/2026-12-04-troca-entre-jogadores.md</c>): o jogador em
/// jogo da sessão, o jogador por entidade na mesma zona, por nome em
/// qualquer zona, e a cópia de salvamento de uma sessão.
/// </summary>
/// <remarks>Uso exclusivo da thread do ciclo.</remarks>
public interface ITradeDirectory
{
    /// <summary>Lê o jogador em jogo da sessão.</summary>
    /// <returns><c>false</c> se a sessão não tem personagem em jogo numa zona.</returns>
    bool TryGetTrader(long sessionId, [NotNullWhen(true)] out TraderInfo? info);

    /// <summary>Acha a sessão do jogador com o id de entidade na mesma zona de quem pergunta.</summary>
    /// <returns><c>false</c> se não há jogador em jogo com esse id na zona.</returns>
    bool TryFindByEntity(long askingSessionId, int entityId, out long sessionId);

    /// <summary>Acha a sessão do personagem em jogo pelo nome normalizado, em qualquer zona.</summary>
    /// <returns><c>false</c> se não há personagem em jogo com esse nome.</returns>
    bool TryFindByName(string name, out long sessionId);

    /// <summary>
    /// Tira a cópia de salvamento da sessão, a mesma do salvamento comum
    /// (inventário, equipamento, skills, missões e barra de ação).
    /// </summary>
    /// <returns><c>null</c> se a sessão não tem personagem em jogo numa zona.</returns>
    CharacterSnapshot? Snapshot(long sessionId);
}
