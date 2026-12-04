using Valdren.Shared.Data;

namespace Valdren.Shared.Appearance;

/// <summary>
/// Montagem do boneco em camadas de um monstro (forma em camadas do campo
/// <c>appearance</c> de <c>data/monsters.json</c>). Diferente do jogador e
/// do NPC: o corpo e a cabeça vêm direto do catálogo (esqueleto e zumbi não
/// são opções de aparência), não há cabelo nem variante feminina, e as
/// peças entram na ordem do arquivo, podendo repetir o tipo (camisa por
/// baixo do gibão).
/// </summary>
public static class MonsterLayers
{
    /// <summary>
    /// Monta o boneco: corpo, cabeça e depois as peças na ordem do arquivo,
    /// cada uma com o <c>modulate</c> dela. A ordem de desenho é a de
    /// <see cref="LayerOrder"/>; dentro da mesma posição vale a ordem do
    /// arquivo. Peça desconhecida, ou de corpo, cabeça ou cabelo, é ignorada
    /// sem lançar; a última peça de arma vira <see cref="CharacterComposition.Weapon"/>.
    /// Devolve <c>null</c> (o cliente cai no círculo) quando a aparência não
    /// é em camadas ou quando o corpo ou a cabeça não existem no catálogo ou
    /// são do tipo errado.
    /// </summary>
    /// <param name="appearance">Aparência do monstro.</param>
    public static CharacterComposition? Compose(MonsterAppearance appearance)
    {
        ArgumentNullException.ThrowIfNull(appearance);
        if (!appearance.IsLayered
            || !LpcPieces.TryGet(appearance.Body, out var body)
            || body.Kind != LpcPieceKind.Body
            || !LpcPieces.TryGet(appearance.Head, out var head)
            || head.Kind != LpcPieceKind.Head)
        {
            return null;
        }

        var layers = new List<ComposedLayer>();
        layers.AddRange(body.Layers.Select(l => new ComposedLayer(body.Id, l, null)));
        layers.AddRange(head.Layers.Select(l => new ComposedLayer(head.Id, l, null)));

        LpcPiece? weapon = null;
        foreach (var entry in appearance.Pieces)
        {
            if (entry is null
                || !LpcPieces.TryGet(entry.PieceId, out var piece)
                || piece.Kind is LpcPieceKind.Body or LpcPieceKind.Head or LpcPieceKind.Hair)
            {
                continue;
            }

            layers.AddRange(piece.Layers.Select(l => new ComposedLayer(piece.Id, l, entry.Modulate)));
            if (piece.Kind == LpcPieceKind.Weapon)
            {
                weapon = piece;
            }
        }

        return new CharacterComposition(layers, weapon, CharacterLookDefaults.Look);
    }
}
