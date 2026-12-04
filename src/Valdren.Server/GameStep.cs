using System.Diagnostics.CodeAnalysis;
using Valdren.Server.Characters;
using Valdren.Server.Chat;
using Valdren.Server.Network;
using Valdren.Server.Parties;
using Valdren.Server.Shops;
using Valdren.Server.Trades;
using Valdren.Server.World;
using Valdren.Shared.ActionBar;
using Valdren.Shared.Combat;
using Valdren.Shared.Data;
using Valdren.Shared.Items;
using Valdren.Shared.Messages;
using Valdren.Shared.Parties;
using Valdren.Shared.Progression;
using Valdren.Shared.Pvp;
using Valdren.Shared.Quests;
using Valdren.Shared.Shops;
using Valdren.Shared.Stats;

namespace Valdren.Server;

/// <summary>
/// O passo do ciclo fixo, testável sem rede: drena a fila de comandos, passa
/// cada item pelo handshake, põe no mundo as sessões cuja entrada com
/// personagem foi aceita (item <see cref="IncomingCommandKind.CharacterCompleted"/>),
/// as tira da zona em que estão, entrega as intenções de movimento e as
/// escolhas de alvo (<see cref="SelectTarget"/>, <see cref="ClearTarget"/> e o
/// ataque forçado <see cref="ForceAttack"/>, ver <c>docs/tecnico/pvp.md</c>), os
/// pedidos de renascimento (<see cref="RespawnRequest"/>), os pedidos de skill
/// (<see cref="UseSkill"/> e <see cref="UseSkillAtPoint"/>, com o id resolvido
/// em <see cref="GameData"/>), os de mover item no inventário
/// (<see cref="MoveInventoryItem"/>) e os de equipar e desequipar
/// (<see cref="EquipItem"/> e <see cref="UnequipItem"/>, respondidos com
/// <see cref="EquipmentRejected"/> na recusa), os pedidos de diálogo com NPC
/// (<see cref="InteractWithEntity"/> e <see cref="ChooseDialogOption"/>,
/// entregues à zona da sessão; a experiência das missões entregues é aplicada
/// logo depois da escolha), os comandos de grupo (<see cref="PartyInvite"/>,
/// <see cref="PartyInviteResponse"/>, <see cref="PartyLeave"/>,
/// <see cref="PartyKick"/> e <see cref="PartyPromote"/>, entregues ao
/// <see cref="PartyManager"/>, ver <c>docs/tecnico/grupo.md</c>), as mensagens
/// de chat (<see cref="SendChatMessage"/>, entregues ao <see cref="ChatManager"/>,
/// ver <c>docs/tecnico/chat.md</c>), os comandos de troca entre jogadores
/// (<see cref="TradeRequest"/>, <see cref="TradeRequestResponse"/>,
/// <see cref="TradeSetOffer"/>, <see cref="TradeConfirm"/> e
/// <see cref="TradeCancel"/>, entregues ao <see cref="TradeManager"/>, ver
/// <c>docs/tecnico/2026-12-04-troca-entre-jogadores.md</c>), os comandos de
/// loja de jogador (<see cref="ShopOpen"/>, <see cref="ShopClose"/>,
/// <see cref="ShopView"/> e <see cref="ShopDeal"/>, entregues ao
/// <see cref="PlayerShopManager"/>, ver
/// <c>docs/tecnico/2026-12-04-lojas-de-jogador.md</c>) e, no fim, avança
/// o mundo (todas as zonas e as trocas de zona).
/// </summary>
/// <remarks>
/// Único consumidor da fila de comandos e uso exclusivo da thread do ciclo:
/// a rede só enfileira, e todo efeito no jogo acontece aqui. O banco nunca é
/// chamado aqui: o passo só monta cópias imutáveis (<see cref="CharacterSnapshot"/>)
/// e as entrega ao <see cref="ICharacterSnapshotSink"/>, ao desconectar, ao
/// trocar de zona, na subida de nível, na morte, no renascimento, na troca
/// concluída entre jogadores e no negócio de loja de jogador (as duas cópias
/// juntas, pela gravação conjunta)
/// e a cada <see cref="CharacterSaveInterval"/>.
/// <para>
/// Ordem depois de avançar o mundo (ver <c>docs/tecnico/progressao.md</c>):
/// dano de monstro, mudanças por skill (atributos efetivos copiados da
/// zona), skills aprendidas com os mestres (copiadas para o personagem em
/// jogo), abates (queda do karma, experiência e subida), mortes (perda, a
/// queda de item com karma e salvamento), karma dos matadores de jogador
/// (aviso e salvamento), trocas de zona, trocas entre jogadores e lojas, regeneração, salvamento periódico e o
/// <see cref="PlayerStatus"/> de quem mudou.
/// </para>
/// </remarks>
public sealed class GameStep
{
    /// <summary>
    /// Intervalo do salvamento periódico de todos os personagens em jogo.
    /// PROVISÓRIO: "a cada minuto" da decisão 7 do plano técnico (ver
    /// <c>docs/tecnico/personagens.md</c>).
    /// </summary>
    public static readonly TimeSpan CharacterSaveInterval = TimeSpan.FromSeconds(60);

    /// <summary>
    /// Intervalo do pulso de regeneração de vida e mana. PROVISÓRIO: um pulso
    /// por segundo, para a regeneração "por segundo" dos dados ser literal (ver
    /// <c>docs/design/2026-12-02-valores-provisorios-atributos.md</c>).
    /// </summary>
    public static readonly TimeSpan RegenInterval = TimeSpan.FromSeconds(1);

    private readonly CommandQueue _commands;
    private readonly HandshakeGate _gate;
    private readonly GameWorld _world;
    private readonly ICharacterSnapshotSink _saver;
    private readonly IClock _clock;
    private readonly GameData _gameData;
    private readonly ISessionControl _sessions;
    private readonly Func<DateTimeOffset> _utcNow;
    private readonly TimeSpan _saveInterval;
    private readonly OnlineCharacters _online = new();
    private readonly PartyManager _parties;
    private readonly ChatManager _chat;
    private readonly TradeManager _trades;
    private readonly PlayerShopManager _shops;
    private readonly ICombatRandom _random;
    private TimeSpan _nextSaveAt;
    private TimeSpan _nextRegenAt;
    private TimeSpan _nextPartyStateAt;

