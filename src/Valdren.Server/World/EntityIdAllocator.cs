namespace Valdren.Server.World;

/// <summary>
/// Dá os ids das entidades: sequenciais a partir de 1 e nunca reaproveitados.
/// Um só alocador é compartilhado por todas as zonas do mundo, para o id ser
/// único no servidor e se manter na troca de zona.
/// </summary>
/// <remarks>Uso exclusivo da thread do ciclo, sem trava.</remarks>
public sealed class EntityIdAllocator
{
    private int _next = 1;

    /// <summary>Devolve o próximo id livre.</summary>
    /// <exception cref="InvalidOperationException">Os ids de 32 bits acabaram.</exception>
    public int Next()
    {
        if (_next == int.MaxValue)
        {
            throw new InvalidOperationException("Os ids de entidade acabaram.");
        }

        return _next++;
    }
}
