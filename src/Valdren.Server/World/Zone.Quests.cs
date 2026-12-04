using Valdren.Shared.Data;
using Valdren.Shared.Messages;
using Valdren.Shared.Quests;
using Valdren.Shared.World;

namespace Valdren.Server.World;

/// <summary>Um ponto <c>local</c> resolvido de uma zona.</summary>
/// <param name="Id">Id do lugar (único no mundo).</param>
/// <param name="X">Coluna do tile do ponto.</param>
/// <param name="Y">Fileira do tile do ponto.</param>
/// <param name="Radius">Raio de chegada, em tiles (Chebyshev).</param>
public readonly record struct QuestLocal(string Id, int X, int Y, int Radius);

/// <summary>
/// Missões na zona (ver <c>docs/tecnico/missoes.md</c>): aceitar, entregar e
/// abandonar, o avanço dos objetivos (<c>falar</c> ao conversar,
/// <c>derrotar</c> no abate, <c>chefe</c> na morte do chefe para todos da
/// tabela de dano dele, <c>coletar</c> pelo inventário,
/// <c>ir_ate</c> pela posição), a queda de item de missão, os pontos de
/// coleta e os marcadores dos NPCs. As regras são de <see cref="QuestRules"/>;
/// aqui elas só são aplicadas. O estado das missões e o inventário são as
/// mesmas instâncias do personagem em jogo (<see cref="PlayerCombatant.Quests"/>
/// e <see cref="PlayerCombatant.Inventory"/>); jogador sem elas não tem nada de missão.
/// </summary>
public sealed partial class Zone
{
    private readonly List<GatherPoint> _gatherPoints = [];
    private readonly List<QuestLocal> _locals = [];
    private readonly List<long> _pendingQuestSaves = [];
    private readonly List<QuestReward> _pendingRewards = [];
    private long[] _questSavesInStep = [];

    /// <summary>
    /// Sessões que aceitaram, entregaram ou abandonaram missão desde o
    /// <see cref="Step"/> anterior (os pedidos chegam antes do passo), sem
    /// repetição; o <see cref="Valdren.Server.GameStep"/> as salva. A lista é
    /// refeita no começo de cada <see cref="Step"/>.
    /// </summary>
    public IReadOnlyList<long> QuestSaveSessions => _questSavesInStep;

    /// <summary>Pontos <c>local</c> da zona, na ordem do mapa.</summary>
    public IReadOnlyList<QuestLocal> Locals => _locals;

    /// <summary>Ids das entidades de item de coleta presentes, na ordem das entidades.</summary>
    public IReadOnlyList<int> GatherableIds =>
        _entities.Where(e => e.Gather is not null).Select(e => e.Id).ToArray();

    /// <summary>Lê o último marcador de missão enviado ao jogador para o NPC.</summary>
    /// <returns><see cref="QuestMarker.None"/> se não há marcador (ou a sessão não está na zona).</returns>
    public QuestMarker MarkerSentTo(long sessionId, int npcEntityId) =>
        _bySession.TryGetValue(sessionId, out var player) && player.Markers.TryGetValue(npcEntityId, out var marker)
            ? marker
            : QuestMarker.None;

    /// <summary>
    /// Ação <c>aceitar_missao</c>. Sessão fora da zona, jogador morto ou sem
    /// estado de missões: ignorado. Senão, a primeira regra de
    /// <see cref="QuestRules.CheckAccept"/> que falha manda o
    /// <see cref="QuestRejected"/> só ao jogador e o diálogo continua. Aceito:
    /// a missão entra nas ativas com o progresso inicial, o jogador recebe o
    /// <see cref="QuestAccepted"/>, o diálogo fecha, os marcadores são
    /// recalculados e a sessão vai para <see cref="QuestSaveSessions"/>.
    /// </summary>
    /// <param name="sessionId">Sessão do jogador.</param>
    /// <param name="npcEntityId">Id da entidade do NPC.</param>
    /// <param name="questId">Id da missão da escolha.</param>
    /// <returns><c>true</c> quando aceitou (o diálogo fechou); <c>false</c> na recusa ou quando ignorado.</returns>
    public bool AcceptQuest(long sessionId, int npcEntityId, string? questId)
    {
        if (!_bySession.TryGetValue(sessionId, out var player) || IsDeadPlayer(player) || player.Quests is not { } log)
        {
            return false;
        }

        QuestData? quest = null;
        _npcData?.TryGetQuest(questId, out quest);
        var (npcId, distance) = NpcOf(player, npcEntityId);
        if (QuestRules.CheckAccept(quest, npcId, distance, _npcRange, player.Level, log) is { } reason)
        {
            Send(player, new QuestRejected(questId ?? string.Empty, reason));
            return false;
        }

        var progress = QuestRules.InitialProgress(quest!, CountOf(player));
        log.Start(quest!.Id, progress);
        Send(player, new QuestAccepted(quest.Id, progress));
        CloseDialog(player);
        RefreshMarkers(player);
        MarkQuestSave(player);
        return true;
    }

