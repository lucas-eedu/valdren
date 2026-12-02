using Valdren.Shared.Combat;
using Valdren.Shared.Stats;

namespace Valdren.Server.World;

/// <summary>
/// Dados de combate de um jogador entregues à zona na entrada: nível,
/// atributos base, vida e mana, o tipo do ataque básico e a classe.
/// </summary>
/// <remarks>
/// O <see cref="Vitals"/> é a mesma instância do personagem em jogo, para a
/// zona e o personagem verem a mesma vida. Sem perfil, o jogador entra com
/// nível 1, pode ser escolhido como alvo e não ataca. Os atributos efetivos
/// (base mais os efeitos de skill ativos) são calculados pela zona.
/// </remarks>
/// <param name="Level">Nível do personagem.</param>
/// <param name="Stats">Atributos <b>base</b> (classe e nível), sem os efeitos de skill.</param>
/// <param name="Vitals">Vida e mana atuais (compartilhadas com o personagem em jogo).</param>
/// <param name="BasicAttack">Tipo do ataque básico da classe.</param>
/// <param name="ClassId">Id da classe; sem classe, o jogador não conhece nenhuma skill.</param>
public sealed record PlayerCombatant(
    int Level, CharacterStats Stats, Vitals Vitals, AttackType BasicAttack, string? ClassId = null);