    /// <summary>Cria o passo do ciclo.</summary>
    /// <param name="commands">Fila de comandos.</param>
    /// <param name="gate">Handshake.</param>
    /// <param name="world">Mundo.</param>
    /// <param name="saver">Quem grava as cópias fora do ciclo.</param>
    /// <param name="clock">Relógio do ciclo, para o salvamento periódico e a regeneração.</param>
    /// <param name="gameData">Dados do jogo: as classes, para calcular os atributos.</param>
    /// <param name="sessions">Rede: envio do <see cref="PlayerStatus"/>.</param>
    /// <param name="saveInterval">Intervalo do salvamento periódico; padrão <see cref="CharacterSaveInterval"/>.</param>
    /// <param name="utcNow">Relógio de parede das cópias; padrão <see cref="DateTimeOffset.UtcNow"/>.</param>
    /// <param name="log">Log do servidor (a linha de cada troca concluída); padrão nenhum.</param>
    /// <param name="random">
    /// Sorteio da queda de item na morte com karma (ver <c>docs/tecnico/pvp.md</c>);
    /// padrão <see cref="SystemCombatRandom"/>. Os testes passam um fixo.
    /// </param>
    public GameStep(
        CommandQueue commands,
        HandshakeGate gate,
        GameWorld world,
        ICharacterSnapshotSink saver,
        IClock clock,
        GameData gameData,
        ISessionControl sessions,
        TimeSpan? saveInterval = null,
        Func<DateTimeOffset>? utcNow = null,
        TextWriter? log = null,
        ICombatRandom? random = null)
    {
        ArgumentNullException.ThrowIfNull(commands);
        ArgumentNullException.ThrowIfNull(gate);
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(saver);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(gameData);
        ArgumentNullException.ThrowIfNull(sessions);

        var interval = saveInterval ?? CharacterSaveInterval;
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(interval, TimeSpan.Zero, nameof(saveInterval));

        _commands = commands;
        _gate = gate;
        _world = world;
        _saver = saver;
        _clock = clock;
        _gameData = gameData;
        _sessions = sessions;
        _saveInterval = interval;
        _utcNow = utcNow ?? (() => DateTimeOffset.UtcNow);
        _random = random ?? new SystemCombatRandom();
        _nextSaveAt = clock.Elapsed + interval;
        _nextRegenAt = clock.Elapsed + RegenInterval;
        _nextPartyStateAt = clock.Elapsed + PartyRules.StateInterval;

        // Os grupos usam o mesmo relógio e a mesma rede; as zonas consultam os membros no abate.
        _parties = new PartyManager(clock, sessions, new PartyDirectory(_online, world));
        world.SetParties(_parties);

        // O chat usa o mesmo relógio, a mesma rede e os grupos.
        _chat = new ChatManager(clock, sessions, new ChatDirectory(_online, world), _parties);

        // A troca usa o mesmo relógio, a mesma rede e o mesmo gravador; as
        // cópias da troca são as mesmas do SaveSession.
        _trades = new TradeManager(
            clock,
            sessions,
            new TradeDirectory(_online, world, () => _utcNow()),
            gameData,
            saver,
            log ?? TextWriter.Null);

        // As lojas de jogador usam o mesmo relógio, a mesma rede, o mesmo
        // gravador e o mesmo log; a troca diz quem está ocupado.
        _shops = new PlayerShopManager(
            clock,
            sessions,
            new ShopDirectory(_online, world, () => _utcNow()),
            gameData,
            _trades,
            saver,
            log ?? TextWriter.Null);
    }

    /// <summary>Mensagens de jogo recebidas de sessões dentro do jogo.</summary>
    public long MessagesReceived { get; private set; }

    /// <summary>Personagens dentro do jogo.</summary>
    public OnlineCharacters Online => _online;

    /// <summary>Grupos e convites (ver <c>docs/tecnico/grupo.md</c>).</summary>
    public PartyManager Parties => _parties;

    /// <summary>Chat local e de grupo (ver <c>docs/tecnico/chat.md</c>).</summary>
    public ChatManager Chat => _chat;

    /// <summary>Troca direta entre jogadores (ver <c>docs/tecnico/2026-12-04-troca-entre-jogadores.md</c>).</summary>
    public TradeManager Trades => _trades;

    /// <summary>Lojas de jogador (ver <c>docs/tecnico/2026-12-04-lojas-de-jogador.md</c>).</summary>
    public PlayerShopManager Shops => _shops;

