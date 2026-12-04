using Valdren.Server.Characters;
using Valdren.Server.Network;
using Valdren.Shared.Data;
using Valdren.Shared.Messages;
using Valdren.Shared.Trade;

namespace Valdren.Server.Trades;

/// <summary>
/// Troca direta entre jogadores (ver
/// <c>docs/tecnico/2026-12-04-troca-entre-jogadores.md</c>): pedidos, trocas
/// abertas, ofertas, revisões, confirmações, a execução atômica, os
/// cancelamentos e a linha de log. Vive só na memória.
/// </summary>
/// <remarks>
/// Uso exclusivo da thread do ciclo, sem trava, chaveado por sessão. Um
/// jogador tem no máximo um pedido (feito ou recebido) ou uma troca aberta.
/// A troca executa no mesmo passo da segunda confirmação: os dois
/// inventários mudam juntos (<see cref="TradeExchange"/>) e as duas cópias
/// saem juntas para o gravador (<see cref="ICharacterSnapshotSink.SubmitTogether"/>),
/// antes de qualquer outro salvamento dos dois no passo. Testável sem rede,
/// com relógio, diretório e gravador falsos.
/// </remarks>
public sealed class TradeManager
{
    private readonly IClock _clock;
    private readonly ISessionControl _sessions;
    private readonly ITradeDirectory _directory;
    private readonly GameData _gameData;
    private readonly ICharacterSnapshotSink _saver;
    private readonly TextWriter _log;

    // Lista para a ordem estável da expiração (ordem de criação).
    private readonly List<PendingRequest> _requests = [];
    private readonly Dictionary<long, OpenTrade> _tradeOf = new();

    // Lista para a ordem estável da conferência a cada passo (ordem de abertura).
    private readonly List<OpenTrade> _trades = [];

    /// <summary>Cria o gerenciador de trocas.</summary>
    /// <param name="clock">Relógio do ciclo (prazo dos pedidos).</param>
    /// <param name="sessions">Rede: envio das mensagens de troca.</param>
    /// <param name="directory">Jogadores em jogo: nome, entidade, inventário, posição e estado.</param>
    /// <param name="gameData">Dados do jogo: os itens.</param>
    /// <param name="saver">Quem grava as duas cópias juntas depois da troca.</param>
    /// <param name="log">Log do servidor: uma linha por troca concluída.</param>
    public TradeManager(
        IClock clock,
        ISessionControl sessions,
        ITradeDirectory directory,
        GameData gameData,
        ICharacterSnapshotSink saver,
        TextWriter log)
    {
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(sessions);
        ArgumentNullException.ThrowIfNull(directory);
        ArgumentNullException.ThrowIfNull(gameData);
        ArgumentNullException.ThrowIfNull(saver);
        ArgumentNullException.ThrowIfNull(log);

        _clock = clock;
        _sessions = sessions;
        _directory = directory;
        _gameData = gameData;
        _saver = saver;
        _log = log;
    }

    /// <summary>Quantidade de pedidos pendentes.</summary>
    public int PendingRequestCount => _requests.Count;

    /// <summary>Quantidade de trocas abertas.</summary>
    public int OpenTradeCount => _trades.Count;

    /// <summary>Diz se a sessão está numa troca aberta.</summary>
    public bool IsTrading(long sessionId) => _tradeOf.ContainsKey(sessionId);

    /// <summary>Revisão atual da troca da sessão; 0 fora de troca.</summary>
    public int RevisionOf(long sessionId) => _tradeOf.TryGetValue(sessionId, out var trade) ? trade.Revision : 0;

