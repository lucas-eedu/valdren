using System.Diagnostics.CodeAnalysis;
using Valdren.Server.Parties;
using Valdren.Shared.Data;
using Valdren.Shared.Messages;
using Valdren.Shared.Shops;
using Valdren.Shared.Stats;
using Valdren.Shared.World;

namespace Valdren.Server.World;

/// <summary>
/// O mundo do servidor: todas as zonas carregadas, cada uma com o próprio
/// estado, avançando no mesmo passo do ciclo. Sabe em que zona está cada
/// sessão e executa as trocas de zona pedidas pelas saídas.
/// </summary>
/// <remarks>
/// Uso exclusivo da thread do ciclo, sem trava. Ao ser criado, confere cada
/// saída de cada zona: zona de destino carregada e tile de destino livre
/// dentro da grade. Saída válida é ativada; saída inválida fica inativa
/// (pisar nela não faz nada) e gera uma linha no registro. Chama-se
/// <c>GameWorld</c>, e não <c>World</c>, para não colidir com o namespace
/// <c>Valdren.Server.World</c>.
/// </remarks>
public sealed class GameWorld
{
    private readonly Dictionary<string, Zone> _zones = new(StringComparer.Ordinal);
    private readonly List<Zone> _order = [];
    private readonly Dictionary<long, Zone> _sessionZone = new();
    private readonly List<long> _transfers = [];
    private readonly List<long> _damaged = [];
    private readonly List<long> _statusChanged = [];
    private readonly List<LearnedSkillEvent> _learned = [];
    private readonly List<long> _questSaves = [];
    private readonly List<MonsterKill> _kills = [];
    private readonly List<long> _deaths = [];
    private readonly List<long> _karmaChanged = [];
    private readonly Zone _startZone;

    /// <summary>Cria o mundo e valida as saídas.</summary>
    /// <param name="zones">Zonas carregadas, com ids distintos.</param>
    /// <param name="startZoneId">Id da zona em que os jogadores novos entram.</param>
    /// <param name="log">Registro das saídas inativas; padrão <see cref="Console.Out"/>.</param>
    /// <exception cref="ArgumentException">
    /// Ids repetidos, zona inicial ausente ou zona inicial sem ponto de entrada.
    /// </exception>
    public GameWorld(IEnumerable<Zone> zones, string startZoneId, TextWriter? log = null)
    {
        ArgumentNullException.ThrowIfNull(zones);
        ArgumentNullException.ThrowIfNull(startZoneId);

        foreach (var zone in zones)
        {
            ArgumentNullException.ThrowIfNull(zone, nameof(zones));
            if (!_zones.TryAdd(zone.ZoneId, zone))
            {
                throw new ArgumentException($"A zona '{zone.ZoneId}' aparece mais de uma vez.", nameof(zones));
            }

            _order.Add(zone);
        }

        if (!_zones.TryGetValue(startZoneId, out var start))
        {
            throw new ArgumentException($"A zona inicial '{startZoneId}' não foi carregada.", nameof(startZoneId));
        }

        if (!start.HasEntry)
        {
            throw new ArgumentException(
                $"A zona inicial '{startZoneId}' não tem ponto de entrada.",
                nameof(startZoneId));
        }

        _startZone = start;
        ValidateExits(log ?? Console.Out);
    }

    /// <summary>Zonas do mundo, por id.</summary>
    public IReadOnlyDictionary<string, Zone> Zones => _zones;

    /// <summary>Zona em que os jogadores novos entram.</summary>
    public Zone StartZone => _startZone;

    /// <summary>
    /// Sessões que trocaram de zona no último <see cref="Step"/>, na ordem em
    /// que trocaram; a lista é refeita a cada passo.
    /// </summary>
    public IReadOnlyList<long> Transfers => _transfers;

    /// <summary>
    /// Sessões cujo jogador levou dano de monstro no último <see cref="Step"/>,
    /// juntadas das zonas (<see cref="Zone.DamagedSessions"/>) na ordem delas;
    /// a lista é refeita a cada passo.
    /// </summary>
    public IReadOnlyList<long> DamagedSessions => _damaged;

    /// <summary>
    /// Sessões cujo jogador gastou mana, foi curado ou teve os atributos
    /// mudados por efeito no último <see cref="Step"/>, juntadas das zonas
    /// (<see cref="Zone.StatusChangedSessions"/>) na ordem delas; a lista é
    /// refeita a cada passo.
    /// </summary>
    public IReadOnlyList<long> StatusChangedSessions => _statusChanged;