    /// <summary>
    /// Ação <c>entregar_missao</c>. Mesmo tratamento de
    /// <see cref="AcceptQuest"/>, com as regras de
    /// <see cref="QuestRules.CheckDeliver"/> e a regra 7: a troca de
    /// <see cref="QuestRules.DeliveryExchange"/> (itens de <c>coletar</c>
    /// saindo, itens de recompensa entrando) tem de caber no inventário
    /// (<see cref="Valdren.Shared.Items.Inventory.TryExchange"/>); senão,
    /// <see cref="QuestRejected"/> com <see cref="QuestRejectReason.InventoryFull"/>,
    /// o diálogo continua e nada muda. Aceito: um
    /// <see cref="InventorySlotChanged"/> por espaço mudado, o recálculo de
    /// <c>coletar</c> das outras missões ativas para os itens retirados e os
    /// adicionados (item de missão pode ser recompensa), a missão vai para as concluídas,
    /// o jogador recebe o <see cref="QuestCompleted"/>, o diálogo fecha, os
    /// marcadores são recalculados, a sessão vai para
    /// <see cref="QuestSaveSessions"/> e a recompensa fica pendente em
    /// <see cref="TakeQuestRewards"/> (a experiência é do passo).
    /// </summary>
    /// <returns><c>true</c> quando entregou (o diálogo fechou); <c>false</c> na recusa ou quando ignorado.</returns>
    public bool DeliverQuest(long sessionId, int npcEntityId, string? questId)
    {
        if (!_bySession.TryGetValue(sessionId, out var player) || IsDeadPlayer(player) || player.Quests is not { } log)
        {
            return false;
        }

        QuestData? quest = null;
        _npcData?.TryGetQuest(questId, out quest);
        var (npcId, distance) = NpcOf(player, npcEntityId);
        if (QuestRules.CheckDeliver(quest, npcId, distance, _npcRange, log) is { } reason)
        {
            Send(player, new QuestRejected(questId ?? string.Empty, reason));
            return false;
        }

        var (remove, add) = QuestRules.DeliveryExchange(quest!, player.ClassId);
        IReadOnlyList<int> changedSlots = [];
        if (remove.Count > 0 || add.Count > 0)
        {
            var change = player.Inventory?.TryExchange(remove, add);
            if (change is not { Success: true })
            {
                Send(player, new QuestRejected(quest!.Id, QuestRejectReason.InventoryFull));
                return false;
            }

            changedSlots = change.ChangedSlots;
        }

        // A missão sai das ativas antes da recontagem: só as outras ativas
        // recebem QuestProgress pelos itens que saíram e pelos que entraram
        // (item de missão pode ser recompensa, #131).
        log.Complete(quest!.Id);
        SendSlots(player, changedSlots);
        foreach (var itemId in remove.Select(r => r.ItemId).Concat(add.Select(a => a.ItemId)).Distinct(StringComparer.Ordinal))
        {
            RecountCollect(player, itemId);
        }

        Send(player, new QuestCompleted(quest.Id));
        CloseDialog(player);
        RefreshMarkers(player);
        MarkQuestSave(player);

        // Só os itens que de fato entraram (os da classe e os sem classe).
        _pendingRewards.Add(new QuestReward(
            sessionId, quest.Id, quest.RewardsOrNone.Experience, QuestRules.RewardItemsFor(quest, player.ClassId)));
        return true;
    }

