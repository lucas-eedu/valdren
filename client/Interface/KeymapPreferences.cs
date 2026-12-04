using Godot;
using Valdren.Shared.ActionBar;

namespace Valdren.Client.Interface;

/// <summary>
/// Teclas da barra de ação, guardadas no mesmo arquivo das preferências do
/// login (<see cref="LoginPreferences.FilePath"/>), na seção <c>teclas</c>,
/// chave <c>barra</c>, no texto de <see cref="ActionBarKeymap.Serialize"/>.
/// Valem para todos os personagens da máquina. Cada gravação lê o arquivo,
/// troca só a própria chave e grava de novo, como o
/// <see cref="SelectionPreferences"/>. Arquivo ausente ou texto inválido não
/// lança: a leitura devolve as teclas padrão. PROVISÓRIO: seção e chave (ver
/// <c>docs/design/2026-12-04-valores-provisorios-barra-de-acao.md</c>).
/// </summary>
public static class KeymapPreferences
{
    /// <summary>PROVISÓRIO: seção do arquivo.</summary>
    private const string Section = "teclas";

    /// <summary>PROVISÓRIO: chave das teclas da barra.</summary>
    private const string Key = "barra";

    /// <summary>Lê o mapa de teclas; sem registro ou com texto inválido, o padrão.</summary>
    public static ActionBarKeymap Load()
    {
        var file = new ConfigFile();
        if (file.Load(LoginPreferences.FilePath) != Error.Ok)
        {
            return new ActionBarKeymap();
        }

        var value = file.GetValue(Section, Key, string.Empty);
        return value.VariantType == Variant.Type.String
            ? ActionBarKeymap.Parse(value.AsString())
            : new ActionBarKeymap();
    }

    /// <summary>Grava o mapa de teclas.</summary>
    public static void Save(ActionBarKeymap keymap)
    {
        // Falha de leitura (arquivo ausente ou inválido) começa de um arquivo vazio.
        var file = new ConfigFile();
        if (file.Load(LoginPreferences.FilePath) != Error.Ok)
        {
            file = new ConfigFile();
        }

        file.SetValue(Section, Key, keymap.Serialize());
        var error = file.Save(LoginPreferences.FilePath);
        if (error != Error.Ok)
        {
            GD.Print($"Não foi possível gravar as teclas da barra: {error}");
        }
    }
}