    /// <summary>
    /// Skills aprendidas com os mestres no último <see cref="Step"/>,
    /// juntadas das zonas (<see cref="Zone.LearnedSkills"/>) na ordem delas;
    /// a lista é refeita a cada passo.
    /// </summary>
    public IReadOnlyList<LearnedSkillEvent> LearnedSkills => _learned;

    /// <summary>
    /// Sessões que aceitaram, entregaram ou abandonaram missão no último
    /// <see cref="Step"/>, juntadas das zonas (<see cref="Zone.QuestSaveSessions"/>)
    /// na ordem delas; a lista é refeita a cada passo.
    /// </summary>
    public IReadOnlyList<long> QuestSaveSessions => _questSaves;

    /// <summary>
    /// Abates com quem recebe a experiência no último <see cref="Step"/>,
    /// juntados das zonas (<see cref="Zone.Kills"/>) na ordem delas; a lista é
    /// refeita a cada passo.
    /// </summary>
    public IReadOnlyList<MonsterKill> Kills => _kills;

    /// <summary>
    /// Sessões cujo jogador morreu por dano de monstro ou de jogador no último
    /// <see cref="Step"/>, juntadas das zonas (<see cref="Zone.Deaths"/>) na
    /// ordem delas; a lista é refeita a cada passo.
    /// </summary>
    public IReadOnlyList<long> Deaths => _deaths;

    /// <summary>
    /// Sessões cujo karma subiu no último <see cref="Step"/> (matador de
    /// jogador sem marcação e sem karma), juntadas das zonas
    /// (<see cref="Zone.KarmaChangedSessions"/>) na ordem delas; a lista é
    /// refeita a cada passo.
    /// </summary>
    public IReadOnlyList<long> KarmaChangedSessions => _karmaChanged;

    /// <summary>
    /// Ponto de renascimento do mundo: na zona inicial (a cidade da única
    /// região carregada), o primeiro ponto <c>renascimento</c>; sem ele, o
    /// ponto de entrada (que a zona inicial sempre tem).
    /// </summary>
    public (Zone Zone, int X, int Y) RespawnPoint
    {
        get
        {
            if (_startZone.TryGetRespawn(out var x, out var y) || _startZone.TryGetEntry(out x, out y))
            {
                return (_startZone, x, y);
            }

            // Não acontece: o construtor exige ponto de entrada na zona inicial.
            throw new InvalidOperationException($"A zona inicial '{_startZone.ZoneId}' não tem ponto de entrada.");
        }
    }

    /// <summary>Diz se a sessão está em alguma zona.</summary>
    public bool HasSession(long sessionId) => _sessionZone.ContainsKey(sessionId);

    /// <summary>
    /// Passa a mesma consulta de grupos a todas as zonas (ver
    /// <see cref="Zone.SetParties"/>); <c>null</c> deixa todo mundo solo.
    /// </summary>
    public void SetParties(IPartyLookup? parties)
    {
        foreach (var zone in _order)
        {
            zone.SetParties(parties);
        }
    }

    /// <summary>
    /// Acha a sessão do jogador com o id de entidade na mesma zona em que a
    /// sessão de quem pergunta está (o convite de grupo por entidade).
    /// </summary>
    /// <returns><c>false</c> se quem pergunta não está em zona ou não há jogador com esse id na zona dele.</returns>
    public bool TryFindPlayerInZoneOf(long askingSessionId, int entityId, out long sessionId)
    {
        if (_sessionZone.TryGetValue(askingSessionId, out var zone))
        {
            return zone.TryGetPlayerSession(entityId, out sessionId);
        }

        sessionId = 0;
        return false;
    }

    /// <summary>
    /// Sessões de jogador na zona da sessão a até <paramref name="rangeTiles"/>
    /// tiles dela, ela incluída (ver <see cref="Zone.PlayerSessionsNear"/>).
    /// </summary>
    /// <returns>Vazia se a sessão não está em nenhuma zona.</returns>
    public IReadOnlyList<long> PlayerSessionsNear(long sessionId, int rangeTiles) =>
        _sessionZone.TryGetValue(sessionId, out var zone) ? zone.PlayerSessionsNear(sessionId, rangeTiles) : [];

    /// <summary>Acha a zona em que a sessão está.</summary>
    /// <returns><c>false</c> se a sessão não está em nenhuma zona.</returns>
    public bool TryGetZoneOf(long sessionId, [NotNullWhen(true)] out Zone? zone) =>
        _sessionZone.TryGetValue(sessionId, out zone);

