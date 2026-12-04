using Valdren.Shared.Data;
using Valdren.Shared.Messages;

namespace Valdren.Shared.Appearance;

/// <summary>Uma camada do boneco montado: a peça, a camada dela e a cor de modulação.</summary>
/// <param name="PieceId">Id da peça no <see cref="LpcPieces"/>.</param>
/// <param name="Layer">Camada da peça.</param>
/// <param name="Modulate">Cor <c>#RRGGBB</c> multiplicada na camada, ou <c>null</c> (sem cor).</param>
public sealed record ComposedLayer(string PieceId, LpcLayer Layer, string? Modulate)
{
    /// <summary>Posição da camada na pilha.</summary>
    public LayerSlot Slot => Layer.Slot;
}

/// <summary>O boneco montado: as camadas e a arma equipada (que escolhe a animação de ataque).</summary>
public sealed class CharacterComposition
{
    private readonly Dictionary<SpriteFacing, IReadOnlyList<ComposedLayer>> _ordered = new();

    internal CharacterComposition(IReadOnlyList<ComposedLayer> layers, LpcPiece? weapon, CharacterLook look)
    {
        Layers = layers;
        Weapon = weapon;
        Look = look;
        foreach (var facing in Enum.GetValues<SpriteFacing>())
        {
            // OrderBy é estável: dentro da mesma posição, vale a ordem da peça.
            _ordered[facing] = layers.OrderBy(l => LayerOrder.IndexOf(facing, l.Slot)).ToArray();
        }
    }

    /// <summary>As camadas, na ordem de montagem (base, depois os espaços na ordem de <see cref="EquipmentSlot"/>).</summary>
    public IReadOnlyList<ComposedLayer> Layers { get; }

    /// <summary>A peça da arma na mão principal, ou <c>null</c> sem arma desenhada.</summary>
    public LpcPiece? Weapon { get; }

    /// <summary>A aparência usada, já saneada (id inválido trocado pelo padrão da opção).</summary>
    public CharacterLook Look { get; }

    /// <summary>As camadas em ordem de desenho (de trás para a frente) na direção.</summary>
    public IReadOnlyList<ComposedLayer> For(SpriteFacing facing) => _ordered[facing];

    /// <summary>
    /// As camadas que aparecem na animação: as de <see cref="For"/>, na mesma
    /// ordem, que têm folha para ela. Camada sem a folha (por exemplo capa,
    /// escudo e armas na <c>sit</c>) fica oculta.
    /// </summary>
    /// <param name="facing">Direção.</param>
    /// <param name="animation">Animação.</param>
    public IReadOnlyList<ComposedLayer> Visible(SpriteFacing facing, CharacterAnimation animation)
    {
        var sheet = CharacterAnimations.SheetFor(animation);
        return _ordered[facing].Where(l => l.Layer.SheetFor(sheet) is not null).ToArray();
    }
}

/// <summary>
/// Montagem do boneco a partir da aparência (<c>EntityAppearance</c>): corpo,
/// cabeça e cabelo da aparência escolhida (<see cref="CharacterLook"/>) e,
/// para cada espaço com item que tem <c>visual</c> em <c>data/items.json</c>,
/// as camadas da peça (na variante do corpo) com a cor de modulação.
/// </summary>
public static class CharacterLayers
{
    /// <summary>Quantos espaços de equipamento a aparência tem.</summary>
    public static readonly int SlotCount = Enum.GetValues<EquipmentSlot>().Length;

    /// <summary>Monta o boneco com a aparência padrão (atalho de <see cref="Compose(IReadOnlyList{string}, CharacterLook, GameData)"/> sem aparência).</summary>
    /// <param name="appearanceIds">Ids dos itens na ordem de <see cref="EquipmentSlot"/>, ou <c>null</c>.</param>
    /// <param name="data">Dados do jogo, para achar o <c>visual</c> de cada item.</param>
    public static CharacterComposition Compose(IReadOnlyList<string?>? appearanceIds, GameData? data) =>
        Compose(appearanceIds, look: null, data);

    /// <summary>
    /// Monta o boneco, nesta ordem: corpo, cabeça, cabelo e os espaços na
    /// ordem de <see cref="EquipmentSlot"/> (a ordem de desenho é a de
    /// <see cref="LayerOrder"/>). A aparência passa por
    /// <see cref="CharacterLooks.Sanitize"/>: nula vira
    /// <see cref="CharacterLookDefaults.Look"/>, id desconhecido vira o padrão
    /// da opção. Pasta sem peça no catálogo usa a peça padrão do tipo. Espaço
    /// vazio (<c>""</c>), id desconhecido, item sem <c>visual</c> ou peça de
    /// tipo que não serve no espaço não geram camada. Lista com menos de 8 ids
    /// conta os espaços que faltam como vazios; ids além do oitavo são
    /// ignorados. No corpo feminino, cada peça vira a variante dele
    /// (<see cref="LpcPieces.VariantFor"/>); peça com
    /// <see cref="LpcPiece.HidesHair"/> tira o cabelo. Sem dados
    /// (<paramref name="data"/> nulo), só as peças base padrão.
    /// </summary>
    /// <param name="appearanceIds">Ids dos itens na ordem de <see cref="EquipmentSlot"/>, ou <c>null</c>.</param>
    /// <param name="look">Aparência do personagem, ou <c>null</c> (a padrão).</param>
    /// <param name="data">Dados do jogo, para achar o <c>visual</c> de cada item e as pastas da aparência.</param>
    public static CharacterComposition Compose(IReadOnlyList<string?>? appearanceIds, CharacterLook? look, GameData? data)
    {
        var equipment = new List<(LpcPiece Piece, string? Modulate)>();
        var ids = appearanceIds ?? [];
        for (var i = 0; i < SlotCount && i < ids.Count; i++)
        {
            var slot = (EquipmentSlot)i;
            if (data is null
                || !data.TryGetItem(ids[i], out var item)
                || item.Equipment?.Visual is not { } visual
                || !LpcPieces.TryGet(visual.Piece, out var listed)
                || listed.Kind != LpcPieces.KindFor(slot))
            {
                continue;
            }

            equipment.Add((listed, visual.Modulate));
        }

        return Assemble(look, data, equipment);
    }

