namespace Valdren.Shared;

/// <summary>
/// Textos de exibição de uma classe: nome, papel e arma, tirados da tabela de
/// classes **decidida** em <c>docs/design/2026-11-30-base-do-jogo.md</c>.
/// PROVISÓRIO: ficam em código até a tarefa 3.1, que passa a lista de classes
/// para <c>data/</c>; "DK" segue como nome de trabalho.
/// </summary>
/// <param name="DisplayName">Nome da classe.</param>
/// <param name="Role">Papel no grupo.</param>
/// <param name="Weapon">Arma da classe.</param>
public sealed record CharacterClassInfo(string DisplayName, string Role, string Weapon)
{
    private static readonly Dictionary<string, CharacterClassInfo> ById = new(StringComparer.Ordinal)
    {
        [CharacterClasses.Dk] = new("DK", "Tanque e dano corpo a corpo", "Espada e escudo"),
        [CharacterClasses.Arqueiro] = new("Arqueiro", "Dano físico à distância", "Arco (duas mãos)"),
        [CharacterClasses.Mago] = new("Mago", "Dano mágico em área", "Cajado (duas mãos)"),
        [CharacterClasses.Healer] = new("Healer", "Cura e buffs", "Cetro e escudo"),
    };

    /// <summary>Textos da classe; <c>false</c> para id desconhecido ou nulo.</summary>
    public static bool TryGet(string? classId, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out CharacterClassInfo? info)
    {
        if (classId is not null && ById.TryGetValue(classId, out var found))
        {
            info = found;
            return true;
        }

        info = null;
        return false;
    }

    /// <summary>Nome de exibição da classe; o próprio id quando a classe é desconhecida.</summary>
    public static string DisplayNameOf(string classId) =>
        TryGet(classId, out var info) ? info.DisplayName : classId;
}
