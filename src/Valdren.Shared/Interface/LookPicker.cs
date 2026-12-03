using Valdren.Shared.Appearance;
using Valdren.Shared.Data;
using Valdren.Shared.Messages;

namespace Valdren.Shared.Interface;

/// <summary>
/// Escolha da aparência na tela de criação, sobre <c>data/appearance.json</c>:
/// as opções de cada tipo, a troca pela anterior ou pela próxima com as
/// setas, o nome de exibição e o sorteio do botão "Aleatório". Funções puras,
/// sem rede nem Godot.
/// </summary>
public static class LookPicker
{
    /// <summary>As opções do tipo pedido, na ordem do arquivo.</summary>
    public static IReadOnlyList<AppearanceOptionData> Options(GameData data, AppearanceOption option)
    {
        ArgumentNullException.ThrowIfNull(data);
        return data.Appearance.Where(a => a.Option == option).ToArray();
    }

    /// <summary>
    /// Troca só a opção pedida pela anterior (<paramref name="delta"/>
    /// negativo) ou pela próxima (positivo), dando a volta no fim e no
    /// começo. Se o id atual não estiver nos dados, começa do primeiro. Sem
    /// opções daquele tipo, devolve a aparência como veio.
    /// </summary>
    public static CharacterLook Step(CharacterLook look, AppearanceOption option, int delta, GameData data)
    {
        ArgumentNullException.ThrowIfNull(look);
        ArgumentNullException.ThrowIfNull(data);

        var options = Options(data, option);
        if (options.Count == 0)
        {
            return look;
        }

        var current = CharacterLooks.IdOf(look, option);
        var index = -1;
        for (var i = 0; i < options.Count; i++)
        {
            if (string.Equals(options[i].Id, current, StringComparison.Ordinal))
            {
                index = i;
                break;
            }
        }

        var next = index < 0 ? 0 : Mod(index + delta, options.Count);
        return With(look, option, options[next].Id);
    }

    /// <summary>O nome de exibição da opção na aparência, ou o próprio id se ele faltar nos dados.</summary>
    public static string NameOf(CharacterLook look, AppearanceOption option, GameData data)
    {
        ArgumentNullException.ThrowIfNull(look);
        ArgumentNullException.ThrowIfNull(data);

        var id = CharacterLooks.IdOf(look, option);
        return data.TryGetAppearance(id, out var found) && found.Option == option ? found.Name : id ?? string.Empty;
    }

    /// <summary>
    /// Uma opção sorteada por tipo. Tipo sem opção nos dados fica com o
    /// padrão (<see cref="CharacterLookDefaults.For"/>).
    /// </summary>
    /// <param name="data">Dados do jogo.</param>
    /// <param name="random">Sorteio, injetado para o teste ser determinístico.</param>
    public static CharacterLook Randomize(GameData data, Random random)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(random);

        string Pick(AppearanceOption option)
        {
            var options = Options(data, option);
            return options.Count == 0 ? CharacterLookDefaults.For(option) : options[random.Next(options.Count)].Id;
        }

        return new CharacterLook(
            Pick(AppearanceOption.Gender),
            Pick(AppearanceOption.SkinTone),
            Pick(AppearanceOption.Hairstyle),
            Pick(AppearanceOption.HairColor));
    }

    /// <summary>A aparência com a opção trocada pelo id dado.</summary>
    public static CharacterLook With(CharacterLook look, AppearanceOption option, string id)
    {
        ArgumentNullException.ThrowIfNull(look);
        return option switch
        {
            AppearanceOption.Gender => look with { GenderId = id },
            AppearanceOption.SkinTone => look with { SkinToneId = id },
            AppearanceOption.Hairstyle => look with { HairstyleId = id },
            AppearanceOption.HairColor => look with { HairColorId = id },
            _ => throw new ArgumentOutOfRangeException(nameof(option), option, null),
        };
    }

    private static int Mod(int value, int count) => ((value % count) + count) % count;
}