    /// <summary>
    /// Tira e devolve as recompensas de missão pendentes (entregas aceitas
    /// desde a última chamada), na ordem das entregas. O
    /// <see cref="Valdren.Server.GameStep"/> chama logo depois de cada
    /// escolha de diálogo.
    /// </summary>
    public IReadOnlyList<QuestReward> TakeQuestRewards()
    {
        if (_pendingRewards.Count == 0)
        {
            return [];
        }

        var taken = _pendingRewards.ToArray();
        _pendingRewards.Clear();
        return taken;
    }

    /// <summary>
    /// Pedido de abandonar a missão. Sessão fora da zona, jogador morto ou
    /// sem estado de missões: ignorado. Missão não ativa:
    /// <see cref="QuestRejected"/> com <see cref="QuestRejectReason.NotActive"/>.
    /// Aceito: saem do inventário todas as unidades dos itens de
    /// <c>coletar</c> da missão, a missão sai das ativas (sem entrar nas
    /// concluídas), o jogador recebe o <see cref="QuestAbandoned"/>, os
    /// marcadores são recalculados e a sessão vai para <see cref="QuestSaveSessions"/>.
    /// </summary>
    public void AbandonQuest(long sessionId, string? questId)
    {
        if (!_bySession.TryGetValue(sessionId, out var player) || IsDeadPlayer(player) || player.Quests is not { } log)
        {
            return;
        }

        if (!log.IsActive(questId))
        {
            Send(player, new QuestRejected(questId ?? string.Empty, QuestRejectReason.NotActive));
            return;
        }

        if (_npcData is not null && _npcData.TryGetQuest(questId, out var quest))
        {
            foreach (var objective in quest.Objectives)
            {
                if (objective.Type == QuestObjectiveType.Collect
                    && objective.ItemId is { } itemId
                    && player.Inventory is { } inventory
                    && inventory.CountOf(itemId) is var count and > 0)
                {
                    RemoveItem(player, itemId, count);
                }
            }
        }

        log.Remove(questId);
        Send(player, new QuestAbandoned(questId!));
        RefreshMarkers(player);
        MarkQuestSave(player);
    }

    /// <summary>
    /// Confere os objetivos <c>ir_ate</c> do jogador da sessão contra os
    /// pontos <c>local</c> da zona (chegada na zona pela entrada no mundo;
    /// a troca de zona e o renascimento já conferem sozinhos). Sessão fora da
    /// zona: nada acontece.
    /// </summary>
    public void CheckLocals(long sessionId)
    {
        if (_bySession.TryGetValue(sessionId, out var player))
        {
            CheckLocals(player);
        }
    }

    /// <summary>Começo do passo: os salvamentos de missão pendentes passam a ser os do passo.</summary>
    private void RollQuestSaves()
    {
        _questSavesInStep = _pendingQuestSaves.ToArray();
        _pendingQuestSaves.Clear();
    }

    private void MarkQuestSave(Entity player)
    {
        if (!_pendingQuestSaves.Contains(player.SessionId))
        {
            _pendingQuestSaves.Add(player.SessionId);
        }
    }

    /// <summary>Id do NPC (de <c>data/npcs.json</c>) e a distância até ele; NPC fora da zona: nulo e longe.</summary>
    private (string? NpcId, int Distance) NpcOf(Entity player, int npcEntityId) =>
        _byId.TryGetValue(npcEntityId, out var npc) && npc.Npc is { } data
            ? (data.Id, TileDistance.Chebyshev(player.X, player.Y, npc.X, npc.Y))
            : (null, int.MaxValue);

    private static Func<string, int> CountOf(Entity player) =>
        itemId => player.Inventory?.CountOf(itemId) ?? 0;

    /// <summary>Contexto das escolhas de missão para o diálogo do jogador com o NPC; nulo sem missões.</summary>
    private QuestChoiceContext? QuestContextOf(Entity player, NpcData npc) =>
        _npcData is not null && player.Quests is { } log ? new QuestChoiceContext(_npcData, log, npc.Id) : null;