    /// <summary>
    /// Monta o boneco de um NPC (campo <c>appearance</c> de
    /// <c>data/npcs.json</c>), com a mesma lógica do jogador: o look passa
    /// por <see cref="CharacterLooks.Sanitize"/>; corpo, cabeça e cabelo do
    /// look; depois as peças na ordem dos espaços de
    /// <see cref="EquipmentSlot"/> (pelo tipo de cada uma, via
    /// <see cref="LpcPieces.KindFor"/>), não na ordem do arquivo. Cada peça
    /// vira a variante do corpo (<see cref="LpcPieces.VariantFor"/>); peça
    /// com <see cref="LpcPiece.HidesHair"/> tira o cabelo; a arma vira
    /// <see cref="CharacterComposition.Weapon"/>. Peça desconhecida, de tipo
    /// base (corpo, cabeça ou cabelo) ou de tipo já usado é ignorada, sem
    /// lançar. Sem dados (<paramref name="data"/> nulo), o look é o padrão e
    /// as peças entram sem variante.
    /// </summary>
    /// <param name="appearance">Aparência do NPC.</param>
    /// <param name="data">Dados do jogo, para as pastas da aparência.</param>
    public static CharacterComposition ComposeNpc(NpcAppearance appearance, GameData? data)
    {
        ArgumentNullException.ThrowIfNull(appearance);

        var byKind = new Dictionary<LpcPieceKind, (LpcPiece Piece, string? Modulate)>();
        foreach (var entry in appearance.Pieces)
        {
            if (entry is not null && LpcPieces.TryGet(entry.PieceId, out var listed))
            {
                byKind.TryAdd(listed.Kind, (listed, entry.Modulate));
            }
        }

        var equipment = new List<(LpcPiece Piece, string? Modulate)>();
        foreach (var slot in Enum.GetValues<EquipmentSlot>())
        {
            if (byKind.TryGetValue(LpcPieces.KindFor(slot), out var found))
            {
                equipment.Add(found);
            }
        }

        return Assemble(appearance.Look, data, equipment);
    }

    /// <summary>
    /// A montagem comum: corpo, cabeça e cabelo do look saneado e, em
    /// seguida, as peças dadas (já na ordem dos espaços), cada uma na
    /// variante do corpo.
    /// </summary>
    private static CharacterComposition Assemble(
        CharacterLook? look, GameData? data, IReadOnlyList<(LpcPiece Piece, string? Modulate)> pieces)
    {
        CharacterLook saneLook;
        LpcPiece body;
        LpcPiece head;
        LpcPiece hair;
        string? bodyLpc;
        if (data is null)
        {
            saneLook = CharacterLookDefaults.Look;
            body = Piece(LpcPieces.DefaultBody);
            head = Piece(LpcPieces.DefaultHead);
            hair = Piece(LpcPieces.DefaultHair);
            bodyLpc = null;
        }
        else
        {
            saneLook = CharacterLooks.Sanitize(look, data, out _);
            body = PieceOrDefault(AppearancePaths.Body(saneLook, data), LpcPieceKind.Body, LpcPieces.DefaultBody);
            head = PieceOrDefault(AppearancePaths.Head(saneLook, data), LpcPieceKind.Head, LpcPieces.DefaultHead);
            hair = PieceOrDefault(AppearancePaths.Hair(saneLook, data), LpcPieceKind.Hair, LpcPieces.DefaultHair);
            bodyLpc = data.TryGetAppearance(saneLook.GenderId, out var gender) ? gender.Lpc : null;
        }

        var equipment = new List<ComposedLayer>();
        LpcPiece? weapon = null;
        var hidesHair = false;
        foreach (var (listed, modulate) in pieces)
        {
            var piece = LpcPieces.VariantFor(listed, bodyLpc);
            equipment.AddRange(piece.Layers.Select(l => new ComposedLayer(piece.Id, l, modulate)));
            hidesHair |= piece.HidesHair;
            if (piece.Kind == LpcPieceKind.Weapon)
            {
                weapon = piece;
            }
        }

        var layers = new List<ComposedLayer>();
        AddBase(layers, body);
        AddBase(layers, head);
        if (!hidesHair)
        {
            AddBase(layers, hair);
        }

        layers.AddRange(equipment);
        return new CharacterComposition(layers, weapon, saneLook);
    }

    private static void AddBase(List<ComposedLayer> layers, LpcPiece piece) =>
        layers.AddRange(piece.Layers.Select(l => new ComposedLayer(piece.Id, l, null)));

    private static LpcPiece Piece(string id) =>
        LpcPieces.TryGet(id, out var piece)
            ? piece
            : throw new InvalidOperationException($"peça padrão {id} fora do catálogo");

    private static LpcPiece PieceOrDefault(string? folder, LpcPieceKind kind, string fallback) =>
        LpcPieces.TryGet(folder, out var piece) && piece.Kind == kind ? piece : Piece(fallback);
}
