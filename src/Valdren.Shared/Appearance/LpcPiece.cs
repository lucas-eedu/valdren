namespace Valdren.Shared.Appearance;

/// <summary>Tipo de uma peça do boneco.</summary>
public enum LpcPieceKind
{
    /// <summary>Corpo (base).</summary>
    Body,

    /// <summary>Cabeça (base).</summary>
    Head,

    /// <summary>Cabelo (base).</summary>
    Hair,

    /// <summary>Calça (espaço <c>perna</c>).</summary>
    Legs,

    /// <summary>Botas (espaço <c>bota</c>).</summary>
    Feet,

    /// <summary>Roupa do torso (espaço <c>torso</c>).</summary>
    Torso,

    /// <summary>Luvas (espaço <c>luva</c>).</summary>
    Gloves,

    /// <summary>Elmo (espaço <c>elmo</c>).</summary>
    Helmet,

    /// <summary>Capa (espaço <c>capa</c>).</summary>
    Cape,

    /// <summary>Escudo (espaço <c>mao_secundaria</c>).</summary>
    Shield,

    /// <summary>Arma (espaço <c>mao_principal</c>).</summary>
    Weapon,
}

/// <summary>Tipo de arma, que escolhe a animação do ataque (ver <see cref="AttackAnimations"/>).</summary>
public enum WeaponKind
{
    /// <summary>Espada.</summary>
    Sword,

    /// <summary>Maça.</summary>
    Mace,

    /// <summary>Lança.</summary>
    Spear,

    /// <summary>Arco.</summary>
    Bow,

    /// <summary>Cajado ou cetro.</summary>
    Staff,
}

/// <summary>
/// Uma camada de uma peça: a posição na pilha e a folha de cada animação.
/// Animação sem folha esconde a camada enquanto ela toca.
/// </summary>
/// <param name="Slot">Posição na pilha do boneco.</param>
/// <param name="Sheets">Folha por animação.</param>
public sealed record LpcLayer(LayerSlot Slot, IReadOnlyDictionary<LpcAnimation, LpcSheet> Sheets)
{
    /// <summary>A folha da animação, ou <c>null</c> quando a camada não aparece nela.</summary>
    public LpcSheet? SheetFor(LpcAnimation animation) => Sheets.TryGetValue(animation, out var sheet) ? sheet : null;
}

/// <summary>
/// Uma peça do catálogo LPC: o id (a pasta da peça relativa a
/// <c>client/assets/provisorio/lpc/</c>), o tipo e as camadas, em ordem
/// (dentro da mesma posição, a primeira fica atrás).
/// </summary>
/// <param name="Id">Id da peça: a pasta, por exemplo <c>torso/armour/leather/male</c>.</param>
/// <param name="Kind">Tipo da peça.</param>
/// <param name="Layers">Camadas.</param>
/// <param name="Weapon">Tipo de arma, só nas peças <see cref="LpcPieceKind.Weapon"/>.</param>
public sealed record LpcPiece(string Id, LpcPieceKind Kind, IReadOnlyList<LpcLayer> Layers, WeaponKind? Weapon = null)
{
    /// <summary>
    /// Se a peça esconde o cabelo quando desenhada (elmos que cobrem a cabeça).
    /// PROVISÓRIO: sem a variante curta de cabelo do LPC no repositório, o
    /// cabelo some sob o elmo (ver <c>docs/design/2026-12-02-valores-provisorios-boneco.md</c>).
    /// </summary>
    public bool HidesHair { get; init; }

    /// <summary>Animação do ataque básico com esta peça (só arma; ver <see cref="AttackAnimations"/>).</summary>
    public CharacterAnimation BasicAttack => AttackAnimations.For(this, isSkill: false);

    /// <summary>Animação da skill com esta peça (só arma; ver <see cref="AttackAnimations"/>).</summary>
    public CharacterAnimation SkillAttack => AttackAnimations.For(this, isSkill: true);

    /// <summary>Se é peça de roupa (nem arma, nem escudo): precisa das 6 animações.</summary>
    public bool IsClothing => Kind is not (LpcPieceKind.Weapon or LpcPieceKind.Shield);

    /// <summary>Todas as folhas da peça, camada por camada.</summary>
    public IEnumerable<LpcSheet> AllSheets => Layers.SelectMany(l => l.Sheets.Values);
}