    /// <summary>
    /// Avanço de <c>falar</c>: chamado quando a conversa com o NPC é aceita,
    /// antes das escolhas visíveis serem calculadas.
    /// </summary>
    private void OnTalk(Entity player, NpcData npc) =>
        Advance(player, o => o.Type == QuestObjectiveType.Talk && string.Equals(o.NpcId, npc.Id, StringComparison.Ordinal));

    /// <summary>
    /// Abate de monstro de ponto, para quem recebe a experiência e, em grupo,
    /// para cada membro elegível (chamado na ordem dos elegíveis, ver
    /// <c>docs/tecnico/grupo.md</c>): avança <c>derrotar</c> do monstro das
    /// missões ativas do jogador e, em monstro que não é chefe, sorteia as
    /// quedas de item de missão dos objetivos <c>coletar</c> incompletos dele,
    /// cada um com o próprio sorteio (ver <see cref="RollQuestDrops"/>). O
    /// <c>chefe</c> e as quedas de item de missão de um monstro chefe não
    /// saem aqui: vêm de <see cref="OnBossCredited"/>, para todos do crédito
    /// do chefe (decisão do dono, #132; ver <c>docs/tecnico/chefes.md</c>);
    /// de monstro que não é chefe, avançam junto, como antes.
    /// </summary>
    /// <param name="player">Quem recebe o abate.</param>
    /// <param name="monster">Dados do monstro.</param>
    /// <param name="x">Coluna do tile do monstro morto (onde cai o loot que não vai ao inventário).</param>
    /// <param name="y">Fileira do tile do monstro morto.</param>
    private void OnMonsterKilled(Entity player, MonsterData monster, int x, int y)
    {
        if (player.Quests is not { } log || _npcData is null)
        {
            return;
        }

        // As chances valem pelo estado antes do abate: só objetivo incompleto sorteia.
        // Em chefe, as quedas saem em OnBossCredited, para todos do crédito (#132).
        IReadOnlyList<(string ItemId, int ChancePercent)> drops = monster.Boss
            ? []
            : QuestRules.DropChances(_npcData, log, monster.Id);

        var withBoss = !monster.Boss;
        Advance(
            player,
            o => (o.Type == QuestObjectiveType.Defeat || (withBoss && o.Type == QuestObjectiveType.Boss))
                && string.Equals(o.MonsterId, monster.Id, StringComparison.Ordinal));

        RollQuestDrops(player, drops, x, y);
    }

    /// <summary>
    /// Crédito do <c>chefe</c> na morte de um monstro chefe, uma vez por
    /// jogador do crédito (ver <see cref="BossCreditOf"/>): avança os
    /// objetivos <c>chefe</c> do monstro nas missões ativas do jogador e,
    /// logo depois, sorteia as quedas de item de missão do chefe para ele
    /// (ver <see cref="RollQuestDrops"/>). Assim quem recebe o crédito também
    /// recebe o item, vivo ou morto (decisão do dono em 2026-12-02, #132).
    /// PROVISÓRIO (docs/design/2026-12-02-valores-provisorios-chefes.md).
    /// </summary>
    /// <param name="player">Jogador do crédito.</param>
    /// <param name="monster">Dados do chefe.</param>
    /// <param name="x">Coluna do tile do chefe morto (onde cai o loot que não vai ao inventário).</param>
    /// <param name="y">Fileira do tile do chefe morto.</param>
    private void OnBossCredited(Entity player, MonsterData monster, int x, int y)
    {
        if (player.Quests is not { } log || _npcData is null)
        {
            return;
        }

        // As chances valem pelo estado antes do crédito: só objetivo incompleto sorteia.
        var drops = QuestRules.DropChances(_npcData, log, monster.Id);

        Advance(
            player,
            o => o.Type == QuestObjectiveType.Boss && string.Equals(o.MonsterId, monster.Id, StringComparison.Ordinal));

        RollQuestDrops(player, drops, x, y);
    }

