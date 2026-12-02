using System.Diagnostics.CodeAnalysis;
using Valdren.Shared.Data;

namespace Valdren.Shared.Appearance;

/// <summary>
/// Catálogo das peças LPC provisórias que o boneco usa. É o adaptador entre o
/// layout dos arquivos trazidos (que muda de peça para peça, principalmente
/// nas armas) e o boneco: para cada peça, o tipo, as camadas e a folha de
/// cada animação, com o caminho relativo a <c>client/assets/provisorio/lpc/</c>.
/// Sai quando a arte final entrar no formato de
/// <c>docs/tecnico/boneco-em-camadas.md</c>. Os arquivos e as dimensões são
/// conferidos pelos testes (<c>LpcPiecesTests</c>).
/// </summary>
public static class LpcPieces
{
    /// <summary>Corpo padrão. PROVISÓRIO (escolha de aparência fica para a criação).</summary>
    public const string DefaultBody = "body/bodies/male";

    /// <summary>Cabeça padrão. PROVISÓRIO.</summary>
    public const string DefaultHead = "head/heads/human/male";

    /// <summary>Cabelo padrão. PROVISÓRIO.</summary>
    public const string DefaultHair = "hair/plain/adult";

    private static readonly LpcPiece[] Catalog = [.. Build()];

    private static readonly Dictionary<string, LpcPiece> ById = Catalog.ToDictionary(p => p.Id, StringComparer.Ordinal);

    /// <summary>Todas as peças, na ordem do catálogo.</summary>
    public static IReadOnlyList<LpcPiece> All => Catalog;

    /// <summary>As peças base, sempre desenhadas: corpo, cabeça e cabelo.</summary>
    public static IReadOnlyList<LpcPiece> Base { get; } = [ById[DefaultBody], ById[DefaultHead], ById[DefaultHair]];

    /// <summary>Peça pelo id, com comparação exata; <c>false</c> para id desconhecido ou nulo.</summary>
    public static bool TryGet(string? id, [NotNullWhen(true)] out LpcPiece? piece)
    {
        if (id is not null && ById.TryGetValue(id, out var found))
        {
            piece = found;
            return true;
        }

        piece = null;
        return false;
    }

    /// <summary>O tipo de peça aceito em cada espaço de equipamento.</summary>
    public static LpcPieceKind KindFor(EquipmentSlot slot) => slot switch
    {
        EquipmentSlot.MainHand => LpcPieceKind.Weapon,
        EquipmentSlot.OffHand => LpcPieceKind.Shield,
        EquipmentSlot.Helmet => LpcPieceKind.Helmet,
        EquipmentSlot.Chest => LpcPieceKind.Torso,
        EquipmentSlot.Legs => LpcPieceKind.Legs,
        EquipmentSlot.Gloves => LpcPieceKind.Gloves,
        EquipmentSlot.Boots => LpcPieceKind.Feet,
        EquipmentSlot.Cloak => LpcPieceKind.Cape,
        _ => throw new ArgumentOutOfRangeException(nameof(slot), slot, null),
    };

    /// <summary>Nome do tipo nas mensagens de erro de <c>data/items.json</c>.</summary>
    public static string KindName(LpcPieceKind kind) => kind switch
    {
        LpcPieceKind.Body => "corpo",
        LpcPieceKind.Head => "cabeça",
        LpcPieceKind.Hair => "cabelo",
        LpcPieceKind.Legs => "perna",
        LpcPieceKind.Feet => "bota",
        LpcPieceKind.Torso => "torso",
        LpcPieceKind.Gloves => "luva",
        LpcPieceKind.Helmet => "elmo",
        LpcPieceKind.Cape => "capa",
        LpcPieceKind.Shield => "escudo",
        LpcPieceKind.Weapon => "arma",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };

