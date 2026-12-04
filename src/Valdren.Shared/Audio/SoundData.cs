namespace Valdren.Shared.Audio;

/// <summary>
/// Música e ambiente de uma zona (ou do padrão da região), por id de
/// <see cref="SoundData.Music"/> e <see cref="SoundData.Ambients"/>.
/// </summary>
/// <param name="Music">Id da música.</param>
/// <param name="Ambient">Id do ambiente; nulo é sem ambiente.</param>
public sealed record ZoneSound(string Music, string? Ambient);

/// <summary>
/// A tabela de sons de <c>data/sons.json</c> (#273), já validada pelo
/// <see cref="SoundDataParser"/>. Os caminhos dos arquivos ficam nos dados,
/// relativos a <see cref="Folder"/>; o código nunca os fixa. Ver
/// <c>docs/tecnico/som.md</c>.
/// </summary>
/// <param name="Folder">Pasta dos arquivos (<c>pasta</c>), com <c>res://</c> e barra no fim.</param>
/// <param name="Effects">Arquivos de cada evento (<c>efeitos</c>), por id de <see cref="SoundEvents"/>.</param>
/// <param name="Music">Arquivo de cada música (<c>musicas</c>), por id.</param>
/// <param name="Ambients">Arquivo de cada ambiente (<c>ambientes</c>), por id.</param>
/// <param name="Zones">Música e ambiente de cada zona (<c>zonas</c>), por id da zona.</param>
/// <param name="Default">Música e ambiente da região para zona fora da tabela (<c>padrao</c>).</param>
/// <param name="BossMusic">Id da música de chefe (<c>musicaDeChefe</c>).</param>
/// <param name="CrossfadeSeconds">Duração da troca suave, em segundos (<c>crossfadeSegundos</c>).</param>
public sealed record SoundData(
    string Folder,
    IReadOnlyDictionary<string, IReadOnlyList<string>> Effects,
    IReadOnlyDictionary<string, string> Music,
    IReadOnlyDictionary<string, string> Ambients,
    IReadOnlyDictionary<string, ZoneSound> Zones,
    ZoneSound Default,
    string BossMusic,
    double CrossfadeSeconds)
{
    /// <summary>
    /// O arquivo (relativo a <see cref="Folder"/>) de uma variação do evento:
    /// <paramref name="roll"/> módulo a quantidade de arquivos. Evento sem
    /// som nos dados devolve <c>null</c>.
    /// </summary>
    /// <param name="eventId">Id do evento.</param>
    /// <param name="roll">Número sorteado (qualquer inteiro; negativo também vale).</param>
    public string? FileFor(string eventId, int roll)
    {
        if (!Effects.TryGetValue(eventId, out var files) || files.Count == 0)
        {
            return null;
        }

        var index = (int)(((long)roll % files.Count + files.Count) % files.Count);
        return files[index];
    }

    /// <summary>O caminho completo (com <see cref="Folder"/>) de um arquivo relativo.</summary>
    /// <param name="relative">Caminho relativo à pasta.</param>
    public string PathOf(string relative) => Folder + relative;
}