    /// <summary>Executa um passo. Chamado pelo <see cref="FixedTickLoop"/>.</summary>
    public void Run()
    {
        while (_commands.TryRead(out var command))
        {
            var handled = _gate.Handle(command);

            switch (command.Kind)
            {
                case IncomingCommandKind.Disconnected:
                    // A troca e os pedidos da sessão caem antes do salvamento (o
                    // outro lado recebe TradeClosed com Disconnected); nada muda
                    // nos inventários.
                    _trades.Remove(command.SessionId);

                    // A loja dele fecha sem mensagem (quem vê recebe o ShopSign
                    // vazio), também antes do salvamento.
                    _shops.Remove(command.SessionId);

                    // A cópia sai antes de tirar a sessão da zona, com a posição final.
                    SaveSession(command.SessionId);

                    // Sai do grupo no mesmo passo; os convites dele somem e o limite do chat é esquecido.
                    _parties.Remove(command.SessionId);
                    _chat.Remove(command.SessionId);
                    _online.Remove(command.SessionId);
                    _world.Leave(command.SessionId);
                    break;

                case IncomingCommandKind.Message when handled:
                    // Tratada pelo handshake (versão, conta, personagem ou recusa).
                    break;

                case IncomingCommandKind.CharacterCompleted:
                    // Entrada com personagem recém-aceita: a sessão está dentro do
                    // jogo e ainda não está em nenhuma zona. O banco já rodou fora
                    // do ciclo; aqui só chega o resultado.
                    if (command.Character is { Kind: CharacterRequestKind.Enter, Success: true }
                        && !_world.HasSession(command.SessionId)
                        && _gate.TryGetCharacter(command.SessionId, out var character))
                    {
                        EnterWorld(command.SessionId, character);
                    }

                    break;

                case IncomingCommandKind.Message:
                    MessagesReceived++;
                    switch (command.Message)
                    {
                        case MoveIntent intent:
                            // Andar fecha a loja aberta (Moved); o movimento segue normal.
                            if (intent.Direction != Direction.None)
                            {
                                _shops.OwnerMoved(command.SessionId);
                            }

                            _world.SetIntent(command.SessionId, intent.Direction);
                            break;

                        case SelectTarget select:
                            _world.SetTarget(command.SessionId, select.EntityId);
                            break;

                        case ClearTarget:
                            _world.ClearTarget(command.SessionId);
                            break;

                        case ForceAttack force:
                            _world.ForceAttack(command.SessionId, force.EntityId);
                            break;

                        case InteractWithEntity interact:
                            _world.Interact(command.SessionId, interact.EntityId);
                            break;

                        case ChooseDialogOption choose:
                            _world.ChooseDialogOption(command.SessionId, choose.ChoiceIndex);

                            // A escolha pode ter entregue missão: a experiência entra já,
                            // para uma desconexão no mesmo passo salvar com ela.
                            ApplyQuestRewards();
                            break;

                        case AbandonQuest abandon:
                            HandleAbandonQuest(command.SessionId, abandon.QuestId);
                            break;

                        case SetAutoLoot autoLoot:
                            HandleSetAutoLoot(command.SessionId, autoLoot.Enabled);
                            break;

                        case SetActionBarSlot setSlot:
                            HandleSetActionBarSlot(command.SessionId, setSlot);
                            break;

                        case MoveActionBarSlot moveSlot:
                            HandleMoveActionBarSlot(command.SessionId, moveSlot.FromSlot, moveSlot.ToSlot);
                            break;

                        case UseItem useItem:
                            HandleUseItem(command.SessionId, useItem.ItemId);
                            break;

                        case RespawnRequest:
                            Respawn(command.SessionId);
                            break;

                        case UseSkill use:
                        {
                            var skillId = use.SkillId ?? string.Empty;
                            _gameData.TryGetSkill(skillId, out var skill);
                            _world.UseSkill(command.SessionId, skill, skillId, use.TargetEntityId);
                            break;
                        }

                        case UseSkillAtPoint use:
                        {
                            var skillId = use.SkillId ?? string.Empty;
                            _gameData.TryGetSkill(skillId, out var skill);
                            _world.UseSkillAtPoint(command.SessionId, skill, skillId, use.X, use.Y);
                            break;
                        }

                        case MoveInventoryItem move:
                            MoveItem(command.SessionId, move.FromSlot, move.ToSlot);
                            break;

                        case EquipItem equip:
                            ChangeEquipment(
                                command.SessionId,
                                c => c.Equipment.TryEquip(
                                    c.Inventory, equip.InventorySlot, equip.Slot, c.ClassId, c.Level));
                            break;

                        case UnequipItem unequip:
                            ChangeEquipment(
                                command.SessionId, c => c.Equipment.TryUnequip(c.Inventory, unequip.Slot));
                            break;

                        // Grupo: sessão fora do jogo é ignorada sem resposta (o gerenciador confere).
                        case PartyInvite invite:
                            _parties.Invite(command.SessionId, invite.EntityId, invite.Name);
                            break;

                        case PartyInviteResponse response:
                            _parties.Respond(command.SessionId, response.Accept);
                            break;

                        case PartyLeave:
                            _parties.Leave(command.SessionId);
                            break;

                        case PartyKick kick:
                            _parties.Kick(command.SessionId, kick.MemberEntityId);
                            break;

                        case PartyPromote promote:
                            _parties.Promote(command.SessionId, promote.MemberEntityId);
                            break;

                        // Chat: sessão fora do jogo é ignorada sem resposta (o gerenciador confere).
                        case SendChatMessage chat:
                            _chat.Send(command.SessionId, chat.Channel, chat.Text);
                            break;

                        // Troca: sessão fora do jogo é ignorada sem resposta (o gerenciador confere).
                        // A troca confirmada pelos dois executa aqui, com a gravação conjunta.
                        case TradeRequest request:
                            _trades.Request(command.SessionId, request.EntityId, request.Name);
                            break;

                        case TradeRequestResponse response:
                            _trades.Respond(command.SessionId, response.Accept);
                            break;

                        case TradeSetOffer offer:
                            _trades.SetOffer(command.SessionId, offer.Items);
                            break;

                        case TradeConfirm confirm:
                            _trades.Confirm(command.SessionId, confirm.Revision);
                            break;

                        case TradeCancel:
                            _trades.Cancel(command.SessionId);
                            break;

                        // Lojas: sessão fora do jogo é ignorada sem resposta (o gerenciador confere).
                        // O negócio executa aqui, com a gravação conjunta.
                        case ShopOpen open:
                            _shops.Open(command.SessionId, open.Kind, open.Title, open.Listings);
                            break;

                        case ShopClose:
                            _shops.Close(command.SessionId);
                            break;

                        case ShopView view:
                            _shops.View(command.SessionId, view.OwnerEntityId);
                            break;

                        case ShopDeal deal:
                            _shops.Deal(
                                command.SessionId,
                                deal.OwnerEntityId,
                                deal.ShopId,
                                deal.ListingIndex,
                                deal.Quantity,
                                deal.UnitPrice);
                            break;
                    }

                    break;
            }
        }

        _parties.Expire();
        _gate.ExpireTimedOut();
        _world.Step();

        // Dano de monstro: a vida mudou na mesma instância do personagem em
        // jogo; o PlayerStatus sai no fim deste passo.
        foreach (var sessionId in _world.DamagedSessions)
        {
            if (_online.TryGet(sessionId, out var damaged))
            {
                damaged.StatusChanged = true;
            }
        }

        // Skills: mana gasta, cura ou atributos mudados por efeito. Os
        // atributos efetivos da zona passam ao personagem em jogo.
        foreach (var sessionId in _world.StatusChangedSessions)
        {
            if (_online.TryGet(sessionId, out var changed))
            {
                if (_world.TryGetPlayerStats(sessionId, out var effective))
                {
                    changed.SetStats(effective);
                }

                changed.StatusChanged = true;
            }
        }

        // Skills aprendidas com o mestre: passam ao personagem em jogo e vão
        // na próxima cópia (sem salvar na hora). A que ainda não está na barra
        // vai ao primeiro espaço vazio (com a barra cheia, não entra).
        foreach (var learned in _world.LearnedSkills)
        {
            if (_online.TryGet(learned.SessionId, out var learner))
            {
                learner.Learn(learned.SkillId);
                if (learner.ActionBar.PlaceInFirstEmpty(ActionBarSlotKind.Skill, learned.SkillId, out var placed))
                {
                    SendActionBarSlot(learned.SessionId, learner, placed);
                }
            }
        }

        // Missões aceitas, entregues ou abandonadas: salvam na hora, como a subida de nível.
        foreach (var sessionId in _world.QuestSaveSessions)
        {
            SaveSession(sessionId);
        }

        foreach (var kill in _world.Kills)
        {
            ApplyKill(kill);
        }

        foreach (var sessionId in _world.Deaths)
        {
            ApplyDeath(sessionId);
        }

        // Karma do matador de jogador sem marcação e sem karma: já subiu no
        // estado compartilhado; aqui o aviso e o salvamento (docs/tecnico/pvp.md).
        foreach (var sessionId in _world.KarmaChangedSessions)
        {
            if (_online.TryGet(sessionId, out var killer))
            {
                _sessions.TrySend(sessionId, new KarmaChanged(killer.Pvp.Karma));
                SaveSession(sessionId);
            }
        }

        // Troca de zona: salva já com a zona e o tile de chegada.
        foreach (var sessionId in _world.Transfers)
        {
            SaveSession(sessionId);
        }

        // Trocas: depois das mortes e das trocas de zona, os pedidos vencidos
        // expiram e as trocas abertas com morte, distância, outra zona ou
        // combate são canceladas.
        _trades.Check();

        // Lojas: depois das mortes e das trocas de zona, fecham as de dono
        // morto (Died) ou que saiu da zona da loja (Moved).
        _shops.Check();

        if (_clock.Elapsed >= _nextRegenAt)
        {
            _nextRegenAt = _clock.Elapsed + RegenInterval;
            RegenPulse();
        }

        // Estado do grupo a cada segundo, com a vida e a mana já regeneradas.
        if (_clock.Elapsed >= _nextPartyStateAt)
        {
            _nextPartyStateAt = _clock.Elapsed + PartyRules.StateInterval;
            _parties.SendAllStates();
        }

        if (_clock.Elapsed >= _nextSaveAt)
        {
            _nextSaveAt = _clock.Elapsed + _saveInterval;
            SnapshotAll();
        }

        SendChangedStatus();
    }