    /// <summary>
    /// Põe a sessão na zona inicial, no ponto de entrada (ver <see cref="Zone.Join"/>).
    /// Se a sessão já está em alguma zona, nada muda.
    /// </summary>
    /// <param name="sessionId">Sessão.</param>
    /// <param name="name">Nome do personagem.</param>
    /// <param name="combat">Perfil de combate; sem ele, nível 1 e sem ataque.</param>
    /// <returns>Id da entidade.</returns>
    public int Join(long sessionId, string name, PlayerCombatant? combat = null)
    {
        if (_sessionZone.TryGetValue(sessionId, out var current))
        {
            current.TryGetEntity(sessionId, out var info);
            return info.EntityId;
        }

        var id = _startZone.Join(sessionId, name, combat);
        _sessionZone.Add(sessionId, _startZone);
        return id;
    }

    /// <summary>
    /// Põe a sessão na zona e no tile salvos do personagem (ver
    /// <see cref="Zone.JoinAt"/>). Se a zona não está carregada, ou o tile está
    /// fora da grade ou bloqueado, entra na zona inicial, no ponto de entrada.
    /// Se a sessão já está em alguma zona, nada muda.
    /// </summary>
    /// <param name="sessionId">Sessão.</param>
    /// <param name="name">Nome do personagem.</param>
    /// <param name="zoneId">Zona salva.</param>
    /// <param name="x">Coluna salva.</param>
    /// <param name="y">Fileira salva.</param>
    /// <param name="combat">Perfil de combate; sem ele, nível 1 e sem ataque.</param>
    /// <returns>Zona em que a sessão ficou.</returns>
    public Zone JoinAt(long sessionId, string name, string? zoneId, int x, int y, PlayerCombatant? combat = null)
    {
        ArgumentNullException.ThrowIfNull(name);

        if (_sessionZone.TryGetValue(sessionId, out var current))
        {
            return current;
        }

        Zone zone;
        if (zoneId is not null && _zones.TryGetValue(zoneId, out var saved) && saved.IsFreeTile(x, y))
        {
            zone = saved;
            zone.JoinAt(sessionId, name, x, y, combat);
        }
        else
        {
            zone = _startZone;
            zone.Join(sessionId, name, combat);
        }

        _sessionZone.Add(sessionId, zone);
        return zone;
    }

    /// <summary>Tira a sessão da zona em que ela está; fora de zona, nada acontece.</summary>
    public void Leave(long sessionId)
    {
        if (_sessionZone.Remove(sessionId, out var zone))
        {
            zone.Leave(sessionId);
        }
    }

    /// <summary>Entrega a direção desejada à zona em que a sessão está.</summary>
    public void SetIntent(long sessionId, Direction direction)
    {
        if (_sessionZone.TryGetValue(sessionId, out var zone))
        {
            zone.SetIntent(sessionId, direction);
        }
    }

    /// <summary>Entrega a escolha de alvo à zona em que a sessão está (ver <see cref="Zone.SetTarget"/>).</summary>
    public void SetTarget(long sessionId, int entityId)
    {
        if (_sessionZone.TryGetValue(sessionId, out var zone))
        {
            zone.SetTarget(sessionId, entityId);
        }
    }

    /// <summary>Entrega o ataque forçado à zona em que a sessão está (ver <see cref="Zone.ForceAttack"/>).</summary>
    public void ForceAttack(long sessionId, int entityId)
    {
        if (_sessionZone.TryGetValue(sessionId, out var zone))
        {
            zone.ForceAttack(sessionId, entityId);
        }
    }

    /// <summary>
    /// Recalcula o status de PvP da sessão na zona em que ela está e o envia a
    /// quem a vê, se mudou (ver <see cref="Zone.RefreshPvpStatus"/>).
    /// </summary>
    /// <returns><c>false</c> se a sessão não está em nenhuma zona.</returns>
    public bool RefreshPvpStatus(long sessionId) =>
        _sessionZone.TryGetValue(sessionId, out var zone) && zone.RefreshPvpStatus(sessionId);

    /// <summary>
    /// Põe o item no chão, sem dono, no tile da sessão, na zona em que ela
    /// está (ver <see cref="Zone.DropFreeLoot"/>).
    /// </summary>
    /// <returns><c>false</c> se a sessão não está em nenhuma zona ou a quantidade não é positiva.</returns>
    public bool DropFreeLoot(long sessionId, string itemId, int quantity) =>
        _sessionZone.TryGetValue(sessionId, out var zone) && zone.DropFreeLoot(sessionId, itemId, quantity);

