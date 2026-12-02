using System;
using System.Collections.Generic;
using System.IO;
using Godot;
using Valdren.Shared.Data;

namespace Valdren.Client;

/// <summary>
/// Dados do jogo no cliente: os mesmos <c>data/*.json</c> do servidor, embutidos
/// no assembly (ver <c>Valdren.Client.csproj</c>) e validados uma vez pelo
/// <see cref="GameDataLoader"/> da biblioteca compartilhada. Com erro, a lista
/// vai para o log do Godot (<see cref="GD.PushError(string)"/>) e
/// <see cref="Data"/> fica <c>null</c>.
/// </summary>
public static class ClientGameData
{
    private static readonly Lazy<GameData?> Loaded = new(Load);

    /// <summary>Os dados carregados; <c>null</c> se algum arquivo falta ou é inválido.</summary>
    public static GameData? Data => Loaded.Value;

    /// <summary>Nome de exibição da classe; o próprio id quando a classe não existe ou não há dados.</summary>
    public static string ClassDisplayName(string classId) => Data?.ClassDisplayName(classId) ?? classId;

    private static GameData? Load()
    {
        var files = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var spec in GameDataLoader.DefaultSpecs)
        {
            try
            {
                files[spec.FileName] = ZoneResources.ReadText("data/" + spec.FileName);
            }
            catch (FileNotFoundException)
            {
                // O carregador registra o arquivo ausente junto com os demais erros.
            }
        }

        var result = GameDataLoader.Load(files);
        if (result.Success)
        {
            return result.Data;
        }

        foreach (var error in result.Errors)
        {
            GD.PushError($"Dados do jogo: {error}");
        }

        return null;
    }
}
