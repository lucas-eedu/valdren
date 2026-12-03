using Valdren.Shared.Messages;

namespace Valdren.Shared.Interface;

/// <summary>
/// Uma vaga da tela de seleção: o personagem que a ocupa ou, com
/// <see cref="Character"/> nulo, uma vaga livre.
/// </summary>
/// <param name="Character">O personagem; <c>null</c> numa vaga livre.</param>
public readonly record struct CharacterSlot(CharacterSummary? Character)
{
    /// <summary>Se a vaga está livre (sem personagem).</summary>
    public bool IsEmpty => Character is null;
}

/// <summary>
/// Vagas da tela de seleção de personagem: um cartão por vaga da conta, com
/// o personagem ou o "+" de vaga livre.
/// </summary>
public static class CharacterSlots
{
    /// <summary>
    /// Uma vaga por personagem, na ordem recebida (os nulos são ignorados),
    /// e depois vagas livres até <paramref name="capacity"/>. Nunca corta
    /// personagens: com mais personagens que <paramref name="capacity"/>,
    /// devolve todos e nenhuma vaga livre.
    /// </summary>
    public static IReadOnlyList<CharacterSlot> Build(IReadOnlyList<CharacterSummary?>? characters, int capacity)
    {
        var slots = new List<CharacterSlot>();
        foreach (var character in characters ?? [])
        {
            if (character is not null)
            {
                slots.Add(new CharacterSlot(character));
            }
        }

        while (slots.Count < capacity)
        {
            slots.Add(new CharacterSlot(null));
        }

        return slots;
    }
}
