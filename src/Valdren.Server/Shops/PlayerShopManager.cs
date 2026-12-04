using Valdren.Server.Characters;
using Valdren.Server.Network;
using Valdren.Server.Trades;
using Valdren.Shared.Data;
using Valdren.Shared.Messages;
using Valdren.Shared.Shops;

namespace Valdren.Server.Shops;

/// <summary>
/// Lojas de jogador (ver <c>docs/tecnico/2026-12-04-lojas-de-jogador.md</c>):
/// abertura, consulta, negócios, fechamento e a linha de log. Vive só na
/// memória.
/// </summary>
/// <remarks>
/// Uso exclusivo da thread do ciclo, sem trava, chaveado por sessão. Um
/// jogador tem no máximo uma loja aberta; cada abertura ganha um id novo. A
/// abertura não reserva nada: cada negócio confere de novo os dois
/// inventários. O negócio executa no mesmo passo do pedido: os dois
/// inventários mudam juntos (<see cref="ShopExchange"/>) e as duas cópias
/// saem juntas para o gravador (<see cref="ICharacterSnapshotSink.SubmitTogether"/>).
/// Testável sem rede, com relógio, diretório e gravador falsos.
/// </remarks>
public sealed class PlayerShopManager
{
    private readonly IClock _clock;
    private readonly ISessionControl _sessions;
    private readonly IShopDirectory _directory;
    private readonly GameData _gameData;
    private readonly TradeManager _trades;
    private readonly ICharacterSnapshotSink _saver;
    private readonly TextWriter _log;

    private readonly Dictionary<long, OpenShop> _bySession = new();

    // Lista para a ordem estável da conferência a cada passo (ordem de abertura).
    private readonly List<OpenShop> _shops = [];
    private int _nextShopId = 1;

    /// <summary>Cria o gerenciador de lojas.</summary>
    /// <param name="clock">Relógio do ciclo (instante de abertura de cada loja).</param>
    /// <param name="sessions">Rede: envio das mensagens de loja.</param>
    /// <param name="directory">Jogadores em jogo, zona segura, cópias e placas.</param>
    /// <param name="gameData">Dados do jogo: os itens.</param>
    /// <param name="trades">Trocas: quem está ocupado com troca não abre loja.</param>
    /// <param name="saver">Quem grava as duas cópias juntas depois de cada negócio.</param>
    /// <param name="log">Log do servidor: uma linha por negócio.</param>
    public PlayerShopManager(
        IClock clock,
        ISessionControl sessions,
        IShopDirectory directory,
        GameData gameData,
        TradeManager trades,
        ICharacterSnapshotSink saver,
        TextWriter log)
    {
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(sessions);
        ArgumentNullException.ThrowIfNull(directory);
        ArgumentNullException.ThrowIfNull(gameData);
        ArgumentNullException.ThrowIfNull(trades);
        ArgumentNullException.ThrowIfNull(saver);
        ArgumentNullException.ThrowIfNull(log);

        _clock = clock;
        _sessions = sessions;
        _directory = directory;
        _gameData = gameData;
        _trades = trades;
        _saver = saver;
        _log = log;
    }

    /// <summary>Quantidade de lojas abertas.</summary>
    public int OpenShopCount => _shops.Count;

    /// <summary>Diz se a sessão tem loja aberta.</summary>
    public bool HasShop(long sessionId) => _bySession.ContainsKey(sessionId);

    /// <summary>Id da loja aberta da sessão; 0 sem loja.</summary>
    public int ShopIdOf(long sessionId) => _bySession.TryGetValue(sessionId, out var shop) ? shop.Id : 0;

    /// <summary>Instante (relógio do ciclo) em que a loja da sessão abriu; <c>null</c> sem loja.</summary>
    public TimeSpan? OpenedAtOf(long sessionId) => _bySession.TryGetValue(sessionId, out var shop) ? shop.OpenedAt : null;