    /// <summary>
    /// Sorteio das quedas de item de missão para o jogador: as chances de
    /// <see cref="QuestRules.DropChances"/> dos objetivos <c>coletar</c>
    /// incompletos, calculadas pelo chamador pelo estado antes do avanço,
    /// cada uma com o próprio sorteio e 1 unidade por sucesso. Cada unidade
    /// sai pelo ponto único do loot (<see cref="DeliverLoot"/>): inventário
    /// com o auto-loot ligado; chão, no tile do monstro, quando não cabe ou
    /// com ele desligado.
    /// </summary>
    private void RollQuestDrops(Entity player, IReadOnlyList<(string ItemId, int ChancePercent)> drops, int x, int y)
    {
        foreach (var (itemId, chance) in drops)
        {
            if (_random.Next(0, 100) >= chance)
            {
                continue;
            }

            DeliverLoot(player, itemId, 1, x, y);
        }
    }

    /// <summary>Avança os objetivos que casam e envia o progresso; recalcula os marcadores se algum completou.</summary>
    private void Advance(Entity player, Func<QuestObjectiveData, bool> matches)
    {
        if (player.Quests is not { } log || _npcData is null || log.ActiveCount == 0)
        {
            return;
        }

        SendProgress(player, QuestRules.Advance(_npcData, log, matches));
    }

    private void SendProgress(Entity player, IReadOnlyList<QuestProgressChange> changes)
    {
        var completionChanged = false;
        foreach (var change in changes)
        {
            Send(player, new QuestProgress(change.QuestId, change.ObjectiveIndex, change.Value));
            completionChanged |= change.CompletionChanged;
        }

        if (completionChanged)
        {
            RefreshMarkers(player);
        }
    }

    /// <summary>
    /// Dá a quantidade do item (padrão 1) ao jogador: um
    /// <see cref="InventorySlotChanged"/> por espaço mudado e o recálculo de <c>coletar</c>.
    /// </summary>
    /// <returns><c>false</c> se não coube (nada muda).</returns>
    private bool GiveItem(Entity player, string itemId, int quantity = 1)
    {
        if (player.Inventory is not { } inventory)
        {
            return false;
        }

        var change = inventory.TryAdd(itemId, quantity);
        if (!change.Success)
        {
            return false;
        }

        SendSlots(player, change.ChangedSlots);
        RecountCollect(player, itemId);
        return true;
    }

    /// <summary>Tira a quantidade do item do inventário (quando há o bastante) e envia os espaços mudados.</summary>
    private void RemoveItem(Entity player, string itemId, int quantity)
    {
        if (player.Inventory is not { } inventory)
        {
            return;
        }

        var change = inventory.TryRemove(itemId, quantity);
        if (change.Success)
        {
            SendSlots(player, change.ChangedSlots);
        }
    }

    private void SendSlots(Entity player, IReadOnlyList<int> slots)
    {
        if (player.Inventory is not { } inventory)
        {
            return;
        }

        foreach (var slot in slots)
        {
            var content = inventory[slot];
            Send(
                player,
                content.IsEmpty
                    ? new InventorySlotChanged(slot, string.Empty, 0)
                    : new InventorySlotChanged(slot, content.ItemId, content.Quantity));
        }
    }

    private void RecountCollect(Entity player, string itemId)
    {
        if (player.Quests is not { } log || _npcData is null || player.Inventory is not { } inventory)
        {
            return;
        }

        SendProgress(player, QuestRules.RecountCollect(_npcData, log, itemId, inventory.CountOf(itemId)));
    }

    /// <summary>Avança os objetivos <c>ir_ate</c> dos pontos <c>local</c> a até o raio do jogador vivo.</summary>
    private void CheckLocals(Entity player)
    {
        if (_locals.Count == 0 || player.Quests is not { ActiveCount: > 0 } || IsDeadPlayer(player))
        {
            return;
        }

        foreach (var local in _locals)
        {
            if (TileDistance.Chebyshev(player.X, player.Y, local.X, local.Y) <= local.Radius)
            {
                var id = local.Id;
                Advance(player, o => o.Type == QuestObjectiveType.GoTo && string.Equals(o.LocalId, id, StringComparison.Ordinal));
            }
        }
    }

    /// <summary>Depois do movimento do passo: <c>ir_ate</c> de todos os jogadores da zona.</summary>
    private void CheckAllLocals()
    {
        if (_locals.Count == 0)
        {
            return;
        }

        foreach (var entity in _entities.ToArray())
        {
            if (entity.HasSession)
            {
                CheckLocals(entity);
            }
        }
    }

