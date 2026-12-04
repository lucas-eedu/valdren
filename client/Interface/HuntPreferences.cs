using Godot;
using Valdren.Shared.Hunting;

namespace Valdren.Client.Interface;

/// <summary>
/// Ajustes do macro de caça (<see cref="HuntSettings"/>), guardados no mesmo
/// arquivo das preferências do login (<see cref="LoginPreferences.FilePath"/>),
/// na seção <c>caca</c>, chave <c>ajustes</c>, no texto de
/// <see cref="HuntSettings.ToText"/>. Valem para todos os personagens da
/// máquina. Cada gravação lê o arquivo, troca só a própria chave e grava de
/// novo, como o <see cref="KeymapPreferences"/>. Arquivo ausente ou texto
/// inválido não lança: a leitura devolve <see cref="HuntSettings.Default"/>.
/// PROVISÓRIO: seção e chave (ver
/// <c>docs/design/2026-12-04-valores-provisorios-macro-de-caca.md</c>).
/// </summary>
public static class HuntPreferences
{
    /// <summary>PROVISÓRIO: seção do arquivo.</summary>
    private const string Section = "caca";

    /// <summary>PROVISÓRIO: chave dos ajustes.</summary>
    private const string Key = "ajustes";

    /// <summary>Lê os ajustes; sem registro ou com texto inválido, o padrão.</summary>
    public static HuntSettings Load()
    {
        var file = new ConfigFile();
        if (file.Load(LoginPreferences.FilePath) != Error.Ok)
        {
            return HuntSettings.Default;
        }

        var value = file.GetValue(Section, Key, string.Empty);
        return value.VariantType == Variant.Type.String
            ? HuntSettings.Parse(value.AsString())
            : HuntSettings.Default;
    }

    /// <summary>Grava os ajustes (já dentro das faixas).</summary>
    public static void Save(HuntSettings settings)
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
            GD.Print($"Não foi possível gravar os ajustes da caça automática: {error}");
        }
    }
}
