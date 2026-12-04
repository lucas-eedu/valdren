using Valdren.Shared.Data;
using Valdren.Shared.Messages;
using Valdren.Shared.Parties;

namespace Valdren.Server.World;

/// <summary>
/// Loot de monstro na zona (ver <c>docs/tecnico/2026-12-04-auto-loot.md</c>):
/// o ponto único de entrega (<see cref="DeliverLoot"/>), o item no chão do
/// dono, pegar com <see cref="Interact"/>, a preferência de auto-loot da
/// sessão e o sumiço dos itens no chão vencidos.
/// </summary>
public sealed partial class Zone
{
    /// <summary>
    /// Tempo, em segundos, até o item no chão sumir. PROVISÓRIO
    /// (docs/design/2026-12-04-valores-provisorios-auto-loot.md).
    /// </summary>
    public const int GroundLootLifetimeSeconds = 120;

    /// <summary>Ids das entidades de item no chão presentes, na ordem das entidades.</summary>
    public IReadOnlyList<int> LootIds =>
        _entities.Where(e => e.Loot is not null).Select(e => e.Id).ToArray();

    /// <summary>Lê o item e a quantidade de um item no chão da zona, pelo id da entidade.</summary>
    /// <returns><c>false</c> se não há item no chão com esse id na zona.</returns>
    public bool TryGetLoot(int entityId, out string itemId, out int quantity, out long ownerSessionId)
    {
        if (_byId.TryGetValue(entityId, out var entity) && entity.Loot is { } loot)
        {
            itemId = loot.ItemId;
            quantity = loot.Quantity;
            ownerSessionId = loot.OwnerSessionId;
            return true;
        }

        itemId = string.Empty;
        quantity = 0;
        ownerSessionId = 0;
        return false;
    }

    /// <summary>
    /// Liga ou desliga o auto-loot do jogador da sessão e responde o
    /// <see cref="AutoLootState"/> só a ele. Vale também para o jogador morto.
    /// Sessão fora da zona: ignorado. Jogador sem preferências (entrou sem
    /// elas): ganha uma, que vai junto na troca de zona.
    /// </summary>
    /// <param name="sessionId">Sessão do jogador.</param>
    /// <param name="enabled"><c>true</c> liga; <c>false</c> desliga.</param>
    /// <returns><c>false</c> se a sessão não está na zona.</returns>
    public bool SetAutoLoot(long sessionId, bool enabled)
    {
        if (!_bySession.TryGetValue(sessionId, out var player))
        {
            return false;
        }

        player.LootPreferences ??= new LootPreferences();
        player.LootPreferences.AutoLoot = enabled;
        Send(player, new AutoLootState(enabled));
        return true;
    }

    /// <summary>Diz se o auto-loot do jogador da sessão está ligado; sessão fora da zona: <c>null</c>.</summary>
    public bool? AutoLootOf(long sessionId) =>
        _bySession.TryGetValue(sessionId, out var player) ? IsAutoLootOn(player) : null;

    /// <summary>
    /// Ponto único de entrega do loot de monstro para o jogador. Auto-loot
    /// ligado: vai ao inventário (um <see cref="InventorySlotChanged"/> por
    /// espaço mudado e o recálculo de <c>coletar</c>). Não coube, ou auto-loot
    /// desligado: cai no chão, no tile indicado (o do monstro), como item só
    /// do dono. Sempre um <see cref="ItemLooted"/> ao dono, com o destino.
    /// Jogador sem inventário: nada acontece (como antes).
    /// </summary>
    /// <param name="player">Dono do loot.</param>
    /// <param name="itemId">Id do item.</param>
    /// <param name="quantity">Quantidade (maior que zero).</param>
    /// <param name="x">Coluna do tile onde o item cai.</param>
    /// <param name="y">Fileira do tile onde o item cai.</param>
    private void DeliverLoot(Entity player, string itemId, int quantity, int x, int y)
    {
        if (player.Inventory is null || quantity <= 0)
        {
            return;
        }

        LootDestination destination;
        if (!IsAutoLootOn(player))
        {
            destination = LootDestination.GroundAutoLootOff;
        }
        else if (GiveItem(player, itemId, quantity))
        {
            destination = LootDestination.Inventory;
        }
        else
        {
            destination = LootDestination.GroundInventoryFull;
        }

        if (destination != LootDestination.Inventory)
        {
            DropLoot(player, itemId, quantity, x, y);
        }

        Send(player, new ItemLooted(itemId, quantity, destination));
    }

