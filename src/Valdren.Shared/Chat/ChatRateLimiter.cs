namespace Valdren.Shared.Chat;

/// <summary>
/// Limite de mensagens de chat por sessão, em janela deslizante (ver
/// <c>docs/tecnico/chat.md</c>): no máximo <see cref="ChatRules.RateLimitCount"/>
/// mensagens aceitas em <see cref="ChatRules.RateLimitWindow"/>. Puro: não
/// tem relógio, recebe o instante de quem chama.
/// </summary>
/// <remarks>Sem trava: uso de uma thread só (a do ciclo, no servidor).</remarks>
public sealed class ChatRateLimiter
{
    private readonly Dictionary<long, Queue<TimeSpan>> _accepted = new();

    /// <summary>Quantidade de sessões com instantes guardados.</summary>
    public int SessionCount => _accepted.Count;

    /// <summary>
    /// Tenta gastar uma mensagem da sessão no instante <paramref name="now"/>.
    /// Aceita se há menos de <see cref="ChatRules.RateLimitCount"/> instantes
    /// aceitos <c>t</c> com <c>now − t</c> menor que a janela (um instante
    /// exatamente uma janela antes já não conta) e então registra
    /// <paramref name="now"/>. Recusada não é registrada.
    /// </summary>
    /// <returns><c>true</c> se a mensagem pode ser entregue.</returns>
    public bool TryAcquire(long sessionId, TimeSpan now)
    {
        if (!_accepted.TryGetValue(sessionId, out var times))
        {
            times = new Queue<TimeSpan>(ChatRules.RateLimitCount);
            _accepted.Add(sessionId, times);
        }

        while (times.Count > 0 && now - times.Peek() >= ChatRules.RateLimitWindow)
        {
            times.Dequeue();
        }

        if (times.Count >= ChatRules.RateLimitCount)
        {
            return false;
        }

        times.Enqueue(now);
        return true;
    }

    /// <summary>Esquece os instantes da sessão (desconexão).</summary>
    public void Remove(long sessionId) => _accepted.Remove(sessionId);
}