    /// <summary>Tira o alvo da sessão na zona em que ela está.</summary>
    public void ClearTarget(long sessionId)
    {
        if (_sessionZone.TryGetValue(sessionId, out var zone))
        {
            zone.ClearTarget(sessionId);
        }
    }

    /// <summary>Entrega o pedido de conversa à zona em que a sessão está (ver <see cref="Zone.Interact"/>).</summary>
    public void Interact(long sessionId, int entityId)
    {
        if (_sessionZone.TryGetValue(sessionId, out var zone))
        {
            zone.Interact(sessionId, entityId);
        }
    }

    /// <summary>Entrega a escolha de diálogo à zona em que a sessão está (ver <see cref="Zone.ChooseDialogOption"/>).</summary>
    public void ChooseDialogOption(long sessionId, int choiceIndex)
    {
        if (_sessionZone.TryGetValue(sessionId, out var zone))
        {
            zone.ChooseDialogOption(sessionId, choiceIndex);
        }
    }

    /// <summary>
    /// Tira e devolve as recompensas de missão pendentes das zonas (ver
    /// <see cref="Zone.TakeQuestRewards"/>), na ordem das zonas e, em cada
    /// uma, na ordem das entregas. Chamado logo depois de cada escolha de
    /// diálogo, só a zona da sessão tem entrega nova.
    /// </summary>
    public IReadOnlyList<QuestReward> TakeQuestRewards()
    {
        List<QuestReward>? taken = null;
        foreach (var zone in _order)
        {
            var rewards = zone.TakeQuestRewards();
            if (rewards.Count > 0)
            {
                (taken ??= []).AddRange(rewards);
            }
        }

        return taken is null ? [] : taken;
    }

    /// <summary>Entrega o pedido de abandonar missão à zona em que a sessão está (ver <see cref="Zone.AbandonQuest"/>).</summary>
    public void AbandonQuest(long sessionId, string? questId)
    {
        if (_sessionZone.TryGetValue(sessionId, out var zone))
        {
            zone.AbandonQuest(sessionId, questId);
        }
    }

    /// <summary>
    /// Restaura vida e mana do jogador na zona em que a sessão está (ver
    /// <see cref="Zone.RestorePlayer"/>); sessão fora do mundo: nada muda.
    /// </summary>
    /// <returns>A vida e a mana restauradas de fato.</returns>
    public (int Hp, int Mp) RestorePlayer(long sessionId, int hp, int mp) =>
        _sessionZone.TryGetValue(sessionId, out var zone) ? zone.RestorePlayer(sessionId, hp, mp) : (0, 0);

    /// <summary>
    /// Diz se a skill está aprendida pelo jogador na zona em que a sessão
    /// está (inclusive as que ainda não passaram ao personagem em jogo).
    /// </summary>
    public bool IsSkillLearnedInZone(long sessionId, string skillId) =>
        _sessionZone.TryGetValue(sessionId, out var zone)
        && zone.TryGetLearnedSkills(sessionId, out var learned)
        && learned.Contains(skillId);

    /// <summary>Liga ou desliga o auto-loot na zona em que a sessão está (ver <see cref="Zone.SetAutoLoot"/>).</summary>
    public void SetAutoLoot(long sessionId, bool enabled)
    {
        if (_sessionZone.TryGetValue(sessionId, out var zone))
        {
            zone.SetAutoLoot(sessionId, enabled);
        }
    }

    /// <summary>
    /// Confere os objetivos <c>ir_ate</c> do jogador na zona em que ele está
    /// (ver <see cref="Zone.CheckLocals(long)"/>); usado depois da entrada no mundo.
    /// </summary>
    public void CheckQuestLocals(long sessionId)
    {
        if (_sessionZone.TryGetValue(sessionId, out var zone))
        {
            zone.CheckLocals(sessionId);
        }
    }

    /// <summary>
    /// Entrega o nível e os atributos base novos do jogador à zona em que ele
    /// está (ver <see cref="Zone.SetPlayerProgress(long, int, CharacterStats)"/>).
    /// </summary>
    /// <returns><c>false</c> se a sessão não está em nenhuma zona.</returns>
    public bool SetPlayerProgress(long sessionId, int level, CharacterStats stats) =>
        SetPlayerProgress(sessionId, level, stats, out _);

