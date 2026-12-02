using System.Collections.Generic;
using Godot;
using FileAccess = Godot.FileAccess;

namespace Valdren.Client;

/// <summary>
/// Cache das texturas dos sprites LPC provisórios, pelo caminho relativo a
/// <c>client/assets/provisorio/lpc/</c> (o de <c>LpcSheet.Path</c>). Lê o PNG
/// cru de <c>res://assets/provisorio/lpc/</c> e monta a textura em código,
/// como o <see cref="ZoneView"/> faz com o tileset, sem depender do import do
/// editor. Arquivo ausente ou ilegível vira um erro no log (um por caminho) e
/// a camada fica oculta.
/// </summary>
public static class LpcTextures
{
    /// <summary>Pasta dos sprites LPC dentro do projeto Godot.</summary>
    public const string Root = "res://assets/provisorio/lpc/";

    private static readonly Dictionary<string, Texture2D?> Cache = new();

    /// <summary>A textura da folha, ou <c>null</c> se o arquivo falta ou não é um PNG legível.</summary>
    /// <param name="relativePath">Caminho relativo a <c>client/assets/provisorio/lpc/</c>, com <c>/</c>.</param>
    public static Texture2D? Get(string relativePath)
    {
        if (Cache.TryGetValue(relativePath, out var cached))
        {
            return cached;
        }

        var texture = Load(relativePath);
        Cache[relativePath] = texture;
        return texture;
    }

    private static Texture2D? Load(string relativePath)
    {
        var path = Root + relativePath;
        var bytes = FileAccess.GetFileAsBytes(path);
        if (bytes is null || bytes.Length == 0)
        {
            GD.PushError($"Sprite LPC ausente ou vazio: {path} ({FileAccess.GetOpenError()})");
            return null;
        }

        var image = new Image();
        var result = image.LoadPngFromBuffer(bytes);
        if (result != Error.Ok)
        {
            GD.PushError($"Sprite LPC não pôde ser lido como PNG: {path} ({result})");
            return null;
        }

        return ImageTexture.CreateFromImage(image);
    }
}
