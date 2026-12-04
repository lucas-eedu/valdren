using System.Collections.Generic;
using Godot;
using FileAccess = Godot.FileAccess;

namespace Valdren.Client;

/// <summary>
/// Cache das texturas dos ícones provisórios das telas de itens, pela chave
/// de <c>Valdren.Shared.Items.ItemIcons</c>. Lê o PNG cru de
/// <c>res://assets/provisorio/icones/&lt;chave&gt;.png</c> e monta a textura em
/// código, como o <see cref="LpcTextures"/>. Sem o PNG cru (no cliente
/// exportado só vai a versão importada), usa a textura importada pelo Godot
/// (<c>GD.Load&lt;Texture2D&gt;</c>). Arquivo ausente nos dois caminhos, ou PNG
/// cru ilegível, vira um erro no log (um por caminho) e o espaço mostra só o
/// fundo.
/// </summary>
public static class ItemIconTextures
{
    /// <summary>Pasta dos ícones dentro do projeto Godot.</summary>
    public const string Root = "res://assets/provisorio/icones/";

    private static readonly Dictionary<string, Texture2D?> Cache = new();

    /// <summary>A textura do ícone, ou <c>null</c> se o arquivo falta ou não é um PNG legível.</summary>
    /// <param name="key">Chave do ícone (por exemplo <c>mao_principal</c>).</param>
    public static Texture2D? Get(string key)
    {
        if (Cache.TryGetValue(key, out var cached))
        {
            return cached;
        }

        var texture = Load(key);
        Cache[key] = texture;
        return texture;
    }

    private static Texture2D? Load(string key)
    {
        var path = Root + key + ".png";
        var bytes = FileAccess.GetFileAsBytes(path);
        if (bytes is null || bytes.Length == 0)
        {
            var openError = FileAccess.GetOpenError();
            if (ResourceLoader.Exists(path))
            {
                var imported = GD.Load<Texture2D>(path);
                if (imported is not null)
                {
                    return imported;
                }
            }

            GD.PushError($"Ícone ausente ou vazio: {path} ({openError}; textura importada também não encontrada)");
            return null;
        }

        var image = new Image();
        var result = image.LoadPngFromBuffer(bytes);
        if (result != Error.Ok)
        {
            GD.PushError($"Ícone não pôde ser lido como PNG: {path} ({result})");
            return null;
        }

        return ImageTexture.CreateFromImage(image);
    }
}
