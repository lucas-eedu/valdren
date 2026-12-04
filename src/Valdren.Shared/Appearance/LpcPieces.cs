using System.Diagnostics.CodeAnalysis;
using Valdren.Shared.Data;

namespace Valdren.Shared.Appearance;

/// <summary>
/// Catálogo das peças LPC provisórias que o boneco usa. É o adaptador entre o
/// layout dos arquivos trazidos (que muda de peça para peça, principalmente
/// nas armas) e o boneco: para cada peça, o tipo, as camadas e a folha de
/// cada animação, com o caminho relativo a <c>client/assets/provisorio/lpc/</c>.
/// A folha <c>sit</c> (pose sentada, #272) só entra nas peças que têm o
/// arquivo: corpo, cabeça e cabelo de <c>aparencia/</c> e as roupas de
/// <c>PiecesWithSit</c>; capa, escudo, armas e peças dos monstros não a têm.
/// Sai quando a arte final entrar no formato de
/// <c>docs/tecnico/boneco-em-camadas.md</c>. Os arquivos e as dimensões são
/// conferidos pelos testes (<c>LpcPiecesTests</c>).
/// </summary>
public static class LpcPieces
{
    /// <summary>
    /// Corpo padrão, usado sem dados ou quando a pasta da aparência não tem
    /// peça. PROVISÓRIO: é o corpo de <see cref="CharacterLookDefaults.Look"/>.
    /// </summary>
    public const string DefaultBody = AppearancePaths.Root + "/corpo/male/light";

    /// <summary>Cabeça padrão. PROVISÓRIO: a de <see cref="CharacterLookDefaults.Look"/>.</summary>
    public const string DefaultHead = AppearancePaths.Root + "/cabeca/male/light";

    /// <summary>Cabelo padrão. PROVISÓRIO: o de <see cref="CharacterLookDefaults.Look"/>.</summary>
    public const string DefaultHair = AppearancePaths.Root + "/cabelo/plain/chestnut";

    /// <summary>
    /// Valores <c>lpc</c> de gênero com pasta de aparência (os de
    /// <c>data/appearance.json</c> e de <c>docs/arte/licencas.md</c>, seção
    /// "LPC — camadas de aparência").
    /// </summary>
    public static readonly IReadOnlyList<string> AppearanceGenders = ["male", "female"];

    /// <summary>Valores <c>lpc</c> de tom de pele com pasta de aparência.</summary>
    public static readonly IReadOnlyList<string> AppearanceSkinTones = ["light", "olive", "taupe", "brown"];

    /// <summary>Valores <c>lpc</c> de penteado com pasta de aparência.</summary>
    public static readonly IReadOnlyList<string> AppearanceHairstyles =
        ["plain", "long_straight", "buzzcut", "bob", "curly_short", "page"];

    /// <summary>Valores <c>lpc</c> de cor do cabelo com pasta de aparência.</summary>
    public static readonly IReadOnlyList<string> AppearanceHairColors =
        ["black", "dark_brown", "chestnut", "blonde", "redhead", "gray"];

    /// <summary>
    /// Variante de cada peça de roupa para o corpo feminino (<c>lpc</c>
    /// <c>female</c>): torso <c>male</c>→<c>female</c>; perna, bota, luva e
    /// braço <c>male</c>→<c>thin</c>; elmo grande <c>male</c>→<c>female</c>.
    /// Peças fora da tabela (elmo de ferro, capa, armas e escudo) servem como
    /// estão. PROVISÓRIO (ver <c>docs/design/2026-12-02-valores-provisorios-boneco.md</c>).
    /// </summary>
    private static readonly Dictionary<string, string> FemaleVariants = new(StringComparer.Ordinal)
    {
        ["torso/armour/leather/male"] = "torso/armour/leather/female",
        ["torso/chainmail/male"] = "torso/chainmail/female",
        ["torso/armour/plate/male"] = "torso/armour/plate/female",
        ["legs/pantaloons/male"] = "legs/pantaloons/thin",
        ["legs/armour/plate/male"] = "legs/armour/plate/thin",
        ["feet/boots/basic/male"] = "feet/boots/basic/thin",
        ["feet/armour/plate/male"] = "feet/armour/plate/thin",
        ["arms/hands/gloves/male"] = "arms/hands/gloves/thin",
        ["arms/armour/plate/male"] = "arms/armour/plate/thin",
        ["hat/helmet/greathelm/male"] = "hat/helmet/greathelm/female",
    };