    /// <summary>
    /// Tira a cópia de todos os personagens em jogo e a entrega ao gravador.
    /// Usado pelo salvamento periódico e pela parada limpa (com o ciclo já
    /// parado, chamar da thread principal é seguro).
    /// </summary>
    /// <returns>Quantas cópias foram entregues.</returns>
    public int SnapshotAll()
    {
        var snapshots = _online.SnapshotAll(_world, _utcNow());
        foreach (var snapshot in snapshots)
        {
            _saver.Submit(snapshot);
        }

        return snapshots.Count;
    }

    /// <summary>
    /// Põe a sessão no mundo, monta o inventário e o equipamento, calcula os
    /// atributos (classe, nível e bônus do equipamento), monta a vida e a mana
    /// (cheias se nulas, cortadas no máximo), passa a aparência e as skills
    /// aprendidas à zona e envia o <see cref="PlayerStatus"/> logo depois do
    /// <see cref="ServerWelcome"/>, o <see cref="KarmaChanged"/> com o karma
    /// salvo logo depois dele, o <see cref="LearnedSkills"/> em seguida, então o <see cref="InventoryState"/>, o <see cref="ActionBarState"/>
    /// e, por fim, o <see cref="ActiveQuests"/> (sempre, vazio sem missão); as missões e o
    /// inventário passam à zona como as mesmas instâncias. Personagem salvo com
    /// vida 0 (desconectou morto) entra direto no ponto de renascimento, com
    /// vida e mana cheias, sem nova perda. Classe, nível, inventário ou
    /// equipamento inválidos (o serviço já recusa, mas o ciclo nunca deixa exceção
    /// escapar): a sessão é fechada sem entrar.
    /// </summary>
    private void EnterWorld(long sessionId, LoadedCharacter character)
    {
        if (!_gameData.TryGetClass(character.ClassId, out var cls) || !StatCalculator.IsValidLevel(character.Level))
        {
            _sessions.Disconnect(
                sessionId, $"personagem {character.Id} com classe '{character.ClassId}' ou nível {character.Level} inválidos");
            return;
        }

        if (!Inventory.TryFromEntries(character.Inventory ?? [], _gameData, out var inventory, out var problem))
        {
            _sessions.Disconnect(sessionId, $"personagem {character.Id} com inventário inválido: {problem}");
            return;
        }

        if (!Equipment.TryFromEntries(character.Equipment ?? [], _gameData, out var equipment, out var equipmentProblem))
        {
            _sessions.Disconnect(sessionId, $"personagem {character.Id} com equipamento inválido: {equipmentProblem}");
            return;
        }

        // A base é classe, nível e equipamento; os efeitos de skill entram na zona.
        var stats = StatCalculator.Compute(cls, character.Level, [equipment.TotalBonuses()]);
        var vitals = Vitals.FromStats(stats, character.CurrentHp, character.CurrentMp);
        var learned = (character.LearnedSkills ?? []).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
        var quests = new QuestLog(character.ActiveQuests, character.CompletedQuests);

        // Karma do banco; a marcação começa vazia (só em memória).
        var pvp = new PvpState(character.Karma);
        var online = new OnlineCharacter(
            character.Id,
            character.Name,
            character.ClassId,
            character.Level,
            character.Experience,
            stats,
            vitals,
            inventory,
            equipment,
            learned,
            quests,
            pvp);

        // A zona recebe a mesma instância de vida e mana, das missões e do
        // inventário do personagem em jogo. As preferências de loot são da
        // sessão: cada entrada no mundo começa com o auto-loot ligado.
        var combat = new PlayerCombatant(
            character.Level,
            stats,
            vitals,
            cls.BasicAttack,
            cls.Id,
            equipment.AppearanceIds(),
            learned,
            quests,
            inventory,
            character.Look,
            new LootPreferences(),
            pvp);
        if (vitals.IsDead)
        {
            vitals.RestoreFull();
            var (zone, x, y) = _world.RespawnPoint;
            _world.JoinAt(sessionId, character.Name, zone.ZoneId, x, y, combat);
        }
        else
        {
            _world.JoinAt(sessionId, character.Name, character.ZoneId, character.X, character.Y, combat);
        }

        // Barra de ação: a carregada (já saneada pelo serviço, saneada de novo
        // aqui contra as aprendidas) ou, sem nenhuma linha salva, a padrão.
        var learnedSet = new HashSet<string>(learned, StringComparer.Ordinal);
        online.ActionBar = character.ActionBar is null && !character.HasSavedActionBar
            ? ActionBar.DefaultFor(_gameData, cls.Id, learned)
            : ActionBar.FromEntries(character.ActionBar ?? [], _gameData, cls.Id, learnedSet.Contains, out _);

        _online.Add(sessionId, online);
        _sessions.TrySend(sessionId, online.ToStatus());
        _sessions.TrySend(sessionId, new KarmaChanged(pvp.Karma));
        _sessions.TrySend(sessionId, new LearnedSkills(learned));
        _sessions.TrySend(
            sessionId,
            new InventoryState(
                Inventory.SlotCount,
                inventory.ToEntries().Select(e => new InventorySlotState(e.Slot, e.ItemId, e.Quantity)).ToArray()));
        _sessions.TrySend(sessionId, new ActionBarState(online.ActionBar.ToEntries()));
        _sessions.TrySend(
            sessionId,
            new ActiveQuests(quests.ActiveEntries().Select(q => new QuestProgressState(q.QuestId, q.Progress.ToArray())).ToArray()));

        // Objetivo ir_ate na chegada: só depois do ActiveQuests, para o cliente já conhecer as missões.
        _world.CheckQuestLocals(sessionId);
    }