    /// <summary>
    /// Pedido de troca. Com <paramref name="entityId"/> maior que 0, o alvo é
    /// o jogador com esse id na mesma zona; senão, o personagem em jogo com o
    /// <paramref name="name"/> (normalizado). Recusas, nesta ordem, só a quem
    /// pediu: <see cref="TradeRejectReason.TargetNotFound"/>,
    /// <see cref="TradeRejectReason.CannotTradeSelf"/>,
    /// <see cref="TradeRejectReason.Dead"/>, <see cref="TradeRejectReason.InCombat"/>,
    /// <see cref="TradeRejectReason.AlreadyTrading"/>, <see cref="TradeRejectReason.TooFar"/>,
    /// <see cref="TradeRejectReason.TargetDead"/>, <see cref="TradeRejectReason.TargetInCombat"/>,
    /// <see cref="TradeRejectReason.TargetBusy"/> e
    /// <see cref="TradeRejectReason.TargetHasRequest"/>. Aceito: o pedido fica
    /// pendente por <see cref="TradeRules.RequestTimeout"/> e o alvo recebe o
    /// <see cref="TradeRequestReceived"/>. Quem pede fora do jogo: ignorado.
    /// </summary>
    /// <returns><c>true</c> se o pedido ficou pendente.</returns>
    public bool Request(long requesterSession, int entityId, string? name)
    {
        if (!_directory.TryGetTrader(requesterSession, out var me))
        {
            return false;
        }

        long targetSession = 0;
        var found = entityId > 0
            ? _directory.TryFindByEntity(requesterSession, entityId, out targetSession)
            : !string.IsNullOrEmpty(name) && _directory.TryFindByName(name, out targetSession);
        if (!found || !_directory.TryGetTrader(targetSession, out var target))
        {
            return Reject(requesterSession, TradeRejectReason.TargetNotFound);
        }

        if (targetSession == requesterSession)
        {
            return Reject(requesterSession, TradeRejectReason.CannotTradeSelf);
        }

        if (me.IsDead)
        {
            return Reject(requesterSession, TradeRejectReason.Dead);
        }

        if (me.InCombat)
        {
            return Reject(requesterSession, TradeRejectReason.InCombat);
        }

        if (IsBusy(requesterSession))
        {
            return Reject(requesterSession, TradeRejectReason.AlreadyTrading);
        }

        if (!AreClose(me, target))
        {
            return Reject(requesterSession, TradeRejectReason.TooFar);
        }

        if (target.IsDead)
        {
            return Reject(requesterSession, TradeRejectReason.TargetDead);
        }

        if (target.InCombat)
        {
            return Reject(requesterSession, TradeRejectReason.TargetInCombat);
        }

        if (_tradeOf.ContainsKey(targetSession))
        {
            return Reject(requesterSession, TradeRejectReason.TargetBusy);
        }

        if (HasRequest(targetSession))
        {
            return Reject(requesterSession, TradeRejectReason.TargetHasRequest);
        }

        _requests.Add(new PendingRequest(
            requesterSession, me.Name, targetSession, target.Name, _clock.Elapsed + TradeRules.RequestTimeout));
        _sessions.TrySend(
            targetSession,
            new TradeRequestReceived(me.EntityId, me.Name, (int)TradeRules.RequestTimeout.TotalSeconds));
        return true;
    }