    /// <summary>
    /// Entrega o nível e os atributos base novos do jogador à zona em que ele
    /// está e devolve os atributos efetivos (base mais os efeitos ativos).
    /// </summary>
    /// <param name="sessionId">Sessão.</param>
    /// <param name="level">Nível novo.</param>
    /// <param name="stats">Atributos base do nível novo.</param>
    /// <param name="effective">Atributos efetivos; a própria base se a sessão não está em nenhuma zona.</param>
    /// <returns><c>false</c> se a sessão não está em nenhuma zona.</returns>
    public bool SetPlayerProgress(long sessionId, int level, CharacterStats stats, out CharacterStats effective)
    {
        if (_sessionZone.TryGetValue(sessionId, out var zone))
        {
            return zone.SetPlayerProgress(sessionId, level, stats, out effective);
        }

        effective = stats;
        return false;
    }

    /// <summary>
    /// Entrega os atributos base e a aparência novos do jogador, depois de
    /// equipar ou desequipar, à zona em que ele está (ver <see cref="Zone.SetPlayerEquipment"/>).
    /// </summary>
    /// <param name="sessionId">Sessão.</param>
    /// <param name="baseStats">Atributos base (classe, nível e equipamento).</param>
    /// <param name="appearance">Os 8 ids do equipamento, <c>""</c> no vazio.</param>
    /// <param name="effective">Atributos efetivos; a própria base se a sessão não está em nenhuma zona.</param>
    /// <returns><c>false</c> se a sessão não está em nenhuma zona.</returns>
    public bool SetPlayerEquipment(
        long sessionId, CharacterStats baseStats, IReadOnlyList<string> appearance, out CharacterStats effective)
    {
        if (_sessionZone.TryGetValue(sessionId, out var zone))
        {
            return zone.SetPlayerEquipment(sessionId, baseStats, appearance, out effective);
        }

        effective = baseStats;
        return false;
    }

    /// <summary>
    /// Liga ou desliga a placa de loja de jogador da sessão, na zona em que
    /// ela está (ver <see cref="Zone.SetShopSign"/>); título vazio desliga.
    /// </summary>
    /// <returns><c>false</c> se a sessão não está em nenhuma zona.</returns>
    public bool SetShopSign(long sessionId, PlayerShopKind kind, string? title) =>
        _sessionZone.TryGetValue(sessionId, out var zone) && zone.SetShopSign(sessionId, kind, title);

    /// <summary>Entrega o pedido de skill com alvo à zona da sessão (ver <see cref="Zone.UseSkill"/>).</summary>
    public void UseSkill(long sessionId, SkillData? skill, string skillId, int targetEntityId)
    {
        if (_sessionZone.TryGetValue(sessionId, out var zone))
        {
            zone.UseSkill(sessionId, skill, skillId, targetEntityId);
        }
    }

    /// <summary>Entrega o pedido de skill de área à zona da sessão (ver <see cref="Zone.UseSkillAtPoint"/>).</summary>
    public void UseSkillAtPoint(long sessionId, SkillData? skill, string skillId, int x, int y)
    {
        if (_sessionZone.TryGetValue(sessionId, out var zone))
        {
            zone.UseSkillAtPoint(sessionId, skill, skillId, x, y);
        }
    }

    /// <summary>Lê os atributos efetivos (base mais efeitos) do jogador da sessão.</summary>
    /// <returns><c>false</c> se a sessão não está em nenhuma zona ou não tem perfil de combate.</returns>
    public bool TryGetPlayerStats(long sessionId, [NotNullWhen(true)] out CharacterStats? stats)
    {
        if (_sessionZone.TryGetValue(sessionId, out var zone)
            && zone.TryGetEntity(sessionId, out var info)
            && zone.TryGetStats(info.EntityId, out var found))
        {
            stats = found;
            return true;
        }

        stats = null;
        return false;
    }