    /// <summary>
    /// Abre a loja da sessão. Quem pede fora do jogo: ignorado sem resposta.
    /// Recusas, nesta ordem, só a quem pediu, sem mudar nada:
    /// <see cref="ShopRejectReason.InvalidKind"/>, <see cref="ShopRejectReason.Dead"/>,
    /// <see cref="ShopRejectReason.NotInSafeZone"/>, <see cref="ShopRejectReason.InCombat"/>,
    /// <see cref="ShopRejectReason.AlreadyOpen"/>, <see cref="ShopRejectReason.Busy"/>
    /// (<see cref="TradeManager.IsBusy"/>), <see cref="ShopRejectReason.InvalidTitle"/>
    /// e as de <see cref="ShopRules.ValidateListings"/>. Aceita: a loja ganha
    /// um id novo, o dono recebe o <see cref="ShopContents"/> e quem vê o tile
    /// recebe o <see cref="ShopSign"/>.
    /// </summary>
    /// <returns><c>true</c> se a loja abriu.</returns>
    public bool Open(long sessionId, PlayerShopKind kind, string? title, IReadOnlyList<ShopListing>? listings)
    {
        if (!_directory.TryGetPlayer(sessionId, out var me))
        {
            return false;
        }

        if (!ShopRules.IsValidKind(kind))
        {
            return Reject(sessionId, ShopRejectReason.InvalidKind);
        }

        if (me.IsDead)
        {
            return Reject(sessionId, ShopRejectReason.Dead);
        }

        if (!_directory.IsInSafeZone(sessionId))
        {
            return Reject(sessionId, ShopRejectReason.NotInSafeZone);
        }

        if (me.InCombat)
        {
            return Reject(sessionId, ShopRejectReason.InCombat);
        }

        if (_bySession.ContainsKey(sessionId))
        {
            return Reject(sessionId, ShopRejectReason.AlreadyOpen);
        }

        if (_trades.IsBusy(sessionId))
        {
            return Reject(sessionId, ShopRejectReason.Busy);
        }

        if (!ShopRules.NormalizeTitle(title, out var normalizedTitle))
        {
            return Reject(sessionId, ShopRejectReason.InvalidTitle);
        }

        if (ShopRules.ValidateListings(kind, listings, me.Inventory, _gameData) is { } reason)
        {
            return Reject(sessionId, reason);
        }

        var shop = new OpenShop(
            _nextShopId++,
            sessionId,
            me.EntityId,
            me.CharacterId,
            me.Name,
            kind,
            normalizedTitle,
            me.ZoneId,
            _clock.Elapsed,
            listings!.Select(l => new ShopListing(l.ItemId, l.Quantity, l.UnitPrice)).ToArray());
        _shops.Add(shop);
        _bySession[sessionId] = shop;
        _sessions.TrySend(sessionId, ContentsOf(shop));
        _directory.SetShopSign(sessionId, shop.Kind, shop.Title);
        return true;
    }

    /// <summary>
    /// Pedido de ver a loja do jogador com a entidade. Quem pede fora do jogo:
    /// ignorado. Entidade sem loja: <see cref="ShopRejectReason.ShopNotFound"/>;
    /// a própria: o dono recebe o próprio <see cref="ShopContents"/>; outra
    /// zona ou a mais de <see cref="ShopRules.RangeTiles"/> tiles:
    /// <see cref="ShopRejectReason.TooFar"/>; senão, o <see cref="ShopContents"/>.
    /// </summary>
    /// <returns><c>true</c> se o conteúdo foi enviado.</returns>
    public bool View(long sessionId, int ownerEntityId)
    {
        if (!_directory.TryGetPlayer(sessionId, out var me))
        {
            return false;
        }

        if (FindByEntity(ownerEntityId) is not { } shop || !_directory.TryGetPlayer(shop.Session, out var owner))
        {
            return Reject(sessionId, ShopRejectReason.ShopNotFound);
        }

        if (shop.Session != sessionId && !AreClose(me, owner))
        {
            return Reject(sessionId, ShopRejectReason.TooFar);
        }

        _sessions.TrySend(sessionId, ContentsOf(shop));
        return true;
    }

