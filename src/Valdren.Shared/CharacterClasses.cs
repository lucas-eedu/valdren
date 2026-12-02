namespace Valdren.Shared;

/// <summary>
/// Classes jogáveis da base (níveis 1–30), decididas em
/// <c>docs/design/2026-11-30-base-do-jogo.md</c>: ids fixos, iguais no
/// cliente e no servidor, gravados no personagem.
/// </summary>
/// <remarks>
/// Fica aqui, em código, até a tarefa 3.1, que passa a lista para <c>data/</c>
/// junto com os atributos de cada classe.
/// </remarks>
public static class CharacterClasses
{
    /// <summary>DK (Dark Knight; nome de trabalho): tanque e dano corpo a corpo.</summary>
    public const string Dk = "dk";

    /// <summary>Arqueiro.</summary>
    public const string Arqueiro = "arqueiro";

    /// <summary>Mago.</summary>
    public const string Mago = "mago";

    /// <summary>Healer.</summary>
    public const string Healer = "healer";

    /// <summary>Todas as classes, na ordem do documento de design.</summary>
    public static IReadOnlyList<string> All { get; } = [Dk, Arqueiro, Mago, Healer];

    /// <summary>
    /// Diz se o texto é o id de uma classe, com comparação exata (ordinal):
    /// <c>DK</c>, <c>Mago</c>, nulo ou vazio são inválidos.
    /// </summary>
    public static bool IsValid(string? classId)
    {
        if (classId is null)
        {
            return false;
        }

        foreach (var id in All)
        {
            if (string.Equals(id, classId, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}