    /// <summary>
    /// Resposta ao pedido pendente recebido pela sessão. Sem pedido:
    /// <see cref="TradeRejectReason.NoRequest"/>. Recusa: quem pediu recebe
    /// <see cref="TradeClosed"/> com <see cref="TradeCloseReason.Declined"/>.
    /// Aceite: as condições são conferidas de novo; falhando, os dois recebem
    /// <see cref="TradeClosed"/> com o motivo (<see cref="TradeCloseReason.Died"/>,
    /// <see cref="TradeCloseReason.TooFar"/> ou <see cref="TradeCloseReason.InCombat"/>).
    /// Passando, a troca abre: os dois recebem <see cref="TradeOpened"/> e um
    /// <see cref="TradeState"/> vazio com revisão 1.
    /// </summary>
    /// <returns><c>true</c> se a troca abriu.</returns>
    public bool Respond(long targetSession, bool accept)
    {
        if (!_directory.TryGetTrader(targetSession, out var target))
        {
            return false;
        }

        if (_requests.Find(r => r.Target == targetSession) is not { } request)
        {
            return Reject(targetSession, TradeRejectReason.NoRequest);
        }

        _requests.Remove(request);
        if (!accept)
        {
            _sessions.TrySend(request.Requester, new TradeClosed(request.TargetName, TradeCloseReason.Declined));
            return false;
        }

        if (!_directory.TryGetTrader(request.Requester, out var requester))
        {
            _sessions.TrySend(targetSession, new TradeClosed(request.RequesterName, TradeCloseReason.Disconnected));
            return false;
        }

        if (ConditionFailure(requester, target) is { } failure)
        {
            _sessions.TrySend(request.Requester, new TradeClosed(request.TargetName, failure));
            _sessions.TrySend(targetSession, new TradeClosed(request.RequesterName, failure));
            return false;
        }

        var trade = new OpenTrade(request.Requester, requester.Name, targetSession, target.Name);
        _trades.Add(trade);
        _tradeOf[trade.A] = trade;
        _tradeOf[trade.B] = trade;
        _sessions.TrySend(trade.A, new TradeOpened(target.EntityId, target.Name));
        _sessions.TrySend(trade.B, new TradeOpened(requester.EntityId, requester.Name));
        SendState(trade);
        return true;
    }

    /// <summary>
    /// Troca a oferta inteira da sessão. Fora de troca:
    /// <see cref="TradeRejectReason.NotTrading"/>. A oferta é normalizada e
    /// validada contra o próprio inventário (<see cref="TradeRules.ValidateOffer"/>);
    /// recusada, a anterior fica. Aceita (mesmo igual à anterior): a revisão
    /// sobe 1, as duas confirmações caem e os dois recebem o <see cref="TradeState"/>.
    /// </summary>
    /// <returns><c>true</c> se a oferta foi aceita.</returns>
    public bool SetOffer(long sessionId, IReadOnlyList<TradeOfferItem>? items)
    {
        if (!_directory.TryGetTrader(sessionId, out var me))
        {
            return false;
        }

        if (!_tradeOf.TryGetValue(sessionId, out var trade))
        {
            return Reject(sessionId, TradeRejectReason.NotTrading);
        }

        if (TradeRules.ValidateOffer(items, me.Inventory, _gameData, out var offer) is { } reason)
        {
            return Reject(sessionId, reason);
        }

        if (sessionId == trade.A)
        {
            trade.OfferA = offer;
        }
        else
        {
            trade.OfferB = offer;
        }

        trade.Revision++;
        trade.ConfirmedA = false;
        trade.ConfirmedB = false;
        SendState(trade);
        return true;
    }

    /// <summary>
    /// Confirmação da sessão na revisão vista. Fora de troca:
    /// <see cref="TradeRejectReason.NotTrading"/>; revisão diferente da atual:
    /// <see cref="TradeRejectReason.StaleRevision"/>, sem mudar nada. Aceita:
    /// marca a confirmação e manda o <see cref="TradeState"/> aos dois; com as
    /// duas confirmações, a troca executa já (ver <see cref="Execute"/>).
    /// </summary>
    /// <returns><c>true</c> se a confirmação foi aceita.</returns>
    public bool Confirm(long sessionId, int revision)
    {
        if (!_directory.TryGetTrader(sessionId, out _))
        {
            return false;
        }

        if (!_tradeOf.TryGetValue(sessionId, out var trade))
        {
            return Reject(sessionId, TradeRejectReason.NotTrading);
        }

        if (revision != trade.Revision)
        {
            return Reject(sessionId, TradeRejectReason.StaleRevision);
        }

        if (sessionId == trade.A)
        {
            trade.ConfirmedA = true;
        }
        else
        {
            trade.ConfirmedB = true;
        }

        SendState(trade);
        if (trade.ConfirmedA && trade.ConfirmedB)
        {
            Execute(trade);
        }

        return true;
    }

