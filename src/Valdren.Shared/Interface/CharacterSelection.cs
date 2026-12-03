using Valdren.Shared.Messages;

namespace Valdren.Shared.Interface;

/// <summary>
/// Personagem selecionado quando a lista chega à tela de seleção. Precedência
/// PROVISÓRIA (ver <c>docs/design/2026-12-03-valores-provisorios-selecao-de-personagem.md</c>):
/// o recém-criado, depois o último usado, depois o primeiro.
/// </summary>
public static class CharacterSelection
{
    /// <summary>
    /// Índice de <paramref name="requested"/> na lista; sem ele, o de
    /// <paramref name="lastUsed"/>; sem nenhum dos dois, 0. Lista vazia (ou
    /// nula) devolve -1. A comparação dos nomes é sem diferença de caixa.
    /// Os nulos da lista contam na posição, mas nunca são escolhidos.
    /// </summary>
    public static int InitialIndex(IReadOnlyList<CharacterSummary?>? characters, string? requested, string? lastUsed)
    {
        if (characters is null || characters.Count == 0)
        {
            return -1;
        }

        var index = IndexOf(characters, requested);
        if (index < 0)
        {
            index = IndexOf(characters, lastUsed);
        }

        return index < 0 ? 0 : index;
    }

    private static int IndexOf(IReadOnlyList<CharacterSummary?> characters, string? name)
    {
        if (string.IsNullOrEmpty(name))
        {
            return -1;
        }

        for (var i = 0; i < characters.Count; i++)
        {
            if (characters[i]?.Name is { } candidate
                && string.Equals(candidate, name, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return -1;
    }
}
