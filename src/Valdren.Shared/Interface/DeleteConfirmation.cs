namespace Valdren.Shared.Interface;

/// <summary>
/// Confirmação de apagar personagem na tela de seleção: o nome digitado tem
/// de conferir com o do personagem, pela mesma regra do servidor
/// (<see cref="CharacterNameRules.Normalize"/> dos dois, sem diferença de
/// caixa). Só habilita o botão; o servidor confere de novo.
/// </summary>
public static class DeleteConfirmation
{
    /// <summary>
    /// Se <paramref name="typed"/> confere com <paramref name="name"/>. Nulo
    /// ou vazio (em qualquer um dos dois) não confere.
    /// </summary>
    public static bool Matches(string? name, string? typed)
    {
        if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(typed))
        {
            return false;
        }

        return string.Equals(
            CharacterNameRules.Normalize(name),
            CharacterNameRules.Normalize(typed),
            StringComparison.Ordinal);
    }
}
