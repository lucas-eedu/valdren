namespace Valdren.Shared.Audio;

/// <summary>
/// Canal (barramento de áudio) de um som. O canal Geral é o barramento
/// <c>Master</c>, por onde todos passam, e não aparece aqui.
/// </summary>
public enum SoundChannel
{
    /// <summary>Música e ambiente (barramento <c>Musica</c>).</summary>
    Music,

    /// <summary>Efeitos do jogo (barramento <c>Efeitos</c>).</summary>
    Effects,

    /// <summary>Clique, janelas e erro (barramento <c>Interface</c>).</summary>
    Interface,
}