    /// <summary>
    /// Pedido de abandonar missão: entregue à zona da sessão (ver
    /// <see cref="Zone.AbandonQuest"/>); sessão fora do jogo: ignorado. O
    /// salvamento sai depois do passo, pelo <see cref="GameWorld.QuestSaveSessions"/>.
    /// </summary>
    private void HandleAbandonQuest(long sessionId, string? questId)
    {
        if (_online.TryGet(sessionId, out _))
        {
            _world.AbandonQuest(sessionId, questId);
        }
    }

    /// <summary>
    /// Pedido de ligar ou desligar o auto-loot: entregue à zona da sessão (ver
    /// <see cref="Zone.SetAutoLoot"/>), que responde o <see cref="AutoLootState"/>;
    /// sessão fora do jogo: ignorado. Não vai ao banco.
    /// </summary>
    private void HandleSetAutoLoot(long sessionId, bool enabled)
    {
        if (_online.TryGet(sessionId, out _))
        {
            _world.SetAutoLoot(sessionId, enabled);
        }
    }

    /// <summary>
    /// Pedido de trocar um espaço da barra de ação (ver
    /// <c>docs/tecnico/barra-de-acao.md</c>). Sessão fora do jogo ou espaço
    /// fora de 0 a 23: ignorado sem resposta. Aceito: um
    /// <see cref="ActionBarSlotChanged"/> por espaço mudado. Recusado: o
    /// <see cref="ActionBarSlotChanged"/> com o valor atual do espaço pedido.
    /// As skills aprendidas que a zona ainda não copiou também contam. Não
    /// salva na hora.
    /// </summary>
    private void HandleSetActionBarSlot(long sessionId, SetActionBarSlot request)
    {
        if (!_online.TryGet(sessionId, out var character) || !ActionBar.IsValidSlot(request.Slot))
        {
            return;
        }

        bool IsLearned(string skillId) =>
            character.LearnedSkills.Contains(skillId) || _world.IsSkillLearnedInZone(sessionId, skillId);

        if (!character.ActionBar.TrySet(
                request.Slot,
                request.Kind,
                request.RefId ?? string.Empty,
                request.AutoUse,
                _gameData,
                character.ClassId,
                IsLearned,
                out var changed))
        {
            SendActionBarSlot(sessionId, character, request.Slot);
            return;
        }

        foreach (var slot in changed)
        {
            SendActionBarSlot(sessionId, character, slot);
        }
    }

    /// <summary>
    /// Pedido de trocar dois espaços da barra de ação: com os dois válidos e
    /// diferentes, troca os conteúdos (com a marca de automático) e manda os
    /// dois <see cref="ActionBarSlotChanged"/>; senão, ignora sem resposta.
    /// </summary>
    private void HandleMoveActionBarSlot(long sessionId, int fromSlot, int toSlot)
    {
        if (!_online.TryGet(sessionId, out var character)
            || !character.ActionBar.TryMove(fromSlot, toSlot, out var changed))
        {
            return;
        }

        foreach (var slot in changed)
        {
            SendActionBarSlot(sessionId, character, slot);
        }
    }

    /// <summary>Manda o valor atual de um espaço da barra.</summary>
    private void SendActionBarSlot(long sessionId, OnlineCharacter character, int slot)
    {
        var entry = character.ActionBar.SlotAt(slot);
        _sessions.TrySend(sessionId, new ActionBarSlotChanged(slot, entry.Kind, entry.RefId, entry.AutoUse));
    }

    /// <summary>
    /// Pedido de usar um consumível (ver <see cref="ConsumableRules"/>).
    /// Sessão fora do jogo ou jogador morto: ignorado sem resposta. Recusa:
    /// <see cref="ItemUseRejected"/>, sem gastar nada. Aceito: tira uma
    /// unidade, restaura vida e mana até o máximo pela zona, manda os
    /// <see cref="InventorySlotChanged"/> dos espaços mudados e o
    /// <see cref="ItemUsed"/>; o <see cref="PlayerStatus"/> sai no fim do
    /// passo. Vale em combate e em zona segura. A recarga é por item, fica no
    /// personagem em jogo e não é gravada.
    /// </summary>
    private void HandleUseItem(long sessionId, string? itemId)
    {
        if (!_online.TryGet(sessionId, out var character)
            || character.Vitals.IsDead
            || !_world.HasSession(sessionId))
        {
            return;
        }

        var id = itemId ?? string.Empty;
        var now = _clock.Elapsed;
        var cooldownEnd = character.ItemCooldownEnd(id);
        var vitals = character.Vitals;
        var reason = ConsumableRules.Check(
            _gameData,
            id,
            id.Length == 0 ? 0 : character.Inventory.CountOf(id),
            cooldownEnd is { } end ? (long)end.TotalMilliseconds : null,
            (long)now.TotalMilliseconds,
            vitals.CurrentHp,
            vitals.MaxHp,
            vitals.CurrentMp,
            vitals.MaxMp,
            out var consumable);
        if (reason is { } rejected)
        {
            _sessions.TrySend(sessionId, new ItemUseRejected(id, rejected));
            return;
        }

        var change = character.Inventory.TryRemove(id, 1);
        if (!change.Success)
        {
            _sessions.TrySend(sessionId, new ItemUseRejected(id, ItemUseRejectReason.NotInInventory));
            return;
        }

        _world.RestorePlayer(sessionId, consumable!.RestoreHp, consumable.RestoreMp);
        character.SetItemCooldownEnd(id, now + TimeSpan.FromMilliseconds(consumable.CooldownMs));
        character.StatusChanged = true;

        foreach (var slot in change.ChangedSlots)
        {
            var content = character.Inventory[slot];
            _sessions.TrySend(
                sessionId,
                content.IsEmpty
                    ? new InventorySlotChanged(slot, string.Empty, 0)
                    : new InventorySlotChanged(slot, content.ItemId, content.Quantity));
        }

        _sessions.TrySend(sessionId, new ItemUsed(id, consumable.CooldownMs));
    }

    /// <summary>
    /// Pedido de mover item no inventário: aplica o movimento e envia um
    /// <see cref="InventorySlotChanged"/> por espaço mudado. Sessão fora do
    /// jogo ou pedido inválido (espaço fora do intervalo, origem vazia,
    /// origem igual ao destino): ignorado sem resposta. Não salva na hora: a
    /// cópia sai nos gatilhos de sempre.
    /// </summary>
    private void MoveItem(long sessionId, int fromSlot, int toSlot)
    {
        if (!_online.TryGet(sessionId, out var character))
        {
            return;
        }

        var change = character.Inventory.TryMove(fromSlot, toSlot);
        if (!change.Success)
        {
            return;
        }

        foreach (var slot in change.ChangedSlots)
        {
            var content = character.Inventory[slot];
            _sessions.TrySend(
                sessionId,
                content.IsEmpty
                    ? new InventorySlotChanged(slot, string.Empty, 0)
                    : new InventorySlotChanged(slot, content.ItemId, content.Quantity));
        }
    }

