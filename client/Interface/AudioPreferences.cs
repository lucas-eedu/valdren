using Godot;
using Valdren.Shared.Audio;

namespace Valdren.Client.Interface;

/// <summary>
/// Volumes e opção de silenciar fora de foco (<see cref="SoundSettings"/>),
/// guardados no mesmo arquivo das preferências do login
/// (<see cref="LoginPreferences.FilePath"/>), na seção <c>som</c>, chave
/// <c>ajustes</c>, no texto de <see cref="SoundSettings.ToText"/>. Valem para
/// a máquina. Cada gravação lê o arquivo, troca só a própria chave e grava de
/// novo, como o <see cref="HuntPreferences"/>. Arquivo ausente ou texto
/// inválido não lança: a leitura devolve <see cref="SoundSettings.Default"/>.
/// PROVISÓRIO: seção e chave (ver
/// <c>docs/design/2026-12-04-valores-provisorios-som.md</c>).
/// </summary>
public static class AudioPreferences
{
    /// <summary>PROVISÓRIO: seção do arquivo.</summary>
    private const string Section = "som";

    /// <summary>PROVISÓRIO: chave dos ajustes.</summary>
    private const string Key = "ajustes";

    /// <summary>Lê os ajustes; sem registro ou com texto inválido, o padrão.</summary>
    public static SoundSettings Load()
    {
        var file = new ConfigFile();
        if (file.Load(LoginPreferences.FilePath) != Error.Ok)
        {
            return SoundSettings.Default;
        }

        var value = file.GetValue(Section, Key, string.Empty);
        return value.VariantType == Variant.Type.String
            ? SoundSettings.Parse(value.AsString())
            : SoundSettings.Default;
    }

    /// <summary>Grava os ajustes (já dentro das faixas), sem apagar as outras seções.</summary>
    public static void Save(SoundSettings settings)
    {
        // Falha de leitura (arquivo ausente ou inválido) começa de um arquivo vazio.
        var file = new ConfigFile();
        if (file.Load(LoginPreferences.FilePath) != Error.Ok)
        {
            file = new ConfigFile();
        }

        file.SetValue(Section, Key, settings.Clamp().ToText());
        var error = file.Save(LoginPreferences.FilePath);
        if (error != Error.Ok)
        {
            GD.Print($"Não foi possível gravar os ajustes de som: {error}");
        }
    }
}