    private static IEnumerable<LpcPiece> Build()
    {
        // Base.
        yield return Clothing(DefaultBody, LpcPieceKind.Body, LayerSlot.Body);
        yield return Clothing(DefaultHead, LpcPieceKind.Head, LayerSlot.Head);
        yield return Clothing(DefaultHair, LpcPieceKind.Hair, LayerSlot.Hair);

        // Roupas: <peça>/<animação>.png.
        yield return Clothing("torso/armour/leather/male", LpcPieceKind.Torso, LayerSlot.Torso);
        yield return Clothing("legs/pantaloons/male", LpcPieceKind.Legs, LayerSlot.Legs);
        yield return Clothing("feet/boots/basic/male", LpcPieceKind.Feet, LayerSlot.Feet);
        yield return Clothing("hat/helmet/kettle/adult", LpcPieceKind.Helmet, LayerSlot.Helmet);
        yield return Clothing("arms/hands/gloves/male", LpcPieceKind.Gloves, LayerSlot.Gloves);
        yield return Clothing("torso/chainmail/male", LpcPieceKind.Torso, LayerSlot.Torso);
        yield return Clothing("torso/armour/plate/male", LpcPieceKind.Torso, LayerSlot.Torso);
        yield return Clothing("legs/armour/plate/male", LpcPieceKind.Legs, LayerSlot.Legs);
        yield return Clothing("feet/armour/plate/male", LpcPieceKind.Feet, LayerSlot.Feet);
        yield return Clothing("arms/armour/plate/male", LpcPieceKind.Gloves, LayerSlot.Gloves);
        yield return Clothing("hat/helmet/greathelm/male", LpcPieceKind.Helmet, LayerSlot.Helmet);

        // Capa: parte de trás em bg/, da frente em fg/.
        yield return new LpcPiece(
            "cape/solid",
            LpcPieceKind.Cape,
            [
                AllAnimations(LayerSlot.CapeBack, a => $"cape/solid/bg/{Name(a)}.png"),
                AllAnimations(LayerSlot.CapeFront, a => $"cape/solid/fg/{Name(a)}.png"),
            ]);

        // Escudo: trás em bg/<animação>.png; frente na variante do corpo masculino.
        yield return new LpcPiece(
            "shield/crusader",
            LpcPieceKind.Shield,
            [
                AllAnimations(LayerSlot.ShieldBack, a => $"shield/crusader/bg/{Name(a)}.png"),
                AllAnimations(LayerSlot.ShieldFront, a => $"shield/crusader/fg/male/{Name(a)}/crusader.png"),
            ]);

        // Espada: andar e dano em universal/<animação>/{bg,fg}.png; golpe em
        // attack_slash/{bg,fg}.png, com quadro de 128. Sem estocada, tiro e magia.
        const string sword = "weapon/sword/arming";
        yield return new LpcPiece(
            sword,
            LpcPieceKind.Weapon,
            [
                Layer(
                    LayerSlot.WeaponBack,
                    Sheet(LpcAnimation.Walk, $"{sword}/universal/walk/bg.png"),
                    Sheet(LpcAnimation.Hurt, $"{sword}/universal/hurt/bg.png"),
                    Sheet(LpcAnimation.Slash, $"{sword}/attack_slash/bg.png", 128)),
                Layer(
                    LayerSlot.WeaponFront,
                    Sheet(LpcAnimation.Walk, $"{sword}/universal/walk/fg.png"),
                    Sheet(LpcAnimation.Hurt, $"{sword}/universal/hurt/fg.png"),
                    Sheet(LpcAnimation.Slash, $"{sword}/attack_slash/fg.png", 128)),
            ],
            WeaponKind.Sword);

        // Cajado: {background,foreground}/<animação>/simple.png. Sem golpe e tiro.
        const string staff = "weapon/magic/simple";
        LpcAnimation[] staffAnimations = [LpcAnimation.Walk, LpcAnimation.Hurt, LpcAnimation.Thrust, LpcAnimation.Spellcast];
        yield return new LpcPiece(
            staff,
            LpcPieceKind.Weapon,
            [
                Layer(
                    LayerSlot.WeaponBack,
                    [.. staffAnimations.Select(a => Sheet(a, $"{staff}/background/{Name(a)}/simple.png"))]),
                Layer(
                    LayerSlot.WeaponFront,
                    [.. staffAnimations.Select(a => Sheet(a, $"{staff}/foreground/{Name(a)}/simple.png"))]),
            ],
            WeaponKind.Staff);

        // Arco: só tiro e dano no material de licença aceita (some ao andar);
        // a flecha é uma camada a mais na frente, só no tiro.
        const string bow = "weapon/ranged/bow/normal";
        yield return new LpcPiece(
            bow,
            LpcPieceKind.Weapon,
            [
                Layer(
                    LayerSlot.WeaponBack,
                    Sheet(LpcAnimation.Shoot, $"{bow}/universal/background/shoot.png"),
                    Sheet(LpcAnimation.Hurt, $"{bow}/universal/background/hurt.png")),
                Layer(
                    LayerSlot.WeaponFront,
                    Sheet(LpcAnimation.Shoot, $"{bow}/universal/foreground/shoot.png"),
                    Sheet(LpcAnimation.Hurt, $"{bow}/universal/foreground/hurt.png")),
                Layer(
                    LayerSlot.WeaponFront,
                    Sheet(LpcAnimation.Shoot, "weapon/ranged/bow/arrow/shoot/arrow.png")),
            ],
            WeaponKind.Bow);
    }

    private static string Name(LpcAnimation animation) => CharacterAnimations.SheetName(animation);

    /// <summary>Folha com os quadros e as linhas padrão do LPC para a animação.</summary>
    private static (LpcAnimation Animation, LpcSheet Sheet) Sheet(
        LpcAnimation animation, string path, int frameSize = LpcSheet.BaseFrameSize) =>
        (animation, new LpcSheet(
            path, frameSize, CharacterAnimations.StandardFrames(animation), CharacterAnimations.StandardRows(animation)));

    /// <summary>Peça de uma camada só, com as 6 animações em <c>&lt;peça&gt;/&lt;animação&gt;.png</c>.</summary>
    private static LpcPiece Clothing(string id, LpcPieceKind kind, LayerSlot slot) =>
        new(id, kind, [AllAnimations(slot, a => $"{id}/{Name(a)}.png")]);

    private static LpcLayer AllAnimations(LayerSlot slot, Func<LpcAnimation, string> path) =>
        Layer(slot, [.. CharacterAnimations.All.Select(a => Sheet(a, path(a)))]);

    private static LpcLayer Layer(LayerSlot slot, params (LpcAnimation Animation, LpcSheet Sheet)[] sheets)
    {
        var byAnimation = new Dictionary<LpcAnimation, LpcSheet>();
        foreach (var (animation, sheet) in sheets)
        {
            byAnimation.Add(animation, sheet);
        }

        return new LpcLayer(slot, byAnimation);
    }
}