    /// <summary>
    /// Pedido de pegar o item de coleta (pelo <see cref="Interact"/>): longe
    /// demais, nenhuma missão ativa precisando do item ou sem espaço no
    /// inventário recusam com o <see cref="GatherRejected"/>. Aceito: 1
    /// unidade no inventário, o progresso de <c>coletar</c>, o item some para
    /// todos e começa a contar o reaparecimento.
    /// </summary>
    private void Gather(Entity player, Entity gatherable, GatherPoint point)
    {
        if (!IsInNpcRange(player, gatherable))
        {
            Send(player, new GatherRejected(gatherable.Id, GatherRejectReason.OutOfRange));
            return;
        }

        if (player.Quests is not { } log || _npcData is null || !QuestRules.NeedsItem(_npcData, log, point.Item.Id))
        {
            Send(player, new GatherRejected(gatherable.Id, GatherRejectReason.NotNeeded));
            return;
        }

        if (!GiveItem(player, point.Item.Id))
        {
            Send(player, new GatherRejected(gatherable.Id, GatherRejectReason.InventoryFull));
            return;
        }

        RemoveGatherable(gatherable, point);
    }

    /// <summary>
    /// Resolve os pontos <c>coleta</c> e <c>local</c> do mapa contra os dados
    /// do jogo, sem criar nada: item existente e do tipo <c>missao</c>, tile
    /// livre fora de saída; o <c>local</c> só é guardado (a unicidade no
    /// mundo é do <see cref="WorldLoader"/>).
    /// </summary>
    /// <exception cref="ArgumentException">Algum ponto <c>coleta</c> inválido; a mensagem cita a zona, o tile e o id.</exception>
    private static (List<GatherPoint> Gathers, List<QuestLocal> Locals) ResolveQuestPoints(
        string zoneId, ZoneMap map, GameData? gameData)
    {
        var gathers = new List<GatherPoint>();
        var locals = new List<QuestLocal>();
        foreach (var point in map.Points)
        {
            if (point.Type == ZonePointType.Local)
            {
                locals.Add(new QuestLocal(point.Id!, point.X, point.Y, point.Radius));
                continue;
            }

            if (point.Type != ZonePointType.Gather)
            {
                continue;
            }

            var where = $"O ponto de coleta '{point.Id}' no tile ({point.X}, {point.Y}) da zona '{zoneId}'";
            if (gameData is null)
            {
                throw new ArgumentException(
                    $"{where} precisa dos dados do jogo (data/items.json), que não foram passados.", nameof(gameData));
            }

            if (!gameData.TryGetItem(point.Id, out var item))
            {
                throw new ArgumentException($"{where} usa um item que não existe em data/items.json.", nameof(map));
            }

            if (item.Type != ItemType.Quest)
            {
                throw new ArgumentException($"{where} usa um item que não é do tipo missao.", nameof(map));
            }

            if (map.Grid.IsBlocked(point.X, point.Y))
            {
                throw new ArgumentException($"{where} está num tile bloqueado.", nameof(map));
            }

            if (map.Exits.Any(e => IsInside(e, point.X, point.Y)))
            {
                throw new ArgumentException($"{where} está dentro de uma saída; itens de coleta não ficam em saída.", nameof(map));
            }

            gathers.Add(new GatherPoint(point.X, point.Y, item, point.RespawnSeconds));
        }

        return (gathers, locals);
    }

    /// <summary>Registra o ponto de coleta e põe o item dele na zona.</summary>
    private void AddGatherPoint(GatherPoint point)
    {
        _gatherPoints.Add(point);
        SpawnGatherable(point);
    }

    /// <summary>
    /// Põe o item de coleta do ponto na zona: entidade nova (id novo do
    /// alocador) <see cref="EntityKind.Gatherable"/>, com o nome do item,
    /// nível 1, parada e sem combate; quem vê o tile recebe o <see cref="EntitySpawned"/>.
    /// </summary>
    private void SpawnGatherable(GatherPoint point)
    {
        var entity = new Entity(
            _ids.Next(), sessionId: 0, hasSession: false, point.Item.Name, EntityKind.Gatherable, 1, point.X, point.Y)
        {
            Gather = point,
        };
        point.EntityId = entity.Id;
        Register(entity);
        AnnounceArrival(entity);
    }

