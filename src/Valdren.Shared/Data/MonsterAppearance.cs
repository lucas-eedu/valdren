using Valdren.Shared.Appearance;

namespace Valdren.Shared.Data;

/// <summary>
/// Aparência de um monstro (campo <c>appearance</c> de <c>data/monsters.json</c>),
/// numa de duas formas. Em camadas (humanoides e mortos-vivos): corpo e
/// cabeça do catálogo <c>LpcPieces</c>, as peças vestidas na ordem do
/// arquivo e a animação do ataque, montados como o boneco dos NPCs. Criatura
/// (bichos e o golem): a folha própria do catálogo <c>CreatureSheets</c>,
/// com cor de modulação e dessaturação opcionais. Só o cliente usa, para
/// desenhar o monstro; não passa pela rede. Valores provisórios em
/// <c>docs/design/2026-12-04-valores-provisorios-sprites-dos-monstros.md</c>.
/// </summary>
/// <param name="Body">Id da peça de corpo (forma em camadas), ou <c>null</c> na criatura.</param>
/// <param name="Head">Id da peça de cabeça (forma em camadas), ou <c>null</c> na criatura.</param>
/// <param name="Pieces">
/// Peças vestidas, na ordem do arquivo, de baixo para cima (forma em
/// camadas); vazia na criatura. Pode repetir o tipo (camisa e gibão).
/// </param>
/// <param name="Attack">
/// Animação do ataque básico e da skill (forma em camadas):
/// <see cref="CharacterAnimation.Slash"/>, <see cref="CharacterAnimation.Thrust"/>,
/// <see cref="CharacterAnimation.Shoot"/> ou <see cref="CharacterAnimation.Spellcast"/>;
/// <c>null</c> na criatura.
/// </param>
/// <param name="Creature">Id da folha no catálogo de criaturas, ou <c>null</c> na forma em camadas.</param>
/// <param name="Modulate">Cor <c>#RRGGBB</c> multiplicada na criatura, ou <c>null</c> (sem cor).</param>
/// <param name="Grayscale">Se a criatura é desenhada em tons de cinza (antes da cor de modulação).</param>
public sealed record MonsterAppearance(
    string? Body,
    string? Head,
    IReadOnlyList<NpcAppearancePiece> Pieces,
    CharacterAnimation? Attack,
    string? Creature,
    string? Modulate,
    bool Grayscale)
{
    /// <summary>Se é a forma em camadas (corpo e cabeça).</summary>
    public bool IsLayered => Body is not null && Head is not null;

    /// <summary>Se é a forma de criatura (folha própria).</summary>
    public bool IsCreature => Creature is not null;

    /// <summary>Aparência em camadas.</summary>
    /// <param name="body">Id da peça de corpo.</param>
    /// <param name="head">Id da peça de cabeça.</param>
    /// <param name="pieces">Peças vestidas, na ordem do arquivo.</param>
    /// <param name="attack">Animação do ataque.</param>
    public static MonsterAppearance Layered(
        string body, string head, IReadOnlyList<NpcAppearancePiece> pieces, CharacterAnimation attack) =>
        new(body, head, pieces, attack, null, null, false);

    /// <summary>Aparência de criatura.</summary>
    /// <param name="creature">Id da folha no catálogo de criaturas.</param>
    /// <param name="modulate">Cor <c>#RRGGBB</c>, ou <c>null</c>.</param>
    /// <param name="grayscale">Se é desenhada em tons de cinza.</param>
    public static MonsterAppearance OfCreature(string creature, string? modulate = null, bool grayscale = false) =>
        new(null, null, [], null, creature, modulate, grayscale);
}