    /// <summary>
    /// Cancelamento pela sessão (botão "Cancelar" ou Esc). Na troca aberta:
    /// quem fechou recebe <see cref="TradeCloseReason.Cancelled"/> e o outro
    /// <see cref="TradeCloseReason.PartnerCancelled"/>. Com pedido feito por
    /// ela ainda pendente: o pedido some, com as mesmas mensagens. Sem nenhum
    /// dos dois: <see cref="TradeRejectReason.NotTrading"/>.
    /// </summary>
    /// <returns><c>true</c> se algo foi cancelado.</returns>
    public bool Cancel(long sessionId)
    {
        if (!_directory.TryGetTrader(sessionId, out _))
        {
            return false;
        }

        if (_tradeOf.TryGetValue(sessionId, out var trade))
        {
            Close(trade);
            var (partner, partnerName, myName) = trade.Other(sessionId);
            _sessions.TrySend(sessionId, new TradeClosed(partnerName, TradeCloseReason.Cancelled));
            _sessions.TrySend(partner, new TradeClosed(myName, TradeCloseReason.PartnerCancelled));
            return true;
        }

        if (_requests.Find(r => r.Requester == sessionId) is { } request)
        {
            _requests.Remove(request);
            _sessions.TrySend(sessionId, new TradeClosed(request.TargetName, TradeCloseReason.Cancelled));
            _sessions.TrySend(request.Target, new TradeClosed(request.RequesterName, TradeCloseReason.PartnerCancelled));
            return true;
        }

        return Reject(sessionId, TradeRejectReason.NotTrading);
    }

    /// <summary>
    /// Desconexão da sessão, antes do salvamento dela: a troca aberta fecha e
    /// o outro recebe <see cref="TradeCloseReason.Disconnected"/>; os pedidos
    /// dela (feitos e recebidos) somem e o outro lado de cada um recebe
    /// <see cref="TradeCloseReason.Disconnected"/>. Nada muda nos inventários.
    /// </summary>
    public void Remove(long sessionId)
    {
        foreach (var request in _requests.Where(r => r.Requester == sessionId || r.Target == sessionId).ToArray())
        {
            _requests.Remove(request);
            if (request.Requester == sessionId)
            {
                _sessions.TrySend(request.Target, new TradeClosed(request.RequesterName, TradeCloseReason.Disconnected));
            }
            else
            {
                _sessions.TrySend(request.Requester, new TradeClosed(request.TargetName, TradeCloseReason.Disconnected));
            }
        }

        if (_tradeOf.TryGetValue(sessionId, out var trade))
        {
            Close(trade);
            var (partner, _, myName) = trade.Other(sessionId);
            _sessions.TrySend(partner, new TradeClosed(myName, TradeCloseReason.Disconnected));
        }
    }

    /// <summary>
    /// Conferência a cada passo, depois das mortes e das trocas de zona: os
    /// pedidos vencidos expiram (os dois lados recebem
    /// <see cref="TradeCloseReason.Expired"/>) e cada troca aberta com um dos
    /// dois morto (<see cref="TradeCloseReason.Died"/>), em outra zona ou longe
    /// demais (<see cref="TradeCloseReason.TooFar"/>) ou em combate
    /// (<see cref="TradeCloseReason.InCombat"/>) é cancelada, com o motivo aos dois.
    /// </summary>
    public void Check()
    {
        if (_requests.Count > 0)
        {
            var now = _clock.Elapsed;
            foreach (var request in _requests.Where(r => now >= r.ExpiresAt).ToArray())
            {
                _requests.Remove(request);
                _sessions.TrySend(request.Requester, new TradeClosed(request.TargetName, TradeCloseReason.Expired));
                _sessions.TrySend(request.Target, new TradeClosed(request.RequesterName, TradeCloseReason.Expired));
            }
        }

        foreach (var trade in _trades.ToArray())
        {
            if (CheckTrade(trade) is { } reason)
            {
                CloseBoth(trade, reason);
            }
        }
    }

