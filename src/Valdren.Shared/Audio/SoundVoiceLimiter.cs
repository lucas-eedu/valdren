namespace Valdren.Shared.Audio;

/// <summary>
/// Limite de cópias do mesmo som tocando ao mesmo tempo (#273), com contagem
/// separada por evento.
/// </summary>
public sealed class SoundVoiceLimiter
{
    /// <summary>Máximo de cópias do mesmo evento ao mesmo tempo (valor decidido na issue).</summary>
    public const int MaxCopies = 4;

    private readonly Dictionary<string, int> _active = new(StringComparer.Ordinal);

    /// <summary>
    /// Tenta começar uma cópia do evento: conta e devolve <c>true</c> se
    /// ainda há vaga; senão, <c>false</c> e o som não toca.
    /// </summary>
    /// <param name="eventId">Id do evento.</param>
    public bool TryStart(string eventId)
    {
        var count = Active(eventId);
        if (count >= MaxCopies)
        {
            return false;
        }

        _active[eventId] = count + 1;
        return true;
    }

    /// <summary>Uma cópia do evento terminou. Chamada a mais não deixa a contagem negativa.</summary>
    /// <param name="eventId">Id do evento.</param>
    public void Finished(string eventId)
    {
        var count = Active(eventId);
        if (count <= 1)
        {
            _active.Remove(eventId);
        }
        else
        {
            _active[eventId] = count - 1;
        }
    }

    /// <summary>Quantas cópias do evento tocam agora.</summary>
    /// <param name="eventId">Id do evento.</param>
    public int Active(string eventId) => _active.TryGetValue(eventId, out var count) ? count : 0;
}