    /// <summary>
    /// Sorteio da tabela de loot do monstro (<c>drops</c>, #239) para um
    /// elegível do abate: cada item da lista, na ordem dos dados, com um
    /// sorteio do <c>_random</c> da zona; a chance tem o bônus de loot da zona
    /// quando há 2 ou mais elegíveis (<see cref="PartyRules.BonusedDropChance"/>).
    /// Cada sucesso entrega <c>quantity</c> unidades pelo <see cref="DeliverLoot"/>.
    /// Monstro sem <c>drops</c> não consome sorteio.
    /// </summary>
    /// <param name="player">Elegível do abate.</param>
    /// <param name="monster">Dados do monstro abatido.</param>
    /// <param name="eligibleCount">Quantos elegíveis o abate teve.</param>
    /// <param name="x">Coluna do tile do monstro morto (onde cai o loot que não vai ao inventário).</param>
    /// <param name="y">Fileira do tile do monstro morto.</param>
    private void RollMonsterDrops(Entity player, MonsterData monster, int eligibleCount, int x, int y)
    {
        foreach (var drop in monster.DropList)
        {
            var chance = PartyRules.BonusedDropChance(drop.ChancePercent, eligibleCount, _partyBonus.LootPercent);
            if (_random.Next(0, 100) >= chance)
            {
                continue;
            }

            DeliverLoot(player, drop.ItemId, drop.Quantity, x, y);
        }
    }

    /// <summary>
    /// Pedido de pegar o item no chão (pelo <see cref="Interact"/>): de outro
    /// jogador, longe demais ou sem espaço no inventário recusam com o
    /// <see cref="GatherRejected"/> e o item fica. Item sem dono (sessão de
    /// dono 0) é de quem pegar. Aceito: a quantidade vai
    /// ao inventário (mesmo que nenhuma missão precise mais dela), o
    /// progresso de <c>coletar</c> é recalculado e o item some para todos.
    /// </summary>
    private void PickUpLoot(Entity player, Entity item, GroundLoot loot)
    {
        if (loot.OwnerSessionId != 0 && loot.OwnerSessionId != player.SessionId)
        {
            Send(player, new GatherRejected(item.Id, GatherRejectReason.NotYours));
            return;
        }

        if (!IsInNpcRange(player, item))
        {
            Send(player, new GatherRejected(item.Id, GatherRejectReason.OutOfRange));
            return;
        }

        if (!GiveItem(player, loot.ItemId, loot.Quantity))
        {
            Send(player, new GatherRejected(item.Id, GatherRejectReason.InventoryFull));
            return;
        }

        RemoveGroundLoot(item);
    }

    /// <summary>Auto-loot do jogador: as preferências dele; sem elas, ligado.</summary>
    private static bool IsAutoLootOn(Entity player) => player.LootPreferences?.AutoLoot ?? true;

    /// <summary>
    /// Põe o item no chão: entidade nova (id novo do alocador)
    /// <see cref="EntityKind.Gatherable"/>, com o nome do item, nível 1,
    /// parada e sem combate, no tile indicado; quem vê o tile recebe o
    /// <see cref="EntitySpawned"/>. Some em <see cref="GroundLootLifetimeSeconds"/>.
    /// Sem dono (<paramref name="owner"/> nulo, a queda da morte com karma, ver
    /// <c>docs/tecnico/pvp.md</c>): o item fica com a sessão de dono 0 e
    /// qualquer jogador pega.
    /// </summary>
    private void DropLoot(Entity? owner, string itemId, int quantity, int x, int y)
    {
        var name = _npcData is not null && _npcData.TryGetItem(itemId, out var item) ? item.Name : itemId;
        var entity = new Entity(_ids.Next(), sessionId: 0, hasSession: false, name, EntityKind.Gatherable, 1, x, y)
        {
            Loot = new GroundLoot(
                itemId,
                quantity,
                owner?.SessionId ?? 0,
                owner?.Id ?? 0,
                _clock.Elapsed + TimeSpan.FromSeconds(GroundLootLifetimeSeconds)),
        };
        Register(entity);
        AnnounceArrival(entity);
    }

    /// <summary>
    /// O item no chão saiu (pego ou vencido): sai da zona e dos setores,
    /// quem o via recebe o <see cref="EntityDespawned"/> e quem o tinha como
    /// alvo fica sem alvo.
    /// </summary>
    private void RemoveGroundLoot(Entity item)
    {
        _entities.Remove(item);
        _byId.Remove(item.Id);
        _sectors.Remove(item.Id);

        var despawned = new EntityDespawned(item.Id);
        foreach (var other in _entities)
        {
            if (other.TargetId == item.Id)
            {
                other.TargetId = null;
            }

            if (other.HasSession && Sees(other, item.X, item.Y))
            {
                Send(other, despawned);
            }
        }
    }

    /// <summary>Fase do sumiço: itens no chão cujo tempo venceu saem da zona.</summary>
    private void ProcessLootExpiry(TimeSpan now)
    {
        var expired = _entities.Where(e => e.Loot is { } loot && now >= loot.ExpiresAt).ToArray();
        foreach (var entity in expired)
        {
            RemoveGroundLoot(entity);
        }
    }

    /// <summary>Dados de um item no chão: o item, a quantidade, o dono e quando some.</summary>
    /// <param name="ItemId">Id do item.</param>
    /// <param name="Quantity">Quantidade.</param>
    /// <param name="OwnerSessionId">Sessão do dono (só ele pega); 0 é sem dono (qualquer jogador pega).</param>
    /// <param name="OwnerEntityId">Id da entidade do dono; 0 sem dono.</param>
    /// <param name="ExpiresAt">Instante em que o item some.</param>
    private sealed record GroundLoot(string ItemId, int Quantity, long OwnerSessionId, int OwnerEntityId, TimeSpan ExpiresAt);
}