    /// <summary>
    /// Roupas com <c>sit.png</c> (#258). Junto com as peças de
    /// <see cref="AppearancePaths.Root"/>, são as únicas que ganham a folha
    /// <c>sit</c>: as outras não têm o arquivo.
    /// </summary>
    private static readonly HashSet<string> PiecesWithSit = new(StringComparer.Ordinal)
    {
        "torso/armour/leather/male",
        "torso/armour/leather/female",
        "legs/pantaloons/male",
        "legs/pantaloons/thin",
        "feet/boots/basic/male",
        "feet/boots/basic/thin",
        "hat/helmet/kettle/adult",
        "arms/hands/gloves/male",
        "arms/hands/gloves/thin",
        "torso/chainmail/male",
        "torso/chainmail/female",
        "torso/armour/plate/male",
        "torso/armour/plate/female",
        "legs/armour/plate/male",
        "legs/armour/plate/thin",
        "feet/armour/plate/male",
        "feet/armour/plate/thin",
        "arms/armour/plate/male",
        "arms/armour/plate/thin",
        "hat/helmet/greathelm/male",
        "hat/helmet/greathelm/female",
    };

    private static readonly LpcPiece[] Catalog = [.. Build()];

    private static readonly Dictionary<string, LpcPiece> ById = Catalog.ToDictionary(p => p.Id, StringComparer.Ordinal);

    /// <summary>Todas as peças, na ordem do catálogo.</summary>
    public static IReadOnlyList<LpcPiece> All => Catalog;

    /// <summary>As peças base padrão: corpo, cabeça e cabelo de <see cref="CharacterLookDefaults.Look"/>.</summary>
    public static IReadOnlyList<LpcPiece> Base { get; } = [ById[DefaultBody], ById[DefaultHead], ById[DefaultHair]];

    /// <summary>Os pares (peça masculina, variante feminina) do catálogo.</summary>
    public static IReadOnlyDictionary<string, string> FemaleVariantIds => FemaleVariants;

    /// <summary>
    /// A peça a desenhar no corpo <paramref name="bodyLpc"/> (o valor
    /// <c>lpc</c> do gênero): com <c>female</c>, a variante feminina da peça,
    /// quando existe; senão, a própria peça.
    /// </summary>
    public static LpcPiece VariantFor(LpcPiece piece, string? bodyLpc)
    {
        ArgumentNullException.ThrowIfNull(piece);
        return bodyLpc == "female"
            && FemaleVariants.TryGetValue(piece.Id, out var variantId)
            && ById.TryGetValue(variantId, out var variant)
            ? variant
            : piece;
    }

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
        // Aparência (#164): aparencia/{corpo,cabeca}/<gênero>/<pele> e
        // aparencia/cabelo/<penteado>/<cor>, com <animação>.png.
        foreach (var gender in AppearanceGenders)
        {
            foreach (var skin in AppearanceSkinTones)
            {
                yield return Clothing($"{AppearancePaths.Root}/corpo/{gender}/{skin}", LpcPieceKind.Body, LayerSlot.Body);
            }
        }

        foreach (var gender in AppearanceGenders)
        {
            foreach (var skin in AppearanceSkinTones)
            {
                yield return Clothing($"{AppearancePaths.Root}/cabeca/{gender}/{skin}", LpcPieceKind.Head, LayerSlot.Head);
            }
        }

        foreach (var style in AppearanceHairstyles)
        {
            foreach (var color in AppearanceHairColors)
            {
                yield return Clothing($"{AppearancePaths.Root}/cabelo/{style}/{color}", LpcPieceKind.Hair, LayerSlot.Hair);
            }
        }

