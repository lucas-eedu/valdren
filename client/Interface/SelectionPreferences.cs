using Godot;
using Valdren.Shared;
using Valdren.Shared.Interface;

namespace Valdren.Client.Interface;

/// <summary>
/// Último personagem usado em cada conta, guardado no mesmo arquivo das
/// preferências do login (<see cref="LoginPreferences.FilePath"/>), na seção
/// <c>selecao</c>, com a chave de <see cref="LastCharacterKey"/> (servidor,
/// porta e usuário normalizados). Só o nome do personagem é guardado. Cada
/// gravação lê o arquivo, troca só a própria chave e grava de novo, então as
/// seções <c>login</c> e <c>servidor</c> continuam como estavam. Arquivo
/// ausente ou inválido não lança: a leitura devolve <c>null</c>.
/// PROVISÓRIO: seção e chave (ver
/// <c>docs/design/2026-12-03-valores-provisorios-selecao-de-personagem.md</c>).
/// </summary>
public static class SelectionPreferences
{
    /// <summary>PROVISÓRIO: seção do arquivo.</summary>
    private const string Section = "selecao";

    /// <summary>Último personagem usado na conta; <c>null</c> sem registro, sem chave ou com o arquivo ilegível.</summary>
    public static string? LoadLastCharacter(string host, int port, string username)
    {
        if (LastCharacterKey.For(host, port, username) is not { } key)
        {
            return null;
        }

        var file = new ConfigFile();
        if (file.Load(LoginPreferences.FilePath) != Error.Ok)
        {
            return null;
        }

        var value = file.GetValue(Section, key, string.Empty);
        if (value.VariantType != Variant.Type.String)
        {
            return null;
        }

        var name = value.AsString();
        return CharacterNameRules.IsValid(name) ? name : null;
    }

    /// <summary>Guarda o último personagem usado na conta; sem chave válida, nada é gravado.</summary>
    public static void SaveLastCharacter(string host, int port, string username, string characterName)
    {
        if (LastCharacterKey.For(host, port, username) is not { } key || !CharacterNameRules.IsValid(characterName))
        {
            return;
        }

        // Falha de leitura (arquivo ausente ou inválido) começa de um arquivo vazio.
        var file = new ConfigFile();
        if (file.Load(LoginPreferences.FilePath) != Error.Ok)
        {
            file = new ConfigFile();
        }

        file.SetValue(Section, key, characterName);
        var error = file.Save(LoginPreferences.FilePath);
        if (error != Error.Ok)
        {
            GD.Print($"Não foi possível gravar o último personagem: {error}");
        }
    }
}
