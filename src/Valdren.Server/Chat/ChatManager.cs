using Valdren.Server.Network;
using Valdren.Server.Parties;
using Valdren.Shared.Chat;
using Valdren.Shared.Messages;

namespace Valdren.Server.Chat;

/// <summary>
/// Chat do servidor (ver <c>docs/tecnico/chat.md</c>): canal local (mesma
/// zona, até <see cref="ChatRules.LocalRangeTiles"/> tiles de quem falou) e
/// canal de grupo (todos os membros, em qualquer zona), com o texto limpo,
/// nome e entidade carimbados pelo servidor e o limite de mensagens por
/// jogador.
/// </summary>
/// <remarks>
/// Uso exclusivo da thread do ciclo, sem trava, chaveado por sessão. As
/// respostas saem pelo <see cref="ISessionControl"/>. Tudo na memória.
/// Testável sem rede, com relógio, diretório e grupos falsos.
/// </remarks>
public sealed class ChatManager
{
    private readonly IClock _clock;
    private readonly ISessionControl _sessions;
    private readonly IChatDirectory _directory;
    private readonly IPartyLookup _parties;
    private readonly ChatRateLimiter _limiter = new();

    /// <summary>Cria o gerenciador do chat.</summary>
    /// <param name="clock">Relógio do ciclo (limite de mensagens).</param>
    /// <param name="sessions">Rede: envio das mensagens de chat.</param>
    /// <param name="directory">Jogadores em jogo: quem fala e quem está perto.</param>
    /// <param name="parties">Grupos: membros do grupo de quem fala.</param>
    public ChatManager(IClock clock, ISessionControl sessions, IChatDirectory directory, IPartyLookup parties)
    {
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(sessions);
        ArgumentNullException.ThrowIfNull(directory);
        ArgumentNullException.ThrowIfNull(parties);

        _clock = clock;
        _sessions = sessions;
        _directory = directory;
        _parties = parties;
    }

    /// <summary>Quantidade de sessões com instantes guardados no limite.</summary>
    public int TrackedSessionCount => _limiter.SessionCount;

    /// <summary>
    /// Pedido de mandar uma mensagem, nesta ordem: sessão sem personagem em
    /// jogo numa zona é ignorada sem resposta; o texto é limpo
    /// (<see cref="ChatRules.Clean"/>) e, vazio, ignorado sem resposta; canal
    /// inválido (<see cref="ChatRejectReason.InvalidChannel"/>), texto longo
    /// demais (<see cref="ChatRejectReason.TooLong"/>), grupo sem grupo
    /// (<see cref="ChatRejectReason.NotInParty"/>) e limite estourado
    /// (<see cref="ChatRejectReason.RateLimited"/>) são recusados com
    /// <see cref="ChatRejected"/> só a quem mandou. Só a mensagem entregue
    /// conta no limite. Entregue: <see cref="ChatMessageReceived"/> a quem está
    /// no alcance (local, por id de entidade) ou a todos os membros (grupo, na
    /// ordem do grupo), quem falou incluído.
    /// </summary>
    /// <returns><c>true</c> se a mensagem foi entregue.</returns>
    public bool Send(long sessionId, ChatChannel channel, string? text)
    {
        if (!_directory.TryGetSpeaker(sessionId, out var name, out var entityId))
        {
            return false;
        }

        var cleaned = ChatRules.Clean(text);
        if (cleaned.Length == 0)
        {
            return false;
        }

        if (ChatRules.Validate(channel, cleaned) is { } invalid)
        {
            return Reject(sessionId, invalid);
        }

        IReadOnlyList<long> recipients;
        if (channel == ChatChannel.Party)
        {
            recipients = _parties.MembersOf(sessionId);
            if (recipients.Count == 0)
            {
                return Reject(sessionId, ChatRejectReason.NotInParty);
            }
        }
        else
        {
            recipients = [];
        }

        if (!_limiter.TryAcquire(sessionId, _clock.Elapsed))
        {
            return Reject(sessionId, ChatRejectReason.RateLimited);
        }

        if (channel == ChatChannel.Local)
        {
            recipients = _directory.PlayersNear(sessionId, ChatRules.LocalRangeTiles);
        }

        var message = new ChatMessageReceived(channel, false, entityId, name, cleaned);
        foreach (var recipient in recipients)
        {
            _sessions.TrySend(recipient, message);
        }

        return true;
    }

    /// <summary>Desconexão: esquece o limite da sessão.</summary>
    public void Remove(long sessionId) => _limiter.Remove(sessionId);

    private bool Reject(long sessionId, ChatRejectReason reason)
    {
        _sessions.TrySend(sessionId, new ChatRejected(reason));
        return false;
    }
}
