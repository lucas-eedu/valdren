using Valdren.Shared.Data;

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

    internal CharacterComposition(IReadOnlyList<ComposedLayer> layers, LpcPiece? weapon)
    {
        Layers = layers;
        Weapon = weapon;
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

    /// <summary>As camadas em ordem de desenho (de trás para a frente) na direção.</summary>
    public IReadOnlyList<ComposedLayer> For(SpriteFacing facing) => _ordered[facing];
}

/// <summary>
/// Montagem do boneco a partir da aparência (<c>EntityAppearance</c>): as 3
/// camadas base sempre e, para cada espaço com item que tem <c>visual</c> em
/// <c>data/items.json</c>, as camadas da peça com a cor de modulação.
/// </summary>
public static class CharacterLayers
{
    /// <summary>Quantos espaços de equipamento a aparência tem.</summary>
    public static readonly int SlotCount = Enum.GetValues<EquipmentSlot>().Length;

    /// <summary>
    /// Monta o boneco. Espaço vazio (<c>""</c>), id desconhecido, item sem
    /// <c>visual</c> ou peça de tipo que não serve no espaço não geram camada
    /// (o corpo aparece sem a peça). Lista com menos de 8 ids conta os espaços
    /// que faltam como vazios; ids além do oitavo são ignorados. Sem dados
    /// (<paramref name="data"/> nulo), só a base.
    /// </summary>
    /// <param name="appearanceIds">Ids dos itens na ordem de <see cref="EquipmentSlot"/>, ou <c>null</c>.</param>
    /// <param name="data">Dados do jogo, para achar o <c>visual</c> de cada item.</param>
    public static CharacterComposition Compose(IReadOnlyList<string?>? appearanceIds, GameData? data)
    {
        var layers = new List<ComposedLayer>();
        foreach (var piece in LpcPieces.Base)
        {
            layers.AddRange(piece.Layers.Select(l => new ComposedLayer(piece.Id, l, null)));
        }

        LpcPiece? weapon = null;
        var ids = appearanceIds ?? [];
        for (var i = 0; i < SlotCount && i < ids.Count; i++)
        {
            var slot = (EquipmentSlot)i;
            if (data is null
                || !data.TryGetItem(ids[i], out var item)
                || item.Equipment?.Visual is not { } visual
                || !LpcPieces.TryGet(visual.Piece, out var piece)
                || piece.Kind != LpcPieces.KindFor(slot))
            {
                continue;
            }

            layers.AddRange(piece.Layers.Select(l => new ComposedLayer(piece.Id, l, visual.Modulate)));
            if (slot == EquipmentSlot.MainHand)
            {
                weapon = piece;
            }
        }

        return new CharacterComposition(layers, weapon);
    }
}
