using Valdren.Shared.Data;
using Valdren.Shared.Messages;

namespace Valdren.Shared.Appearance;

/// <summary>
/// Aparência padrão: a dos personagens criados antes da escolha de aparência
/// (valor padrão das colunas do banco), a que o cliente manda até a tela de
/// criação nova e a que substitui um id salvo que sumiu de
/// <c>data/appearance.json</c>. PROVISÓRIO: repete o boneco de antes
/// (corpo <c>male</c>, pele <c>light</c>, cabelo <c>plain</c>), com a cor
/// <c>chestnut</c> (ver <c>docs/design/2026-12-03-valores-provisorios-aparencia.md</c>).
/// Os ids são conferidos contra <c>data/appearance.json</c> pelos testes.
/// </summary>
public static class CharacterLookDefaults
{
    /// <summary>Gênero padrão. PROVISÓRIO.</summary>
    public const string GenderId = "masculino";

    /// <summary>Tom de pele padrão. PROVISÓRIO.</summary>
    public const string SkinToneId = "pele-clara";

    /// <summary>Penteado padrão. PROVISÓRIO.</summary>
    public const string HairstyleId = "penteado-liso";

    /// <summary>Cor do cabelo padrão. PROVISÓRIO.</summary>
    public const string HairColorId = "cabelo-castanho";

    /// <summary>A aparência padrão inteira.</summary>
    public static CharacterLook Look { get; } = new(GenderId, SkinToneId, HairstyleId, HairColorId);

    /// <summary>O id padrão da opção.</summary>
    public static string For(AppearanceOption option) => option switch
    {
        AppearanceOption.Gender => GenderId,
        AppearanceOption.SkinTone => SkinToneId,
        AppearanceOption.Hairstyle => HairstyleId,
        AppearanceOption.HairColor => HairColorId,
        _ => throw new ArgumentOutOfRangeException(nameof(option), option, null),
    };
}
