namespace Valdren.Shared.Data;

/// <summary>
/// Tipo de um item (campo <c>type</c>; nomes no JSON em
/// <see cref="GameDataLoader.ItemTypeNames"/>, na ordem deste enum).
/// </summary>
public enum ItemType
{
    /// <summary><c>equipamento</c>: vai num dos espaços de equipamento.</summary>
    Equipment,

    /// <summary><c>missao</c>: item de missão, sem uso direto.</summary>
    Quest,

    /// <summary><c>consumivel</c>: usado do inventário ou da barra; restaura vida e mana.</summary>
    Consumable,

    /// <summary><c>moeda</c>: dinheiro do jogo (o item <c>ouro</c>), empilhável, sem uso direto.</summary>
    Currency,
}

/// <summary>
/// Dados de um item do tipo <c>consumivel</c> (campos <c>restoreHp</c>,
/// <c>restoreMp</c> e <c>cooldownMs</c>, todos obrigatórios nesse tipo).
/// </summary>
/// <param name="RestoreHp">Vida restaurada por uso (≥ 0).</param>
/// <param name="RestoreMp">Mana restaurada por uso (≥ 0).</param>
/// <param name="CooldownMs">Recarga do item depois de usado, em milissegundos (≥ 0).</param>
public sealed record ConsumableData(int RestoreHp, int RestoreMp, int CooldownMs);

/// <summary>
/// Espaço de equipamento (campo <c>slot</c>; nomes no JSON em
/// <see cref="GameDataLoader.EquipmentSlotNames"/>, na ordem deste enum, que é
/// a ordem do design da base).
/// </summary>
public enum EquipmentSlot
{
    /// <summary><c>mao_principal</c>.</summary>
    MainHand,

    /// <summary><c>mao_secundaria</c>.</summary>
    OffHand,

    /// <summary><c>elmo</c>.</summary>
    Helmet,

    /// <summary><c>torso</c>.</summary>
    Chest,

    /// <summary><c>perna</c>.</summary>
    Legs,

    /// <summary><c>luva</c>.</summary>
    Gloves,

    /// <summary><c>bota</c>.</summary>
    Boots,

    /// <summary><c>capa</c>.</summary>
    Cloak,
}

/// <summary>
/// Bônus de atributo de um equipamento (campo <c>bonuses</c>; nomes no JSON
/// em <see cref="GameDataLoader.ItemBonusStatNames"/>). Atributo ausente vale 0.
/// Os bônus dos itens equipados são somados aos atributos pelo
/// <see cref="Valdren.Shared.Items.Equipment"/> (<c>TotalBonuses</c>).
/// </summary>
/// <param name="MaxHp">Vida máxima.</param>
/// <param name="MaxMp">Mana máxima.</param>
/// <param name="PhysicalAttack">Ataque físico.</param>
/// <param name="MagicAttack">Ataque mágico.</param>
/// <param name="PhysicalDefense">Defesa física.</param>
/// <param name="MagicDefense">Defesa mágica.</param>
public sealed record ItemBonuses(
    int MaxHp = 0,
    int MaxMp = 0,
    int PhysicalAttack = 0,
    int MagicAttack = 0,
    int PhysicalDefense = 0,
    int MagicDefense = 0);

/// <summary>
/// Como um equipamento aparece no boneco (campo <c>visual</c> de
/// <c>data/items.json</c>; ver <c>docs/tecnico/boneco-em-camadas.md</c>).
/// </summary>
/// <param name="Piece">Id da peça no catálogo <see cref="Valdren.Shared.Appearance.LpcPieces"/>.</param>
/// <param name="Modulate">Cor <c>#RRGGBB</c> multiplicada na peça, ou <c>null</c> (sem cor).</param>
public sealed record ItemVisual(string Piece, string? Modulate = null);

/// <summary>
/// Dados de equipamento de um item do tipo <c>equipamento</c>.
/// </summary>
/// <remarks>
/// A igualdade compara o conteúdo de <see cref="AllowedClasses"/> (em ordem),
/// não a referência da lista: dois equipamentos lidos do mesmo JSON são iguais.
/// </remarks>
/// <param name="Slot">Espaço de equipamento.</param>
/// <param name="AllowedClasses">Classes que podem usar (ids de <c>data/classes.json</c>), não vazia e sem repetição.</param>
/// <param name="RequiredLevel">Nível exigido (1 a 30).</param>
/// <param name="TwoHanded">Se ocupa as duas mãos (só na mão principal).</param>
/// <param name="Bonuses">Bônus de atributo.</param>
/// <param name="Visual">Peça desenhada no boneco (campo <c>visual</c>); <c>null</c> = a peça não aparece.</param>
public sealed record EquipmentData(
    EquipmentSlot Slot,
    IReadOnlyList<string> AllowedClasses,
    int RequiredLevel,
    bool TwoHanded,
    ItemBonuses Bonuses,
    ItemVisual? Visual = null)
{
    /// <summary>Igualdade pelo conteúdo, inclusive o da lista de classes.</summary>
    public bool Equals(EquipmentData? other) =>
        other is not null
        && Slot == other.Slot
        && RequiredLevel == other.RequiredLevel
        && TwoHanded == other.TwoHanded
        && Bonuses == other.Bonuses
        && Visual == other.Visual
        && AllowedClasses.SequenceEqual(other.AllowedClasses, StringComparer.Ordinal);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Slot);
        hash.Add(RequiredLevel);
        hash.Add(TwoHanded);
        hash.Add(Bonuses);
        hash.Add(Visual);
        foreach (var classId in AllowedClasses)
        {
            hash.Add(classId, StringComparer.Ordinal);
        }

        return hash.ToHashCode();
    }
}

/// <summary>
/// Um item, lido de <c>data/items.json</c> (ver
/// <c>docs/tecnico/formato-de-dados.md</c>).
/// </summary>
/// <param name="Id">Id fixo; é o que o banco grava.</param>
/// <param name="Name">Nome de exibição.</param>
/// <param name="Type">Tipo.</param>
/// <param name="Stackable">Se empilha.</param>
/// <param name="MaxStack">Pilha máxima: 1 se não empilha, pelo menos 2 se empilha.</param>
/// <param name="Equipment">Dados de equipamento; só em <see cref="ItemType.Equipment"/>, nulo nos outros.</param>
/// <param name="Consumable">Dados de consumível; só em <see cref="ItemType.Consumable"/>, nulo nos outros.</param>
public sealed record ItemData(
    string Id,
    string Name,
    ItemType Type,
    bool Stackable,
    int MaxStack,
    EquipmentData? Equipment = null,
    ConsumableData? Consumable = null);
