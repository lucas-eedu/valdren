namespace Valdren.Shared.Data;

/// <summary>
/// Classe jogável, lida de <c>data/classes.json</c>. Os textos vêm da tabela de
/// classes **decidida** em <c>docs/design/2026-11-30-base-do-jogo.md</c>.
/// </summary>
/// <param name="Id">Id fixo, gravado no personagem (por exemplo <c>dk</c>).</param>
/// <param name="Name">Nome de exibição.</param>
/// <param name="Role">Papel no grupo.</param>
/// <param name="Weapon">Arma da classe.</param>
public sealed record ClassData(string Id, string Name, string Role, string Weapon);
