namespace Valdren.Server.Characters;

/// <summary>
/// Personagens reservados como "no mundo": cada um só entra numa sessão por
/// vez. O <c>HandshakeGate</c> reserva e libera na thread do ciclo; o
/// <see cref="CharacterService"/> consulta fora dela, para recusar apagar
/// personagem em jogo. Seguro entre threads (um <see cref="HashSet{T}"/>
/// protegido por <c>lock</c>).
/// </summary>
public sealed class CharacterReservations
{
    private readonly HashSet<long> _reserved = new();
    private readonly Lock _gate = new();

    /// <summary>Reserva o personagem.</summary>
    /// <returns><c>false</c> se ele já estava reservado.</returns>
    public bool TryReserve(long characterId)
    {
        lock (_gate)
        {
            return _reserved.Add(characterId);
        }
    }

    /// <summary>Libera o personagem; sem efeito se ele não estava reservado.</summary>
    public void Release(long characterId)
    {
        lock (_gate)
        {
            _reserved.Remove(characterId);
        }
    }

    /// <summary>Diz se o personagem está reservado.</summary>
    public bool IsReserved(long characterId)
    {
        lock (_gate)
        {
            return _reserved.Contains(characterId);
        }
    }
}