        // Roupas: <peça>/<animação>.png. Variantes do corpo feminino logo depois
        // da masculina (ver FemaleVariants). Os elmos escondem o cabelo.
        yield return Clothing("torso/armour/leather/male", LpcPieceKind.Torso, LayerSlot.Torso);
        yield return Clothing("torso/armour/leather/female", LpcPieceKind.Torso, LayerSlot.Torso);
        yield return Clothing("legs/pantaloons/male", LpcPieceKind.Legs, LayerSlot.Legs);
        yield return Clothing("legs/pantaloons/thin", LpcPieceKind.Legs, LayerSlot.Legs);
        yield return Clothing("feet/boots/basic/male", LpcPieceKind.Feet, LayerSlot.Feet);
        yield return Clothing("feet/boots/basic/thin", LpcPieceKind.Feet, LayerSlot.Feet);
        yield return Clothing("hat/helmet/kettle/adult", LpcPieceKind.Helmet, LayerSlot.Helmet) with { HidesHair = true };
        yield return Clothing("arms/hands/gloves/male", LpcPieceKind.Gloves, LayerSlot.Gloves);
        yield return Clothing("arms/hands/gloves/thin", LpcPieceKind.Gloves, LayerSlot.Gloves);
        yield return Clothing("torso/chainmail/male", LpcPieceKind.Torso, LayerSlot.Torso);
        yield return Clothing("torso/chainmail/female", LpcPieceKind.Torso, LayerSlot.Torso);
        yield return Clothing("torso/armour/plate/male", LpcPieceKind.Torso, LayerSlot.Torso);
        yield return Clothing("torso/armour/plate/female", LpcPieceKind.Torso, LayerSlot.Torso);
        yield return Clothing("legs/armour/plate/male", LpcPieceKind.Legs, LayerSlot.Legs);
        yield return Clothing("legs/armour/plate/thin", LpcPieceKind.Legs, LayerSlot.Legs);
        yield return Clothing("feet/armour/plate/male", LpcPieceKind.Feet, LayerSlot.Feet);
        yield return Clothing("feet/armour/plate/thin", LpcPieceKind.Feet, LayerSlot.Feet);
        yield return Clothing("arms/armour/plate/male", LpcPieceKind.Gloves, LayerSlot.Gloves);
        yield return Clothing("arms/armour/plate/thin", LpcPieceKind.Gloves, LayerSlot.Gloves);
        yield return Clothing("hat/helmet/greathelm/male", LpcPieceKind.Helmet, LayerSlot.Helmet) with { HidesHair = true };
        yield return Clothing("hat/helmet/greathelm/female", LpcPieceKind.Helmet, LayerSlot.Helmet) with { HidesHair = true };

        // Capa: parte de trás em bg/, da frente em fg/.
        yield return new LpcPiece(
            "cape/solid",
            LpcPieceKind.Cape,
            [
                AllAnimations(LayerSlot.CapeBack, a => $"cape/solid/bg/{Name(a)}.png"),
                AllAnimations(LayerSlot.CapeFront, a => $"cape/solid/fg/{Name(a)}.png"),
            ]);

        // Escudo: trás em bg/<animação>.png; frente na variante do corpo masculino,
        // usada também no feminino. PROVISÓRIO: a pasta fg/female/ existe, mas
        // ainda não entrou no catálogo (ver docs/tecnico/boneco-em-camadas.md).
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

        // Peças dos monstros (#226, #271). Não são opções de aparência do
        // jogador (AppearancePaths e data/appearance.json não as citam) nem
        // têm variante feminina; os chapéus de pano não escondem o cabelo.
        // Esqueleto: <animação>.png. Zumbi: <animação>/zombie.png.
        yield return Clothing("body/bodies/skeleton", LpcPieceKind.Body, LayerSlot.Body);
        const string zombie = "body/bodies/zombie";
        yield return new LpcPiece(
            zombie,
            LpcPieceKind.Body,
            [AllAnimations(LayerSlot.Body, a => $"{zombie}/{Name(a)}/zombie.png")]);
        yield return Clothing("head/heads/skeleton/adult", LpcPieceKind.Head, LayerSlot.Head);
        yield return Clothing("head/heads/zombie/adult", LpcPieceKind.Head, LayerSlot.Head);
        yield return Clothing("hat/cloth/bandana/adult", LpcPieceKind.Helmet, LayerSlot.Helmet);
        yield return Clothing("hat/cloth/hood/adult", LpcPieceKind.Helmet, LayerSlot.Helmet);
        yield return Clothing("torso/clothes/longsleeve/longsleeve/male", LpcPieceKind.Torso, LayerSlot.Torso);

