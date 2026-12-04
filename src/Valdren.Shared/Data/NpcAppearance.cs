using Valdren.Shared.Messages;

namespace Valdren.Shared.Data;

/// <summary>Uma peça LPC da aparência de um NPC (campo <c>appearance.pieces</c> de <c>data/npcs.json</c>).</summary>
/// <param name="PieceId">Id da peça no catálogo <c>LpcPieces</c> (nem corpo, nem cabeça, nem cabelo).</param>
/// <param name="Modulate">Cor <c>#RRGGBB</c> multiplicada na peça, ou <c>null</c> (sem cor).</param>
public sealed record NpcAppearancePiece(string PieceId, string? Modulate);

/// <summary>
/// Aparência de um NPC <c>pessoa</c> (campo <c>appearance</c> de
/// <c>data/npcs.json</c>): o look (gênero, pele, penteado e cor do cabelo,
/// ids de <c>data/appearance.json</c>) e as peças LPC vestidas, uma por tipo.
/// Só o cliente usa, para desenhar o boneco; não passa pela rede.
/// </summary>
/// <param name="Look">Gênero, pele, penteado e cor do cabelo.</param>
/// <param name="Pieces">Peças vestidas, na ordem do arquivo (a montagem reordena pelos espaços).</param>
public sealed record NpcAppearance(CharacterLook Look, IReadOnlyList<NpcAppearancePiece> Pieces);