    /// <summary>
    /// Negócio da sessão (o cliente) na loja do jogador com a entidade. Quem
    /// pede fora do jogo: ignorado. Recusas, nesta ordem, sem mudar nada:
    /// <see cref="ShopRejectReason.InvalidQuantity"/>, <see cref="ShopRejectReason.ShopNotFound"/>,
    /// <see cref="ShopRejectReason.ShopChanged"/> (id da loja, índice ou preço;
    /// seguido do <see cref="ShopContents"/> atual), <see cref="ShopRejectReason.OwnShop"/>,
    /// <see cref="ShopRejectReason.Dead"/>, <see cref="ShopRejectReason.InCombat"/>,
    /// <see cref="ShopRejectReason.TooFar"/> e <see cref="ShopRejectReason.SoldOut"/>
    /// (seguido do <see cref="ShopContents"/> atual). Depois, o
    /// <see cref="ShopExchange"/>: falha vira <see cref="ShopRejected"/> com o
    /// motivo, sem mudar nenhum inventário. No sucesso, em ordem: os
    /// <see cref="InventorySlotChanged"/> do cliente e do dono, o resto da
    /// entrada cai, o <see cref="ShopDealCompleted"/> aos dois, o
    /// <see cref="ShopContents"/> ao cliente e ao dono, a linha de log, as
    /// duas cópias juntas ao gravador e, com tudo esgotado, o fechamento com
    /// <see cref="ShopCloseReason.Completed"/>.
    /// </summary>
    /// <returns><c>true</c> se o negócio foi feito.</returns>
    public bool Deal(long sessionId, int ownerEntityId, int shopId, int listingIndex, int quantity, int unitPrice)
    {
        if (!_directory.TryGetPlayer(sessionId, out var me))
        {
            return false;
        }

        if (quantity < 1)
        {
            return Reject(sessionId, ShopRejectReason.InvalidQuantity);
        }

        if (FindByEntity(ownerEntityId) is not { } shop || !_directory.TryGetPlayer(shop.Session, out var owner))
        {
            return Reject(sessionId, ShopRejectReason.ShopNotFound);
        }

        if (shop.Id != shopId
            || listingIndex < 0
            || listingIndex >= shop.Listings.Length
            || shop.Listings[listingIndex].UnitPrice != unitPrice)
        {
            Reject(sessionId, ShopRejectReason.ShopChanged);
            _sessions.TrySend(sessionId, ContentsOf(shop));
            return false;
        }

        if (shop.Session == sessionId)
        {
            return Reject(sessionId, ShopRejectReason.OwnShop);
        }

        if (me.IsDead)
        {
            return Reject(sessionId, ShopRejectReason.Dead);
        }

        if (me.InCombat)
        {
            return Reject(sessionId, ShopRejectReason.InCombat);
        }

        if (!AreClose(me, owner))
        {
            return Reject(sessionId, ShopRejectReason.TooFar);
        }

        var listing = shop.Listings[listingIndex];
        if (quantity > listing.Quantity)
        {
            Reject(sessionId, ShopRejectReason.SoldOut);
            _sessions.TrySend(sessionId, ContentsOf(shop));
            return false;
        }

        var result = ShopExchange.TryExecute(
            shop.Kind, owner.Inventory, me.Inventory, listing.ItemId, quantity, listing.UnitPrice, _gameData);
        if (!result.Success)
        {
            return Reject(sessionId, result.Failure!.Value);
        }

        SendSlots(sessionId, me, result.ChangedCustomerSlots);
        SendSlots(shop.Session, owner, result.ChangedOwnerSlots);
        shop.Listings[listingIndex] = listing with { Quantity = listing.Quantity - quantity };

        _sessions.TrySend(
            sessionId,
            new ShopDealCompleted(shop.OwnerEntityId, listing.ItemId, quantity, result.Total, result.Tax, owner.Name, false));
        _sessions.TrySend(
            shop.Session,
            new ShopDealCompleted(shop.OwnerEntityId, listing.ItemId, quantity, result.Total, result.Tax, me.Name, true));

        var contents = ContentsOf(shop);
        _sessions.TrySend(sessionId, contents);
        _sessions.TrySend(shop.Session, contents);

        var (seller, buyer) = shop.Kind == PlayerShopKind.Sell ? (owner, me) : (me, owner);
        _log.WriteLine(LogLine(owner, seller, buyer, listing.ItemId, quantity, result.Total, result.Tax));

        // As duas cópias saem juntas, no mesmo passo, antes de qualquer outro salvamento dos dois.
        if (_directory.Snapshot(shop.Session) is { } ownerSnapshot && _directory.Snapshot(sessionId) is { } customerSnapshot)
        {
            _saver.SubmitTogether([ownerSnapshot, customerSnapshot]);
        }

        if (shop.Listings.All(l => l.Quantity <= 0))
        {
            Close(shop, ShopCloseReason.Completed, notify: true);
        }

        return true;
    }

    /// <summary>
    /// Fechamento pelo dono. Quem pede fora do jogo: ignorado. Sem loja:
    /// <see cref="ShopRejectReason.ShopNotFound"/>. Com loja: o dono recebe
    /// <see cref="ShopClosed"/> com <see cref="ShopCloseReason.Closed"/> e quem
    /// vê o tile recebe o <see cref="ShopSign"/> vazio.
    /// </summary>
    /// <returns><c>true</c> se a loja fechou.</returns>
    public bool Close(long sessionId)
    {
        if (!_directory.TryGetPlayer(sessionId, out _))
        {
            return false;
        }

        if (!_bySession.TryGetValue(sessionId, out var shop))
        {
            return Reject(sessionId, ShopRejectReason.ShopNotFound);
        }

        Close(shop, ShopCloseReason.Closed, notify: true);
        return true;
    }

    /// <summary>
    /// O dono pediu para andar (intenção de movimento com direção): a loja
    /// fecha com <see cref="ShopCloseReason.Moved"/>. Sem loja, nada acontece.
    /// </summary>
    /// <returns><c>true</c> se a loja fechou.</returns>
    public bool OwnerMoved(long sessionId)
    {
        if (!_bySession.TryGetValue(sessionId, out var shop))
        {
            return false;
        }

        Close(shop, ShopCloseReason.Moved, notify: true);
        return true;
    }