    /// <summary>
    /// O item foi pego: sai da zona e dos setores, quem o via recebe o
    /// <see cref="EntityDespawned"/>, quem o tinha como alvo fica sem alvo e
    /// o reaparecimento fica marcado para agora + <c>reaparecimento</c> segundos.
    /// </summary>
    private void RemoveGatherable(Entity gatherable, GatherPoint point)
    {
        _entities.Remove(gatherable);
        _byId.Remove(gatherable.Id);
        _sectors.Remove(gatherable.Id);
        point.EntityId = null;
        point.RespawnAt = _clock.Elapsed + TimeSpan.FromSeconds(point.RespawnSeconds);

        var despawned = new EntityDespawned(gatherable.Id);
        foreach (var other in _entities)
        {
            if (other.TargetId == gatherable.Id)
            {
                other.TargetId = null;
            }

            if (other.HasSession && Sees(other, gatherable.X, gatherable.Y))
            {
                Send(other, despawned);
            }
        }
    }

    /// <summary>Fase dos reaparecimentos: itens de coleta cujo tempo venceu voltam ao tile do ponto.</summary>
    private void ProcessGatherRespawns(TimeSpan now)
    {
        foreach (var point in _gatherPoints)
        {
            if (point.EntityId is null && now >= point.RespawnAt)
            {
                SpawnGatherable(point);
            }
        }
    }

    /// <summary>
    /// Logo depois do <see cref="EntitySpawned"/> de um NPC: o marcador dele
    /// para o jogador, só se não for <see cref="QuestMarker.None"/>.
    /// </summary>
    private void SendMarkerOnSpawn(Entity receiver, Entity npcEntity)
    {
        if (npcEntity.Npc is not { } npc || receiver.Quests is not { } log || _npcData is null)
        {
            return;
        }

        var marker = QuestRules.MarkerFor(_npcData, npc.Id, receiver.Level, log);
        if (marker == QuestMarker.None)
        {
            receiver.Markers.Remove(npcEntity.Id);
            return;
        }

        receiver.Markers[npcEntity.Id] = marker;
        Send(receiver, new NpcQuestMarker(npcEntity.Id, marker));
    }

    /// <summary>
    /// Recalcula os marcadores dos NPCs à vista do jogador e envia só os que
    /// mudaram (inclusive para <see cref="QuestMarker.None"/>).
    /// </summary>
    private void RefreshMarkers(Entity player)
    {
        if (player.Quests is not { } log || _npcData is null)
        {
            return;
        }

        foreach (var other in _entities)
        {
            if (other.Npc is not { } npc || !Sees(player, other.X, other.Y))
            {
                continue;
            }

            var marker = QuestRules.MarkerFor(_npcData, npc.Id, player.Level, log);
            var before = player.Markers.TryGetValue(other.Id, out var sent) ? sent : QuestMarker.None;
            if (marker == before)
            {
                continue;
            }

            if (marker == QuestMarker.None)
            {
                player.Markers.Remove(other.Id);
            }
            else
            {
                player.Markers[other.Id] = marker;
            }

            Send(player, new NpcQuestMarker(other.Id, marker));
        }
    }

    /// <summary>Um ponto <c>coleta</c> resolvido: o item, o tile e o estado do reaparecimento.</summary>
    private sealed class GatherPoint(int x, int y, ItemData item, int respawnSeconds)
    {
        public int X { get; } = x;

        public int Y { get; } = y;

        public ItemData Item { get; } = item;

        /// <summary>Tempo de reaparecimento, em segundos.</summary>
        public int RespawnSeconds { get; } = respawnSeconds;

        /// <summary>Id da entidade presente; <c>null</c> enquanto espera reaparecer.</summary>
        public int? EntityId { get; set; }

        /// <summary>Instante do reaparecimento, quando ausente.</summary>
        public TimeSpan RespawnAt { get; set; }
    }
}