    /// <summary>
    /// Executa a troca com as duas confirmações: confere de novo as
    /// condições (senão cancela com o motivo), aplica o
    /// <see cref="TradeExchange"/> (falha: <see cref="TradeCloseReason.InventoryFull"/>
    /// ou <see cref="TradeCloseReason.OfferUnavailable"/> aos dois, sem mudar
    /// nada) e, no sucesso, manda os <see cref="InventorySlotChanged"/> de
    /// cada lado, o <see cref="TradeClosed"/> com <see cref="TradeCloseReason.Completed"/>
    /// aos dois, escreve a linha de log e entrega as duas cópias juntas ao
    /// gravador (só se algum item mudou de dono).
    /// </summary>
    private void Execute(OpenTrade trade)
    {
        if (!_directory.TryGetTrader(trade.A, out var a) || !_directory.TryGetTrader(trade.B, out var b))
        {
            CloseBoth(trade, TradeCloseReason.Disconnected);
            return;
        }

        if (ConditionFailure(a, b) is { } failure)
        {
            CloseBoth(trade, failure);
            return;
        }

        var result = TradeExchange.TryExecute(a.Inventory, trade.OfferA, b.Inventory, trade.OfferB, _gameData);
        if (!result.Success)
        {
            CloseBoth(trade, result.Failure);
            return;
        }

        Close(trade);
        SendSlots(trade.A, a, result.ChangedSlotsA);
        SendSlots(trade.B, b, result.ChangedSlotsB);
        _sessions.TrySend(trade.A, new TradeClosed(trade.NameB, TradeCloseReason.Completed));
        _sessions.TrySend(trade.B, new TradeClosed(trade.NameA, TradeCloseReason.Completed));
        _log.WriteLine(LogLine(a, trade.OfferA, b, trade.OfferB));

        if (trade.OfferA.Length == 0 && trade.OfferB.Length == 0)
        {
            return;
        }

        // As duas cópias saem juntas, no mesmo passo, antes de qualquer outro salvamento dos dois.
        if (_directory.Snapshot(trade.A) is { } snapshotA && _directory.Snapshot(trade.B) is { } snapshotB)
        {
            _saver.SubmitTogether([snapshotA, snapshotB]);
        }
    }

    /// <summary>
    /// A linha de log da troca concluída:
    /// <c>Troca concluída: &lt;nomeA&gt; (personagem &lt;idA&gt;) deu [&lt;item&gt; x&lt;q&gt;, ...]; &lt;nomeB&gt; (personagem &lt;idB&gt;) deu [...].</c>
    /// </summary>
    public static string LogLine(
        TraderInfo a, IReadOnlyList<TradeOfferItem> offerA, TraderInfo b, IReadOnlyList<TradeOfferItem> offerB)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(offerA);
        ArgumentNullException.ThrowIfNull(b);
        ArgumentNullException.ThrowIfNull(offerB);

        static string Items(IReadOnlyList<TradeOfferItem> offer) =>
            "[" + string.Join(", ", offer.Select(o => $"{o.ItemId} x{o.Quantity}")) + "]";

