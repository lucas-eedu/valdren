namespace Valdren.Shared.Dialogs;

/// <summary>
/// Uma escolha de diálogo por vez: depois de enviar uma escolha, as próximas
/// (F, número ou clique) esperam a resposta do servidor, para duas teclas
/// rápidas não pularem uma fala. Se a resposta não chega no prazo, o portão
/// libera sozinho, para não travar a janela.
/// </summary>
public sealed class DialogReplyGate
{
    /// <summary>Prazo da espera, em milissegundos. PROVISÓRIO: 1000.</summary>
    public const ulong ReplyTimeoutMs = 1000;

    private bool _waiting;
    private ulong _startedMs;

    /// <summary>
    /// Começa a esperar a resposta. Falso, sem mudar nada, se já está
    /// esperando e o prazo não venceu.
    /// </summary>
    /// <param name="nowMs">Relógio do cliente, em milissegundos.</param>
    public bool TryBegin(ulong nowMs)
    {
        if (IsWaiting(nowMs))
        {
            return false;
        }

        _waiting = true;
        _startedMs = nowMs;
        return true;
    }

    /// <summary>Para de esperar (chegou a resposta, ou o diálogo fechou).</summary>
    public void Release() => _waiting = false;

    /// <summary>Se está esperando resposta e o prazo ainda não venceu.</summary>
    /// <param name="nowMs">Relógio do cliente, em milissegundos.</param>
    public bool IsWaiting(ulong nowMs) =>
        _waiting && (nowMs < _startedMs || nowMs - _startedMs < ReplyTimeoutMs);
}
