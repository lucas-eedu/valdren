using Valdren.Shared.Combat;
using Valdren.Shared.Stats;

namespace Valdren.Shared.Data;

/// <summary>
/// Classe jogável, lida de <c>data/classes.json</c>. Os textos vêm da tabela de
/// classes **decidida** em <c>docs/design/2026-11-30-base-do-jogo.md</c>; os
/// atributos são provisórios (ver
/// <c>docs/design/2026-12-02-valores-provisorios-atributos.md</c>).
/// </summary>
/// <param name="Id">Id fixo, gravado no personagem (por exemplo <c>dk</c>).</param>
/// <param name="Name">Nome de exibição.</param>
/// <param name="Role">Papel no grupo.</param>
/// <param name="Weapon">Arma da classe.</param>
/// <param name="Level1">Atributos no nível 1.</param>
/// <param name="PerLevel">Ganho de cada atributo a cada nível acima do 1.</param>
/// <param name="BasicAttack">
/// Tipo do ataque básico (campo <c>basicAttack</c>: <c>fisico</c> ou
/// <c>magico</c>); provisório. Padrão físico, para quem monta a classe à mão.
/// </param>
public sealed record ClassData(
    string Id,
    string Name,
    string Role,
    string Weapon,
    CharacterStats Level1,
    CharacterStats PerLevel,
    AttackType BasicAttack = AttackType.Physical);
