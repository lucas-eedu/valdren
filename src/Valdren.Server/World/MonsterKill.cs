namespace Valdren.Server.World;

/// <summary>
/// Abate de um monstro de ponto, registrado pela zona no passo em que ele
/// morreu, com quem recebe a experiência: o jogador vivo, ainda na zona, que
/// causou mais dano efetivo (empate: quem golpeou primeiro). O
/// <see cref="Valdren.Server.GameStep"/> aplica a redução por nível e o ganho.
/// </summary>
/// <param name="SessionId">Sessão de quem recebe.</param>
/// <param name="PlayerEntityId">Id da entidade de quem recebe.</param>
/// <param name="MonsterEntityId">Id da entidade do monstro abatido.</param>
/// <param name="MonsterId">Id do monstro em <c>data/monsters.json</c>.</param>
/// <param name="MonsterLevel">Nível do monstro.</param>
/// <param name="BaseExperience">Experiência do monstro no nível dele (<c>ExperienceAt</c>), antes da redução.</param>
public readonly record struct MonsterKill(
    long SessionId,
    int PlayerEntityId,
    int MonsterEntityId,
    string MonsterId,
    int MonsterLevel,
    long BaseExperience);
