namespace Valdren.Shared.Data;

/// <summary>
/// Um item da tabela de loot de um monstro (campo opcional <c>drops</c> de
/// <c>data/monsters.json</c>; ver <c>docs/tecnico/monstros.md</c>). No abate,
/// cada elegível sorteia cada item da lista uma vez.
/// </summary>
/// <param name="ItemId">Id do item, em <c>data/items.json</c>.</param>
/// <param name="ChancePercent">Chance de sair, de 1 a 100, antes do bônus de grupo da zona.</param>
/// <param name="Quantity">Unidades entregues a cada sucesso (de 1 ao <c>maxStack</c> do item).</param>
public sealed record MonsterDropData(string ItemId, int ChancePercent, int Quantity);