    /// <summary>
    /// Pedido de equipar ou desequipar (ver <c>docs/tecnico/equipamento.md</c>).
    /// Sessão fora do jogo: ignorado. Jogador morto: <see cref="EquipmentRejected"/>
    /// com <see cref="EquipmentRejectReason.Dead"/>. Recusa da regra:
    /// <see cref="EquipmentRejected"/> com o motivo, sem mudar nada. Sucesso:
    /// um <see cref="InventorySlotChanged"/> por espaço do inventário mudado,
    /// base recalculada com os bônus (a zona recalcula os efetivos, envia o
    /// <see cref="EntityAppearance"/> a quem vê e acerta as máximas sem curar)
    /// e o <see cref="PlayerStatus"/> no fim do passo. Não salva na hora: a
    /// cópia sai nos gatilhos de sempre.
    /// </summary>
    private void ChangeEquipment(long sessionId, Func<OnlineCharacter, EquipmentChange> apply)
    {
        if (!_online.TryGet(sessionId, out var character))
        {
            return;
        }

        if (character.Vitals.IsDead)
        {
            _sessions.TrySend(sessionId, new EquipmentRejected(EquipmentRejectReason.Dead));
            return;
        }

        var change = apply(character);
        if (!change.Success)
        {
            _sessions.TrySend(sessionId, new EquipmentRejected(change.Reason));
            return;
        }

        foreach (var slot in change.ChangedInventorySlots)
        {
            var content = character.Inventory[slot];
            _sessions.TrySend(
                sessionId,
                content.IsEmpty
                    ? new InventorySlotChanged(slot, string.Empty, 0)
                    : new InventorySlotChanged(slot, content.ItemId, content.Quantity));
        }

        // A classe existe: a entrada já conferiu. Sem ela, os atributos ficam como estão.
        var baseStats = _gameData.TryGetClass(character.ClassId, out var cls)
            ? StatCalculator.Compute(cls, character.Level, [character.Equipment.TotalBonuses()])
            : character.Stats;
        _world.SetPlayerEquipment(sessionId, baseStats, character.Equipment.AppearanceIds(), out var effective);
        character.SetStats(effective);

        // A zona sem perfil de combate não mexe na vida: as máximas acompanham aqui, sem curar.
        character.Vitals.SetMax(effective.MaxHp, effective.MaxMp);
        character.StatusChanged = true;
    }

    /// <summary>
    /// Experiência de um abate para quem a zona escolheu: redução por
    /// diferença de nível, <see cref="ExperienceGained"/> só para ele, subida
    /// de um ou vários níveis (atributos recalculados, vida e mana cheias com
    /// as máximas novas, <see cref="EntityLevelUp"/> na área de interesse e
    /// salvamento) e o <see cref="PlayerStatus"/> no fim do passo. No teto ou
    /// com a curva vazia, nada muda e nada é enviado. Antes, com karma, o
    /// karma cai (ver <see cref="ReduceKarma"/>).
    /// </summary>
    private void ApplyKill(MonsterKill kill)
    {
        if (!_online.TryGet(kill.SessionId, out var character) || character.Vitals.IsDead)
        {
            return;
        }

        // O karma cai caçando (docs/tecnico/pvp.md); o ouro do abate já veio pela zona.
        ReduceKarma(kill.SessionId, character);

        var amount = ExperienceRules.KillExperience(kill.BaseExperience, character.Level, kill.MonsterLevel);
        var gain = ExperienceRules.ApplyGain(_gameData, character.Level, character.Experience, amount);
        if (!gain.Applied)
        {
            if (gain.Experience != character.Experience)
            {
                // No teto a experiência fica 0.
                character.SetProgress(character.Level, gain.Experience, character.Stats);
                character.StatusChanged = true;
            }

            return;
        }

        _sessions.TrySend(kill.SessionId, new ExperienceGained(amount, kill.MonsterEntityId));
        if (ApplyGainedExperience(kill.SessionId, character, gain))
        {
            SaveSession(kill.SessionId);
        }
    }

    /// <summary>
    /// Aplica um ganho de experiência que valeu (<see cref="ExperienceGain.Applied"/>):
    /// marca o <see cref="PlayerStatus"/> do fim do passo e, se subiu de um ou
    /// vários níveis, recalcula os atributos (classe, nível novo e bônus do
    /// equipamento; a zona devolve os efetivos e envia o
    /// <see cref="EntityLevelUp"/> na área de interesse) e enche vida e mana
    /// com as máximas novas. Não salva: quem chama decide.
    /// </summary>
    /// <returns><c>true</c> se subiu de nível.</returns>
    private bool ApplyGainedExperience(long sessionId, OnlineCharacter character, ExperienceGain gain)
    {
        character.StatusChanged = true;

        if (gain.LevelsGained == 0 || !_gameData.TryGetClass(character.ClassId, out var cls))
        {
            character.SetProgress(character.Level, gain.Experience, character.Stats);
            return false;
        }

        // A zona recebe a base e devolve os efetivos (com os efeitos ativos).
        var baseStats = StatCalculator.Compute(cls, gain.Level, [character.Equipment.TotalBonuses()]);
        _world.SetPlayerProgress(sessionId, gain.Level, baseStats, out var stats);
        character.SetProgress(gain.Level, gain.Experience, stats);
        character.Vitals.SetMax(stats.MaxHp, stats.MaxMp);
        character.Vitals.RestoreFull();
        return true;
    }

    /// <summary>Aplica as recompensas das missões entregues desde a última chamada (ver <see cref="ApplyQuestReward"/>).</summary>
    private void ApplyQuestRewards()
    {
        foreach (var reward in _world.TakeQuestRewards())
        {
            ApplyQuestReward(reward);
        }
    }

    /// <summary>
    /// Recompensa de missão entregue (os itens já entraram no inventário pela
    /// zona): a experiência é somada por <see cref="ExperienceRules.ApplyGain"/>
    /// sem redução por nível, o jogador recebe o <see cref="QuestRewarded"/>
    /// (experiência efetivamente ganha, 0 no teto ou com a curva vazia, e os
    /// itens) e, se subiu, a subida como no abate. Não envia
    /// <see cref="ExperienceGained"/> nem salva aqui: a sessão já está em
    /// <see cref="GameWorld.QuestSaveSessions"/> e a cópia sai depois do passo
    /// do mundo, com tudo junto. Sessão fora do jogo: ignorada.
    /// </summary>
    private void ApplyQuestReward(QuestReward reward)
    {
        if (!_online.TryGet(reward.SessionId, out var character))
        {
            return;
        }

        var gain = ExperienceRules.ApplyGain(_gameData, character.Level, character.Experience, reward.Experience);
        var gained = gain.Applied ? reward.Experience : 0;
        _sessions.TrySend(
            reward.SessionId,
            new QuestRewarded(
                reward.QuestId,
                gained,
                reward.Items.Select(i => new QuestRewardItemState(i.ItemId, i.Quantity)).ToArray()));

        if (gain.Applied)
        {
            ApplyGainedExperience(reward.SessionId, character, gain);
        }
        else if (gain.Experience != character.Experience)
        {
            // No teto a experiência fica 0.
            character.SetProgress(character.Level, gain.Experience, character.Stats);
            character.StatusChanged = true;
        }
    }