    /// <summary>
    /// Desconexão da sessão, antes do salvamento dela: a loja fecha sem
    /// mensagem ao dono; quem vê o tile recebe o <see cref="ShopSign"/> vazio.
    /// Nada muda nos inventários.
    /// </summary>
    public void Remove(long sessionId)
    {
        if (_bySession.TryGetValue(sessionId, out var shop))
        {
            Close(shop, ShopCloseReason.Closed, notify: false);
        }
    }

    /// <summary>
    /// Conferência a cada passo, depois das mortes e das trocas de zona: loja
    /// de dono fora do jogo fecha sem mensagem; de dono morto, com
    /// <see cref="ShopCloseReason.Died"/>; de dono fora da zona da loja, com
    /// <see cref="ShopCloseReason.Moved"/>.
    /// </summary>
    public void Check()
    {
        foreach (var shop in _shops.ToArray())
        {
            if (!_directory.TryGetPlayer(shop.Session, out var owner))
            {
                Close(shop, ShopCloseReason.Closed, notify: false);
            }
            else if (owner.IsDead)
            {
                Close(shop, ShopCloseReason.Died, notify: true);
            }
            else if (!string.Equals(owner.ZoneId, shop.ZoneId, StringComparison.Ordinal))
            {
                Close(shop, ShopCloseReason.Moved, notify: true);
            }
        }
    }

    /// <summary>
    /// A linha de log do negócio:
    /// <c>Negócio na loja de &lt;dono&gt; (personagem &lt;id&gt;): &lt;vendedor&gt; (personagem &lt;id&gt;) vendeu &lt;item&gt; x&lt;q&gt; a &lt;comprador&gt; (personagem &lt;id&gt;) por &lt;total&gt; de ouro (taxa &lt;t&gt;).</c>
    /// </summary>
    public static string LogLine(
        TraderInfo owner, TraderInfo seller, TraderInfo buyer, string itemId, int quantity, int total, int tax)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(seller);
        ArgumentNullException.ThrowIfNull(buyer);

        return $"Negócio na loja de {owner.Name} (personagem {owner.CharacterId}): "
            + $"{seller.Name} (personagem {seller.CharacterId}) vendeu {itemId} x{quantity} "
            + $"a {buyer.Name} (personagem {buyer.CharacterId}) por {total} de ouro (taxa {tax}).";
    }

    private OpenShop? FindByEntity(int entityId) => _shops.Find(s => s.OwnerEntityId == entityId);

    private void Close(OpenShop shop, ShopCloseReason reason, bool notify)
    {
        _shops.Remove(shop);
        _bySession.Remove(shop.Session);
        if (notify)
        {
            _sessions.TrySend(shop.Session, new ShopClosed(reason));
        }

        _directory.SetShopSign(shop.Session, PlayerShopKind.Unknown, string.Empty);
    }

    private static ShopContents ContentsOf(OpenShop shop) => new(
        shop.OwnerEntityId,
        shop.Id,
        shop.Kind,
        shop.Title,
        shop.OwnerName,
        shop.Listings.Select(l => l with { }).ToArray());

    /// <summary>Mesma zona e a até <see cref="ShopRules.RangeTiles"/> tiles (Chebyshev).</summary>
    private static bool AreClose(TraderInfo a, TraderInfo b) =>
        string.Equals(a.ZoneId, b.ZoneId, StringComparison.Ordinal)
        && Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y)) <= ShopRules.RangeTiles;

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

    private bool Reject(long sessionId, ShopRejectReason reason)
    {
        _sessions.TrySend(sessionId, new ShopRejected(reason));
        return false;
    }

    /// <summary>Loja aberta: o dono, o tipo, o título, a zona e as entradas com o que resta.</summary>
    private sealed class OpenShop(
        int id,
        long session,
        int ownerEntityId,
        long ownerCharacterId,
        string ownerName,
        PlayerShopKind kind,
        string title,
        string zoneId,
        TimeSpan openedAt,
        ShopListing[] listings)
    {
        public int Id { get; } = id;

        public long Session { get; } = session;

        public int OwnerEntityId { get; } = ownerEntityId;

        public long OwnerCharacterId { get; } = ownerCharacterId;

        public string OwnerName { get; } = ownerName;

        public PlayerShopKind Kind { get; } = kind;

        public string Title { get; } = title;

        public string ZoneId { get; } = zoneId;

        public TimeSpan OpenedAt { get; } = openedAt;

        /// <summary>Entradas na ordem da abertura; a quantidade é o que resta.</summary>
        public ShopListing[] Listings { get; } = listings;
    }
}
