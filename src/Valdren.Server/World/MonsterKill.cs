namespace Valdren.Server.World;

/// <summary>
/// Abate de um monstro de ponto, registrado pela zona no passo em que ele
/// morreu, com quem recebe a experiência: o jogador vivo, ainda na zona, que
/// causou mais dano efetivo (empate: quem golpeou primeiro) e, em grupo, um
/// registro para cada membro elegível (ver <c>docs/tecnico/grupo.md</c>). O
/// <see cref="Valdren.Server.GameStep"/> aplica a redução por nível e o ganho.
/// </summary>
/// <param name="SessionId">Sessão de quem recebe.</param>
/// <param name="PlayerEntityId">Id da entidade de quem recebe.</param>
/// <param name="MonsterEntityId">Id da entidade do monstro abatido.</param>
/// <param name="MonsterId">Id do monstro em <c>data/monsters.json</c>.</param>
/// <param name="MonsterLevel">Nível do monstro.</param>
/// <param name="BaseExperience">
/// Experiência base deste jogador antes da redução por nível: a do monstro no
/// nível dele (<c>ExperienceAt</c>) sozinho, ou a parte dele em grupo
/// (<see cref="Valdren.Shared.Parties.PartyRules.ShareBaseExperience"/>).
/// </param>
/// <param name="PartySize">Membros elegíveis que dividiram o abate; 1 sem grupo.</param>
public readonly record struct MonsterKill(
    long SessionId,
    int PlayerEntityId,
    int MonsterEntityId,
    string MonsterId,
    int MonsterLevel,
    long BaseExperience,
    int PartySize = 1);