    /// <summary>
    /// Queda do karma por um abate de monstro que deu um <see cref="MonsterKill"/>
    /// ao jogador (ver <see cref="PvpRules.ReduceByMonsterKill"/>). Se mudou:
    /// o jogador recebe o <see cref="KarmaChanged"/> e quem o vê recebe o
    /// <see cref="EntityPvpStatus"/> se o status mudou. Não salva na hora: a
    /// cópia sai nos gatilhos de sempre.
    /// </summary>
    private void ReduceKarma(long sessionId, OnlineCharacter character)
    {
        var before = character.Pvp.Karma;
        if (before <= 0)
        {
            return;
        }

        character.Pvp.Karma = PvpRules.ReduceByMonsterKill(before);
        if (character.Pvp.Karma == before)
        {
            return;
        }

        _sessions.TrySend(sessionId, new KarmaChanged(character.Pvp.Karma));
        _world.RefreshPvpStatus(sessionId);
    }

    /// <summary>
    /// Morte do jogador (por monstro ou por jogador): perde a porcentagem da
    /// experiência do nível (sem ficar negativa nem cair de nível), o dobro
    /// com karma (<see cref="PvpRules.DeathLossMultiplierPercent"/>), recebe o
    /// <see cref="ExperienceLost"/> (mesmo com 0), o <see cref="PlayerStatus"/>
    /// no fim do passo e, com karma, o sorteio da queda de um item (ver
    /// <see cref="DropOnDeath"/>); por fim a cópia é salva, já sem o item.
    /// </summary>
    private void ApplyDeath(long sessionId)
    {
        if (!_online.TryGet(sessionId, out var character))
        {
            return;
        }

        var karma = character.Pvp.Karma;
        var loss = ExperienceRules.DeathLoss(
            _gameData, character.Level, character.Experience, PvpRules.DeathLossMultiplierPercent(karma));
        character.SetProgress(character.Level, character.Experience - loss, character.Stats);
        character.StatusChanged = true;
        _sessions.TrySend(sessionId, new ExperienceLost(loss));
        if (karma > 0)
        {
            DropOnDeath(sessionId, character);
        }

        SaveSession(sessionId);
    }

    /// <summary>
    /// Queda de um item na morte com karma (ver <c>docs/tecnico/pvp.md</c>):
    /// <see cref="PvpRules.ShouldDrop"/> decide se cai e
    /// <see cref="PvpRules.PickDrop"/> escolhe entre os espaços não vazios do
    /// inventário e os ocupados do equipamento (nessa ordem), sem item de
    /// missão nem moeda. Item do inventário: sai a pilha inteira do espaço,
    /// com o <see cref="InventorySlotChanged"/>. Item equipado: sai do espaço
    /// e os atributos são recalculados como na troca de equipamento (a zona
    /// envia o <see cref="EntityAppearance"/> a quem vê). O item vai ao chão,
    /// no tile da morte, sem dono, e o jogador recebe o <see cref="ItemDroppedOnDeath"/>.
    /// </summary>
    private void DropOnDeath(long sessionId, OnlineCharacter character)
    {
        if (!PvpRules.ShouldDrop(character.Pvp.Karma, _random))
        {
            return;
        }

        var candidates = new List<(int InventorySlot, EquipmentSlot? Equipped)>();
        for (var slot = 0; slot < Inventory.SlotCount; slot++)
        {
            var content = character.Inventory[slot];
            if (!content.IsEmpty && _gameData.TryGetItem(content.ItemId, out var item) && PvpRules.CanDropOnDeath(item))
            {
                candidates.Add((slot, null));
            }
        }

        for (var i = 0; i < Equipment.SlotCount; i++)
        {
            var equipped = (EquipmentSlot)i;
            if (character.Equipment[equipped] is { } itemId
                && _gameData.TryGetItem(itemId, out var item)
                && PvpRules.CanDropOnDeath(item))
            {
                candidates.Add((-1, equipped));
            }
        }

        var index = PvpRules.PickDrop(candidates.Count, _random);
        if (index < 0)
        {
            return;
        }

        var pick = candidates[index];
        string droppedId;
        int quantity;
        if (pick.Equipped is { } equipmentSlot)
        {
            if (!character.Equipment.TryTake(equipmentSlot, out var takenId))
            {
                return;
            }

            droppedId = takenId;
            quantity = 1;

            // Os atributos acompanham, como no ChangeEquipment, sem curar.
            var baseStats = _gameData.TryGetClass(character.ClassId, out var cls)
                ? StatCalculator.Compute(cls, character.Level, [character.Equipment.TotalBonuses()])
                : character.Stats;
            _world.SetPlayerEquipment(sessionId, baseStats, character.Equipment.AppearanceIds(), out var effective);
            character.SetStats(effective);
            character.Vitals.SetMax(effective.MaxHp, effective.MaxMp);
            character.StatusChanged = true;
        }
        else
        {
            if (!character.Inventory.TryTakeSlot(pick.InventorySlot, out var taken) || taken.IsEmpty)
            {
                return;
            }

            droppedId = taken.ItemId;
            quantity = taken.Quantity;
            _sessions.TrySend(sessionId, new InventorySlotChanged(pick.InventorySlot, string.Empty, 0));
        }

        _world.DropFreeLoot(sessionId, droppedId, quantity);
        _sessions.TrySend(sessionId, new ItemDroppedOnDeath(droppedId, quantity));
    }

    /// <summary>
    /// Pedido de renascimento: só vale para jogador em jogo e morto (o resto é
    /// ignorado sem resposta). O mundo o leva ao ponto de renascimento com vida
    /// e mana cheias; aqui o <see cref="PlayerStatus"/> é marcado e a cópia é salva.
    /// </summary>
    private void Respawn(long sessionId)
    {
        if (!_online.TryGet(sessionId, out var character) || !_world.Respawn(sessionId))
        {
            return;
        }

        character.StatusChanged = true;
        SaveSession(sessionId);
    }