    /// <summary>
    /// Renascimento do jogador morto, pela mesma mecânica da troca de zona:
    /// vida e mana cheias (na instância compartilhada com o personagem em
    /// jogo), <see cref="Zone.Leave"/> na zona atual e <see cref="Zone.Arrive"/>
    /// no <see cref="RespawnPoint"/> (mesmo id de entidade), fora de combate e
    /// sem alvo. Vale também quando o destino é a zona atual.
    /// </summary>
    /// <returns>
    /// <c>false</c>, sem mudar nada, se a sessão não está em nenhuma zona ou o
    /// jogador não está morto.
    /// </returns>
    public bool Respawn(long sessionId)
    {
        if (!_sessionZone.TryGetValue(sessionId, out var from)
            || !from.TryGetEntity(sessionId, out var info)
            || !from.TryGetTransferState(sessionId, out var combat, out _, out var skills)
            || combat is not { Vitals.IsDead: true })
        {
            return false;
        }

        var (to, x, y) = RespawnPoint;
        combat.Vitals.RestoreFull();
        from.Leave(sessionId);
        to.Arrive(sessionId, info.EntityId, info.Name, x, y, inCombat: false, combat, lastCombatAt: null, skills);
        _sessionZone[sessionId] = to;
        return true;
    }

    /// <summary>
    /// Avança todas as zonas e, depois que todas avançaram, executa os pedidos
    /// de troca de zona: sai da zona de origem e chega à de destino no tile da
    /// saída, parada, com o mesmo id, nome, perfil e estado de combate. Junta
    /// também os danos, os abates e as mortes de jogadores das zonas.
    /// </summary>
    public void Step()
    {
        _transfers.Clear();
        _damaged.Clear();
        _kills.Clear();
        _deaths.Clear();
        _statusChanged.Clear();
        _learned.Clear();
        _questSaves.Clear();
        _karmaChanged.Clear();
        foreach (var zone in _order)
        {
            zone.Step();
            _karmaChanged.AddRange(zone.KarmaChangedSessions);
            _damaged.AddRange(zone.DamagedSessions);
            _statusChanged.AddRange(zone.StatusChangedSessions);
            _learned.AddRange(zone.LearnedSkills);
            _questSaves.AddRange(zone.QuestSaveSessions);
            _kills.AddRange(zone.Kills);
            _deaths.AddRange(zone.Deaths);
        }

        foreach (var zone in _order)
        {
            foreach (var request in zone.ExitRequests)
            {
                Transfer(zone, request);
            }
        }
    }

    /// <summary>
    /// Executa um pedido de troca: <see cref="Zone.Leave"/> tira a entidade da
    /// zona de origem e dos setores dela (só quem a via recebe o
    /// <see cref="EntityDespawned"/>), e <see cref="Zone.Arrive"/> a registra
    /// nos setores da zona de destino.
    /// </summary>
    private void Transfer(Zone from, ZoneExitRequest request)
    {
        if (!_sessionZone.TryGetValue(request.SessionId, out var current)
            || !ReferenceEquals(current, from)
            || !from.TryGetEntity(request.SessionId, out var info)
            || !from.TryGetTransferState(request.SessionId, out var combat, out var lastCombatAt, out var skills)
            || !_zones.TryGetValue(request.Exit.DestinationZone, out var to))
        {
            return;
        }

        from.Leave(request.SessionId);
        to.Arrive(
            request.SessionId,
            info.EntityId,
            info.Name,
            request.Exit.DestinationX,
            request.Exit.DestinationY,
            info.InCombat,
            combat,
            lastCombatAt,
            skills);
        _sessionZone[request.SessionId] = to;
        _transfers.Add(request.SessionId);
    }

    private void ValidateExits(TextWriter log)
    {
        foreach (var zone in _order)
        {
            for (var i = 0; i < zone.Exits.Count; i++)
            {
                var exit = zone.Exits[i];
                var problem = ProblemOf(exit);
                if (problem is null)
                {
                    zone.ActivateExit(i);
                    continue;
                }

                log.WriteLine(
                    $"Saída inativa na zona '{zone.ZoneId}' (retângulo x={exit.X}, y={exit.Y}, " +
                    $"{exit.Width}×{exit.Height}) para '{exit.DestinationZone}' " +
                    $"({exit.DestinationX}, {exit.DestinationY}): {problem}.");
            }
        }
    }

    private string? ProblemOf(ZoneExit exit)
    {
        if (!_zones.TryGetValue(exit.DestinationZone, out var target))
        {
            return "a zona de destino não foi carregada";
        }

        var grid = target.Grid;
        if (exit.DestinationX < 0 || exit.DestinationY < 0
            || exit.DestinationX >= grid.Width || exit.DestinationY >= grid.Height)
        {
            return "o tile de destino fica fora da zona";
        }

        return grid.IsBlocked(exit.DestinationX, exit.DestinationY)
            ? "o tile de destino está bloqueado"
            : null;
    }
}
