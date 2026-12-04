using System.Diagnostics.CodeAnalysis;
using Valdren.Shared.Data;
using Valdren.Shared.Messages;

namespace Valdren.Shared.Appearance;

/// <summary>
/// Um id de aparência salvo que não vale mais e foi trocado pelo padrão da opção.
/// </summary>
/// <param name="Option">Opção do id.</param>
/// <param name="SavedId">Id salvo (nulo se faltava).</param>
/// <param name="DefaultId">Id padrão que ficou no lugar (<see cref="CharacterLookDefaults.For"/>).</param>
public sealed record LookReplacement(AppearanceOption Option, string? SavedId, string DefaultId);

/// <summary>
/// Regras puras da aparência do personagem contra <c>data/appearance.json</c>:
/// a conferência da criação e a troca pelo padrão de um id salvo que sumiu
/// dos dados (ver <c>docs/tecnico/personagens.md</c>).
/// </summary>
public static class CharacterLooks
{
    /// <summary>As quatro opções, na ordem dos campos de <see cref="CharacterLook"/>.</summary>
    public static IReadOnlyList<AppearanceOption> Options { get; } =
        [AppearanceOption.Gender, AppearanceOption.SkinTone, AppearanceOption.Hairstyle, AppearanceOption.HairColor];

    /// <summary>O id da opção dentro da aparência.</summary>
    public static string? IdOf(CharacterLook look, AppearanceOption option)
    {
        ArgumentNullException.ThrowIfNull(look);
        return option switch
        {
            AppearanceOption.Gender => look.GenderId,
            AppearanceOption.SkinTone => look.SkinToneId,
            AppearanceOption.Hairstyle => look.HairstyleId,
            AppearanceOption.HairColor => look.HairColorId,
            _ => throw new ArgumentOutOfRangeException(nameof(option), option, null),
        };
    }

    /// <summary>
    /// Diz se a aparência pode ser usada na criação: não nula e com cada um
    /// dos quatro ids existente em <c>data/appearance.json</c> na opção
    /// certa, com comparação exata (<c>Masculino</c> não é <c>masculino</c>).
    /// </summary>
    public static bool IsValid([NotNullWhen(true)] CharacterLook? look, GameData data)
    {
        ArgumentNullException.ThrowIfNull(data);
        return look is not null && Options.All(option => data.IsAppearance(IdOf(look, option), option));
    }

    /// <summary>
    /// A aparência com cada id que não vale (nulo, inexistente ou de outra
    /// opção) trocado pelo padrão da opção. Aparência nula vira o padrão
    /// inteiro. Não recusa nada: mudar <c>data/</c> não pode trancar o personagem.
    /// </summary>
    /// <param name="look">Aparência salva.</param>
    /// <param name="data">Dados do jogo.</param>
    /// <param name="replaced">Cada troca feita, na ordem das opções; vazia se nada mudou.</param>
    public static CharacterLook Sanitize(CharacterLook? look, GameData data, out IReadOnlyList<LookReplacement> replaced)
    {
        ArgumentNullException.ThrowIfNull(data);

        var changes = new List<LookReplacement>();
        string Pick(AppearanceOption option)
        {
            var id = look is null ? null : IdOf(look, option);
            if (data.IsAppearance(id, option))
            {
                return id!;
            }

            var fallback = CharacterLookDefaults.For(option);
            changes.Add(new LookReplacement(option, id, fallback));
            return fallback;
        }

        var result = new CharacterLook(
            Pick(AppearanceOption.Gender),
            Pick(AppearanceOption.SkinTone),
            Pick(AppearanceOption.Hairstyle),
            Pick(AppearanceOption.HairColor));
        replaced = changes;
        return changes.Count == 0 && look is not null ? look : result;
    }
}
