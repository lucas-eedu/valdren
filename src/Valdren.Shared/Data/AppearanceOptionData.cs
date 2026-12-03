namespace Valdren.Shared.Data;

/// <summary>
/// Opção de aparência a que um elemento de <c>data/appearance.json</c>
/// pertence, lida do campo <c>option</c> (<c>genero</c>, <c>pele</c>,
/// <c>penteado</c> ou <c>cor-do-cabelo</c>).
/// </summary>
public enum AppearanceOption
{
    /// <summary>Gênero do corpo (<c>genero</c>).</summary>
    Gender = 0,

    /// <summary>Tom de pele (<c>pele</c>).</summary>
    SkinTone = 1,

    /// <summary>Penteado (<c>penteado</c>).</summary>
    Hairstyle = 2,

    /// <summary>Cor do cabelo (<c>cor-do-cabelo</c>).</summary>
    HairColor = 3,
}

/// <summary>
/// Um valor de aparência escolhível na criação de personagem, de
/// <c>data/appearance.json</c>. O banco e o protocolo guardam o
/// <see cref="Id"/>; o <see cref="Lpc"/> só serve para o cliente achar a
/// pasta da camada LPC (ver <c>AppearancePaths</c>).
/// </summary>
/// <param name="Id">Id do valor (convenção de id).</param>
/// <param name="Option">Opção a que o valor pertence.</param>
/// <param name="Name">Texto exibido ao jogador.</param>
/// <param name="Lpc">Nome da pasta LPC (minúsculas, algarismos e <c>_</c> simples entre as partes).</param>
public sealed record AppearanceOptionData(string Id, AppearanceOption Option, string Name, string Lpc);