        // Adaga: trás em behind/<animação>/dagger.png (andar e golpe); frente em
        // <animação>/dagger.png (andar, golpe, estocada e dano). Tipo espada:
        // golpeia no ataque e na skill.
        const string dagger = "weapon/sword/dagger";
        LpcAnimation[] daggerBack = [LpcAnimation.Walk, LpcAnimation.Slash];
        LpcAnimation[] daggerFront = [LpcAnimation.Walk, LpcAnimation.Slash, LpcAnimation.Thrust, LpcAnimation.Hurt];
        yield return new LpcPiece(
            dagger,
            LpcPieceKind.Weapon,
            [
                Layer(LayerSlot.WeaponBack, [.. daggerBack.Select(a => Sheet(a, $"{dagger}/behind/{Name(a)}/dagger.png"))]),
                Layer(LayerSlot.WeaponFront, [.. daggerFront.Select(a => Sheet(a, $"{dagger}/{Name(a)}/dagger.png"))]),
            ],
            WeaponKind.Sword);

        // Maça: andar e dano atrás em universal_behind/<animação>/mace.png e na
        // frente em <animação>/mace.png; golpe em attack_slash/{behind/,}mace.png,
        // com quadro de 192. A folha de estocada da maça fica de fora: não tem
        // crédito no LPC, e a maça não usa a estocada.
        const string mace = "weapon/blunt/mace";
        yield return new LpcPiece(
            mace,
            LpcPieceKind.Weapon,
            [
                Layer(
                    LayerSlot.WeaponBack,
                    Sheet(LpcAnimation.Walk, $"{mace}/universal_behind/walk/mace.png"),
                    Sheet(LpcAnimation.Hurt, $"{mace}/universal_behind/hurt/mace.png"),
                    Sheet(LpcAnimation.Slash, $"{mace}/attack_slash/behind/mace.png", 192)),
                Layer(
                    LayerSlot.WeaponFront,
                    Sheet(LpcAnimation.Walk, $"{mace}/walk/mace.png"),
                    Sheet(LpcAnimation.Hurt, $"{mace}/hurt/mace.png"),
                    Sheet(LpcAnimation.Slash, $"{mace}/attack_slash/mace.png", 192)),
            ],
            WeaponKind.Mace);

        // Besta: {background,foreground}/<animação>/crossbow.png. Dispara com a
        // pose de estocada do corpo, por isso é do tipo lança (estoca no ataque
        // e na skill).
        const string crossbow = "weapon/ranged/crossbow";
        LpcAnimation[] crossbowAnimations = [LpcAnimation.Walk, LpcAnimation.Thrust, LpcAnimation.Hurt];
        yield return new LpcPiece(
            crossbow,
            LpcPieceKind.Weapon,
            [
                Layer(
                    LayerSlot.WeaponBack,
                    [.. crossbowAnimations.Select(a => Sheet(a, $"{crossbow}/background/{Name(a)}/crossbow.png"))]),
                Layer(
                    LayerSlot.WeaponFront,
                    [.. crossbowAnimations.Select(a => Sheet(a, $"{crossbow}/foreground/{Name(a)}/crossbow.png"))]),
            ],
            WeaponKind.Spear);
    }

    private static string Name(LpcAnimation animation) => CharacterAnimations.SheetName(animation);

    /// <summary>Folha com os quadros e as linhas padrão do LPC para a animação.</summary>
    private static (LpcAnimation Animation, LpcSheet Sheet) Sheet(
        LpcAnimation animation, string path, int frameSize = LpcSheet.BaseFrameSize) =>
        (animation, new LpcSheet(
            path, frameSize, CharacterAnimations.StandardFrames(animation), CharacterAnimations.StandardRows(animation)));

    /// <summary>
    /// Peça de uma camada só, com as 6 animações em
    /// <c>&lt;peça&gt;/&lt;animação&gt;.png</c> e, quando tem o arquivo
    /// (<see cref="HasSitSheet"/>), a <c>sit</c> em <c>&lt;peça&gt;/sit.png</c>.
    /// </summary>
    private static LpcPiece Clothing(string id, LpcPieceKind kind, LayerSlot slot)
    {
        var sheets = CharacterAnimations.All.Select(a => Sheet(a, $"{id}/{Name(a)}.png")).ToList();
        if (HasSitSheet(id))
        {
            sheets.Add(Sheet(LpcAnimation.Sit, $"{id}/sit.png"));
        }

        return new(id, kind, [Layer(slot, [.. sheets])]);
    }

    /// <summary>Se a peça tem <c>sit.png</c>: as de <c>aparencia/</c> e as de <see cref="PiecesWithSit"/>.</summary>
    private static bool HasSitSheet(string id) =>
        PiecesWithSit.Contains(id) || id.StartsWith(AppearancePaths.Root + "/", StringComparison.Ordinal);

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