    /// <summary>
    /// Um pulso de regeneração para cada personagem em jogo, com o estado de
    /// combate lido da entidade na zona naquele momento. Jogador morto não regenera.
    /// </summary>
    private void RegenPulse()
    {
        foreach (var sessionId in _online.Sessions)
        {
            if (!_online.TryGet(sessionId, out var character) || character.Vitals.IsDead)
            {
                continue;
            }

            var inCombat = _world.TryGetZoneOf(sessionId, out var zone)
                && zone.TryGetEntity(sessionId, out var entity)
                && entity.InCombat;
            if (character.Vitals.ApplyRegenPulse(character.Stats, inCombat))
            {
                character.StatusChanged = true;
            }
        }
    }

    /// <summary>Envia o <see cref="PlayerStatus"/> só para quem mudou neste passo.</summary>
    private void SendChangedStatus()
    {
        foreach (var sessionId in _online.Sessions)
        {
            if (_online.TryGet(sessionId, out var character) && character.StatusChanged)
            {
                character.StatusChanged = false;
                _sessions.TrySend(sessionId, character.ToStatus());
            }
        }
    }

    private void SaveSession(long sessionId)
    {
        if (_online.Snapshot(sessionId, _world, _utcNow()) is { } snapshot)
        {
            _saver.Submit(snapshot);
        }
    }

    /// <summary>
    /// O que o <see cref="PartyManager"/> lê dos jogadores em jogo: o
    /// personagem em jogo (<see cref="OnlineCharacters"/>) e a entidade na
    /// zona (<see cref="GameWorld"/>). Só vale quem tem os dois.
    /// </summary>
    private sealed class PartyDirectory(OnlineCharacters online, GameWorld world) : IPartyDirectory
    {
        public bool TryGetPlayer(long sessionId, out string name, out int entityId)
        {
            if (online.TryGet(sessionId, out var character)
                && world.TryGetZoneOf(sessionId, out var zone)
                && zone.TryGetEntity(sessionId, out var info))
            {
                name = character.Name;
                entityId = info.EntityId;
                return true;
            }

            name = string.Empty;
            entityId = 0;
            return false;
        }

        public bool TryFindByEntity(long askingSessionId, int entityId, out long sessionId) =>
            world.TryFindPlayerInZoneOf(askingSessionId, entityId, out sessionId) && online.TryGet(sessionId, out _);

        public bool TryFindByName(string name, out long sessionId) =>
            online.TryGetByName(name, out sessionId, out _) && world.HasSession(sessionId);

        public bool TryGetMemberState(long sessionId, [NotNullWhen(true)] out PartyMemberState? state)
        {
            if (online.TryGet(sessionId, out var character)
                && world.TryGetZoneOf(sessionId, out var zone)
                && zone.TryGetEntity(sessionId, out var info))
            {
                var vitals = character.Vitals;
                state = new PartyMemberState(
                    info.EntityId,
                    character.Name,
                    character.ClassId,
                    character.Level,
                    PartyRules.Permille(vitals.CurrentHp, vitals.MaxHp),
                    PartyRules.Permille(vitals.CurrentMp, vitals.MaxMp),
                    zone.ZoneId,
                    info.X,
                    info.Y);
                return true;
            }

            state = null;
            return false;
        }
    }

    /// <summary>
    /// O que o <see cref="TradeManager"/> lê dos jogadores em jogo: o
    /// personagem em jogo (<see cref="OnlineCharacters"/>, com o inventário,
    /// a vida e as cópias do <see cref="SaveSession"/>) e a entidade na zona
    /// (<see cref="GameWorld"/>: zona, tile e combate). Só vale quem tem os dois.
    /// </summary>
    private sealed class TradeDirectory(OnlineCharacters online, GameWorld world, Func<DateTimeOffset> utcNow)
        : ITradeDirectory
    {
        public bool TryGetTrader(long sessionId, [NotNullWhen(true)] out TraderInfo? info)
        {
            if (online.TryGet(sessionId, out var character)
                && world.TryGetZoneOf(sessionId, out var zone)
                && zone.TryGetEntity(sessionId, out var entity))
            {
                info = new TraderInfo(
                    character.Name,
                    entity.EntityId,
                    character.CharacterId,
                    character.Inventory,
                    zone.ZoneId,
                    entity.X,
                    entity.Y,
                    character.Vitals.IsDead,
                    entity.InCombat);
                return true;
            }

            info = null;
            return false;
        }

        public bool TryFindByEntity(long askingSessionId, int entityId, out long sessionId) =>
            world.TryFindPlayerInZoneOf(askingSessionId, entityId, out sessionId) && online.TryGet(sessionId, out _);

        public bool TryFindByName(string name, out long sessionId) =>
            online.TryGetByName(name, out sessionId, out _) && world.HasSession(sessionId);

        public CharacterSnapshot? Snapshot(long sessionId) => online.Snapshot(sessionId, world, utcNow());
    }

    /// <summary>
    /// O que o <see cref="PlayerShopManager"/> lê e muda nos jogadores em
    /// jogo: os mesmos dados da troca (<see cref="TradeDirectory"/>), se a
    /// zona é segura (<see cref="Zone.IsSafe"/>), as cópias do
    /// <see cref="SaveSession"/> e a placa da loja na entidade da zona.
    /// </summary>
    private sealed class ShopDirectory(OnlineCharacters online, GameWorld world, Func<DateTimeOffset> utcNow)
        : IShopDirectory
    {
        private readonly TradeDirectory _players = new(online, world, utcNow);

        public bool TryGetPlayer(long sessionId, [NotNullWhen(true)] out TraderInfo? info) =>
            _players.TryGetTrader(sessionId, out info);

        public bool IsInSafeZone(long sessionId) => world.TryGetZoneOf(sessionId, out var zone) && zone.IsSafe;

        public CharacterSnapshot? Snapshot(long sessionId) => online.Snapshot(sessionId, world, utcNow());

        public void SetShopSign(long sessionId, PlayerShopKind kind, string title) =>
            world.SetShopSign(sessionId, kind, title);
    }

    /// <summary>
    /// O que o <see cref="ChatManager"/> lê dos jogadores em jogo: o
    /// personagem em jogo (<see cref="OnlineCharacters"/>) e a entidade na
    /// zona (<see cref="GameWorld"/>). Só fala quem tem os dois.
    /// </summary>
    private sealed class ChatDirectory(OnlineCharacters online, GameWorld world) : IChatDirectory
    {
        public bool TryGetSpeaker(long sessionId, out string name, out int entityId)
        {
            if (online.TryGet(sessionId, out var character)
                && world.TryGetZoneOf(sessionId, out var zone)
                && zone.TryGetEntity(sessionId, out var info))
            {
                name = character.Name;
                entityId = info.EntityId;
                return true;
            }

            name = string.Empty;
            entityId = 0;
            return false;
        }

        public IReadOnlyList<long> PlayersNear(long sessionId, int rangeTiles) =>
            world.PlayerSessionsNear(sessionId, rangeTiles);
    }
}