        return $"Troca concluída: {a.Name} (personagem {a.CharacterId}) deu {Items(offerA)}; "
            + $"{b.Name} (personagem {b.CharacterId}) deu {Items(offerB)}.";
    }

    private void SendSlots(long sessionId, TraderInfo trader, IReadOnlyList<int> slots)
    {
        foreach (var slot in slots)
        {
            var content = trader.Inventory[slot];
            _sessions.TrySend(
                sessionId,
                content.IsEmpty
                    ? new InventorySlotChanged(slot, string.Empty, 0)
                    : new InventorySlotChanged(slot, content.ItemId, content.Quantity));
        }
    }

    /// <summary>
    /// Motivo para a troca aberta não continuar: um dos dois fora do jogo
    /// (<see cref="TradeCloseReason.Disconnected"/>), morto, longe ou em
    /// outra zona, ou em combate; <c>null</c> se pode continuar.
    /// </summary>
    private TradeCloseReason? CheckTrade(OpenTrade trade)
    {
        if (!_directory.TryGetTrader(trade.A, out var a) || !_directory.TryGetTrader(trade.B, out var b))
        {
            return TradeCloseReason.Disconnected;
        }

        return ConditionFailure(a, b);
    }

    /// <summary>Morte, distância (ou zona) e combate, nesta ordem; <c>null</c> se os dois podem trocar.</summary>
    private static TradeCloseReason? ConditionFailure(TraderInfo a, TraderInfo b)
    {
        if (a.IsDead || b.IsDead)
        {
            return TradeCloseReason.Died;
        }

        if (!AreClose(a, b))
        {
            return TradeCloseReason.TooFar;
        }

        if (a.InCombat || b.InCombat)
        {
            return TradeCloseReason.InCombat;
        }

        return null;
    }

    /// <summary>Mesma zona e a até <see cref="TradeRules.RangeTiles"/> tiles (Chebyshev).</summary>
    private static bool AreClose(TraderInfo a, TraderInfo b) =>
        string.Equals(a.ZoneId, b.ZoneId, StringComparison.Ordinal)
        && Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y)) <= TradeRules.RangeTiles;

    private void CloseBoth(OpenTrade trade, TradeCloseReason reason)
    {
        Close(trade);
        _sessions.TrySend(trade.A, new TradeClosed(trade.NameB, reason));
        _sessions.TrySend(trade.B, new TradeClosed(trade.NameA, reason));
    }

    private void Close(OpenTrade trade)
    {
        _trades.Remove(trade);
        _tradeOf.Remove(trade.A);
        _tradeOf.Remove(trade.B);
    }

    private void SendState(OpenTrade trade)
    {
        _sessions.TrySend(
            trade.A, new TradeState(trade.Revision, trade.OfferA, trade.OfferB, trade.ConfirmedA, trade.ConfirmedB));
        _sessions.TrySend(
            trade.B, new TradeState(trade.Revision, trade.OfferB, trade.OfferA, trade.ConfirmedB, trade.ConfirmedA));
    }

    /// <summary>
    /// Diz se a sessão está ocupada com troca: numa troca aberta ou com um
    /// pedido de troca pendente, feito ou recebido. A loja de jogador usa
    /// para recusar a abertura (<c>ShopRejectReason.Busy</c>).
    /// </summary>
    public bool IsBusy(long sessionId) => _tradeOf.ContainsKey(sessionId) || HasRequest(sessionId);

    private bool HasRequest(long sessionId) => _requests.Exists(r => r.Requester == sessionId || r.Target == sessionId);

    private bool Reject(long sessionId, TradeRejectReason reason)
    {
        _sessions.TrySend(sessionId, new TradeRejected(reason));
        return false;
    }

    /// <summary>Pedido pendente, com os nomes guardados para as mensagens.</summary>
    private sealed record PendingRequest(
        long Requester, string RequesterName, long Target, string TargetName, TimeSpan ExpiresAt);

    /// <summary>Troca aberta: A pediu, B aceitou.</summary>
    private sealed class OpenTrade(long a, string nameA, long b, string nameB)
    {
        public long A { get; } = a;

        public string NameA { get; } = nameA;

        public long B { get; } = b;

        public string NameB { get; } = nameB;

        public int Revision { get; set; } = 1;

        public TradeOfferItem[] OfferA { get; set; } = [];

        public TradeOfferItem[] OfferB { get; set; } = [];

        public bool ConfirmedA { get; set; }

        public bool ConfirmedB { get; set; }

        /// <summary>O outro lado: a sessão, o nome dele e o nome de quem pergunta.</summary>
        public (long Partner, string PartnerName, string MyName) Other(long sessionId) =>
            sessionId == A ? (B, NameB, NameA) : (A, NameA, NameB);
    }
}
