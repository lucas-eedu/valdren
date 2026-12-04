using Valdren.Shared.ActionBar;
using Valdren.Shared.World;

namespace Valdren.Shared.Hunting;

/// <summary>Um monstro vivo visto pelo cliente, no tile em que está.</summary>
/// <param name="EntityId">Id da entidade.</param>
/// <param name="X">Coluna do tile.</param>
/// <param name="Y">Linha do tile.</param>
public readonly record struct HuntMonster(int EntityId, int X, int Y);

/// <summary>
/// Retrato do momento que o cliente passa ao <see cref="HuntMacro"/> a cada
/// quadro, sem nada do motor gráfico: o próprio jogador, a zona, a vida e a mana do último
/// <c>PlayerStatus</c>, o alvo, os monstros vivos, a barra de ação (marcas,
/// recargas e skills aprendidas), os buffs ativos e a quantidade de cada item.
/// </summary>
/// <param name="SelfId">Id da entidade do próprio jogador.</param>
/// <param name="X">Coluna do próprio jogador.</param>
/// <param name="Y">Linha do próprio jogador.</param>
/// <param name="Alive">Se o próprio jogador está vivo.</param>
/// <param name="ZoneId">Zona atual; <c>null</c> sem zona carregada.</param>
/// <param name="IsSafeZone">Se a zona atual é segura (<see cref="ZoneMap.IsSafe"/>).</param>
/// <param name="Grid">Grade com colisão da zona atual; <c>null</c> sem zona carregada.</param>
/// <param name="Exits">Saídas da zona atual.</param>
/// <param name="CurrentHp">Vida atual.</param>
/// <param name="MaxHp">Vida máxima.</param>
/// <param name="CurrentMp">Mana atual.</param>
/// <param name="MaxMp">Mana máxima.</param>
/// <param name="AttackRangeTiles">Alcance do ataque básico, em tiles.</param>
/// <param name="TargetId">Alvo atual; <c>null</c> sem alvo.</param>
/// <param name="Monsters">Monstros vivos da zona.</param>
/// <param name="Bar">Barra de ação do próprio personagem; <c>null</c> sem barra (nenhuma marca).</param>
/// <param name="Effects">Buffs e debuffs da própria entidade; <c>null</c> é lista vazia.</param>
/// <param name="ItemCount">Quantidade do item no inventário (<c>ClientItemState.CountOf</c>).</param>
/// <param name="Paused">Diálogo visível ou tela de carregamento: o macro não manda nada.</param>
/// <param name="NowMs">Relógio, em ms.</param>
public sealed record HuntInput(
    int SelfId,
    int X,
    int Y,
    bool Alive,
    string? ZoneId,
    bool IsSafeZone,
    ZoneGrid? Grid,
    IReadOnlyList<ZoneExit> Exits,
    int CurrentHp,
    int MaxHp,
    int CurrentMp,
    int MaxMp,
    int AttackRangeTiles,
    int? TargetId,
    IReadOnlyList<HuntMonster> Monsters,
    ClientActionBar? Bar,
    ActiveEffectsView? Effects,
    Func<string, int> ItemCount,
    bool Paused,
    long NowMs);
