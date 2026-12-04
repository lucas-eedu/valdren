using Valdren.Server.Network;
using Valdren.Server.Parties;
using Valdren.Shared.Appearance;
using Valdren.Shared.Combat;
using Valdren.Shared.Data;
using Valdren.Shared.Items;
using Valdren.Shared.Messages;
using Valdren.Shared.Pvp;
using Valdren.Shared.Quests;
using Valdren.Shared.Shops;
using Valdren.Shared.Stats;
using Valdren.Shared.World;

namespace Valdren.Server.World;

/// <summary>
/// Leitura do estado de uma entidade da zona, para testes e ferramentas.
/// </summary>
/// <param name="EntityId">Id da entidade, único no servidor.</param>
/// <param name="Name">Nome do personagem.</param>
/// <param name="X">Coluna do tile ocupado.</param>
/// <param name="Y">Fileira do tile ocupado.</param>
/// <param name="Intent">Direção desejada; <see cref="Direction.None"/> é parar.</param>
/// <param name="IsMoving">Se está no meio de um passo.</param>
/// <param name="InCombat">
/// Se está em combate: atacou ou foi atacada há menos de
/// <see cref="ZoneOptions.CombatTimeoutMs"/>.
/// </param>
/// <param name="Kind">Tipo da entidade.</param>
/// <param name="Level">Nível da entidade.</param>
/// <param name="TargetId">Id do alvo escolhido; <c>null</c> sem alvo.</param>
/// <param name="CurrentHp">Vida atual; <c>null</c> se a entidade não tem perfil de combate.</param>
/// <param name="MaxHp">Vida máxima; <c>null</c> se a entidade não tem perfil de combate.</param>
public readonly record struct ZoneEntityInfo(
    int EntityId,
    string Name,
    int X,
    int Y,
    Direction Intent,
    bool IsMoving,
    bool InCombat = false,
    EntityKind Kind = EntityKind.Player,
    int Level = 1,
    int? TargetId = null,
    int? CurrentHp = null,
    int? MaxHp = null);

/// <summary>
/// Pedido de troca de zona: a entidade da sessão terminou um passo dentro do
/// retângulo de uma saída ativa, fora de combate.
/// </summary>
/// <param name="SessionId">Sessão da entidade.</param>
/// <param name="Exit">Saída pisada.</param>
public readonly record struct ZoneExitRequest(long SessionId, ZoneExit Exit);

/// <summary>
/// Zona do servidor: guarda as entidades sobre a grade, aplica o movimento por
/// tile em 8 direções e o ataque básico a cada passo do ciclo fixo, avisando
/// as sessões pelo <see cref="ISessionControl"/>.
/// </summary>
/// <remarks>
/// Uso exclusivo da thread do ciclo, sem trava (como o <see cref="HandshakeGate"/>).
/// Entidades não bloqueiam umas às outras: só a grade bloqueia. Nada que venha
/// do cliente lança exceção aqui. A zona não troca ninguém de zona: só expõe os
/// pedidos de troca em <see cref="ExitRequests"/>, que o <see cref="GameWorld"/>
/// executa. As saídas começam inativas; quem as ativa é o mundo, depois de
/// conferir o destino.
/// <para>
/// Entidades de jogador são ligadas a uma sessão. Monstros e NPCs não têm
/// sessão e nunca recebem mensagem. As criaturas de <see cref="AddCreature"/>
/// não andam, não têm IA e não reaparecem. Os monstros de ponto (pontos
/// <c>monstro</c> do mapa, ver <see cref="FromMap"/>) têm IA, atacam
/// jogadores, morrem e reaparecem (ver <c>docs/tecnico/monstros.md</c>);
/// nunca pisam em saída.
/// </para>
/// <para>
/// Área de interesse: a zona é dividida em setores de
/// <see cref="ZoneOptions.SectorSize"/> tiles (<see cref="SectorGrid"/>) e
/// cada sessão só recebe <see cref="EntitySpawned"/>, <see cref="EntityMoved"/>,
/// <see cref="EntityDespawned"/> e <see cref="EntityDamaged"/> das entidades no
/// próprio setor e nos 8 vizinhos. Ao mudar de setor, quem passou a ver a
/// entidade recebe o <see cref="EntitySpawned"/> dela e quem deixou de ver
/// recebe o <see cref="EntityDespawned"/>; a entidade recebe o mesmo das outras.
/// </para>
/// <para>
/// Combate (ver <c>docs/tecnico/combate.md</c>): a cada passo, depois do
/// movimento, cada jogador com alvo ataca se a zona não é segura, ele está
/// vivo, o alvo é um monstro vivo, o intervalo do ataque passou, o alvo está a
/// no máximo o alcance (distância de Chebyshev) e há linha de visão
/// (<see cref="LineOfSight"/>). Monstro de ponto voltando ao ponto não pode
/// ser atacado.
/// </para>
/// <para>
/// PvP (ver <c>docs/tecnico/pvp.md</c>): fora da zona segura, a partir do
/// nível 20 e fora do mesmo grupo, o jogador também bate em outro jogador
/// marcado ou com karma, ou no escolhido de propósito pelo
/// <see cref="ForceAttack"/>. Quem bate em quem não tem karma fica marcado
/// por 30 s; quem mata um jogador sem marcação e sem karma ganha karma. O
/// karma vive no estado compartilhado com o personagem em jogo; a marcação,
/// só em memória.
/// </para>
/// <para>
/// Progressão (ver <c>docs/tecnico/progressao.md</c>): a zona registra por
/// passo os abates de monstros de ponto (<see cref="Kills"/>, com quem
/// recebe a experiência) e as mortes de jogadores (<see cref="Deaths"/>); a
/// conta da experiência é do <see cref="Valdren.Server.GameStep"/>. Jogador
/// com vida 0 não anda, não pede saída, não escolhe alvo e não ataca; quem o
/// vê recebe <see cref="EntityDied"/>.
/// </para>
/// <para>
/// NPCs e diálogo (ver <c>docs/tecnico/npcs-e-dialogos.md</c>): cada ponto
/// <c>npc</c> do mapa vira uma entidade <see cref="EntityKind.Npc"/> parada,
/// sem IA e sem combate (nunca recebe dano). O jogador abre o diálogo com
/// <see cref="Interact"/> a até <see cref="ZoneOptions.NpcInteractRangeTiles"/>
/// tiles e escolhe com <see cref="ChooseDialogOption"/>; o diálogo fecha
/// pela ação <c>fechar</c>, ao se afastar (conferido depois do movimento
/// de cada passo) ou ao morrer. As respostas vão só ao próprio jogador.
/// </para>
/// <para>
/// Missões (ver <c>docs/tecnico/missoes.md</c>): cada ponto <c>coleta</c>
/// vira uma entidade <see cref="EntityKind.Gatherable"/> parada, pega com
/// <see cref="Interact"/>, que some para todos e reaparece depois do
/// tempo do ponto; os pontos <c>local</c> avançam os objetivos
/// <c>ir_ate</c> depois do movimento de cada passo e na chegada à zona.
/// </para>
/// <para>
/// Loot (ver <c>docs/tecnico/2026-12-04-auto-loot.md</c>): todo loot de
/// monstro passa por um ponto único; com o auto-loot ligado vai ao
/// inventário, e o que não cabe (ou tudo, com ele desligado) cai no chão,
/// no tile do monstro, como item só do dono, que some depois de um tempo.
/// </para>
/// </remarks>
public sealed partial class Zone
{
    private readonly string _zoneId;
    private readonly ZoneGrid _grid;
    private readonly (int X, int Y)? _entry;
    private readonly (int X, int Y)? _respawn;
    private readonly IClock _clock;
    private readonly ISessionControl _sessions;
    private readonly EntityIdAllocator _ids;
    private readonly int _straightDurationMs;
    private readonly int _diagonalDurationMs;
    private readonly TimeSpan _combatTimeout;
    private readonly ZoneExit[] _exits;
    private readonly bool[] _exitActive;
    private readonly SectorGrid _sectors;
    private readonly bool _isSafe;
    private readonly ICombatRandom _random;
    private readonly ICombatRandom _behaviorRandom;
    private readonly MonsterAiOptions _aiOptions;
    private readonly double _diagonalFactor;

    // Ouro por nível do monstro abatido (0 = desligado; ver ZoneOptions.GoldPerMonsterLevel).
    private readonly int _goldPerMonsterLevel;

    // Bônus de grupo da zona (propriedades bonus_grupo_xp e bonus_grupo_loot do mapa; padrão sem bônus).
    private ZonePartyBonus _partyBonus;

    // Lista para ordem estável de envio e de passo; dicionários para achar pela sessão e pelo id.
    private readonly List<Entity> _entities = [];
    private readonly Dictionary<long, Entity> _bySession = new();
    private readonly Dictionary<int, Entity> _byId = new();
    private readonly List<ZoneExitRequest> _exitRequests = [];

    // Grupos, para dividir o abate; nulo = todo mundo solo.
    private IPartyLookup? _parties;

    /// <summary>Cria a zona com ponto de entrada.</summary>
    /// <param name="zoneId">
    /// Id textual da zona (nome do arquivo sem extensão, <c>^[a-z0-9-]+$</c>),
    /// enviado no <see cref="ServerWelcome"/>.
    /// </param>
    /// <param name="grid">Grade de bloqueio.</param>
    /// <param name="entryX">Coluna do ponto de entrada (tile livre).</param>
    /// <param name="entryY">Fileira do ponto de entrada (tile livre).</param>
    /// <param name="clock">Relógio do ciclo.</param>
    /// <param name="sessions">Controle das sessões na rede.</param>
    /// <param name="options">Valores do movimento e do combate; padrão <see cref="ZoneOptions"/> (provisórios).</param>
    /// <param name="ids">Alocador de ids compartilhado; sem ele, a zona usa um próprio.</param>
    /// <param name="exits">Saídas da zona (começam inativas); padrão nenhuma.</param>
    /// <param name="isSafe">Zona segura: nenhum ataque acontece nela. Padrão <c>false</c>.</param>
    /// <param name="random">Sorteio do dano; padrão <see cref="SystemCombatRandom"/>.</param>
    /// <param name="behaviorRandom">
    /// Sorteio do comportamento dos monstros (tile de surgimento, passo e
    /// pausa de vagar), separado do sorteio do dano; padrão <see cref="SystemCombatRandom"/>.
    /// </param>
    /// <exception cref="ArgumentException">
    /// Id de zona fora do formato, ou ponto de entrada bloqueado ou fora da grade.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">Opções inválidas.</exception>
    public Zone(
        string zoneId,
        ZoneGrid grid,
        int entryX,
        int entryY,
        IClock clock,
        ISessionControl sessions,
        ZoneOptions? options = null,
        EntityIdAllocator? ids = null,
        IReadOnlyList<ZoneExit>? exits = null,
        bool isSafe = false,
        ICombatRandom? random = null,
        ICombatRandom? behaviorRandom = null)
        : this(zoneId, grid, (entryX, entryY), null, clock, sessions, options, ids, exits, isSafe, random, behaviorRandom, null)
    {
    }

    private Zone(
        string zoneId,
        ZoneGrid grid,
        (int X, int Y)? entry,
        (int X, int Y)? respawn,
        IClock clock,
        ISessionControl sessions,
        ZoneOptions? options,
        EntityIdAllocator? ids,
        IReadOnlyList<ZoneExit>? exits,
        bool isSafe,
        ICombatRandom? random,
        ICombatRandom? behaviorRandom,
        MonsterAiOptions? aiOptions)
    {
        ArgumentNullException.ThrowIfNull(zoneId);
        ArgumentNullException.ThrowIfNull(grid);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(sessions);

        if (!ZoneAssets.IsValidZoneId(zoneId))
        {
            throw new ArgumentException(
                $"O id da zona '{zoneId}' precisa ter só letras minúsculas sem acento, algarismos e hífen.",
                nameof(zoneId));
        }

        if (entry is { } e && grid.IsBlocked(e.X, e.Y))
        {
            throw new ArgumentException(
                $"O ponto de entrada ({e.X}, {e.Y}) precisa ser um tile livre dentro da zona.",
                nameof(entry));
        }

        if (respawn is { } r && grid.IsBlocked(r.X, r.Y))
        {
            throw new ArgumentException(
                $"O ponto de renascimento ({r.X}, {r.Y}) precisa ser um tile livre dentro da zona.",
                nameof(respawn));
        }

        var effective = options ?? new ZoneOptions();
        effective.Validate();
        var ai = aiOptions ?? new MonsterAiOptions();
        ai.Validate();

        _zoneId = zoneId;
        _grid = grid;
        _entry = entry;
        _respawn = respawn;
        _clock = clock;
        _sessions = sessions;
        _ids = ids ?? new EntityIdAllocator();
        _exits = exits?.ToArray() ?? [];
        _exitActive = new bool[_exits.Length];
        _straightDurationMs = effective.StepDurationMs;
        _diagonalDurationMs = effective.DiagonalStepDurationMs;
        _combatTimeout = TimeSpan.FromMilliseconds(effective.CombatTimeoutMs);
        _sectors = new SectorGrid(grid.Width, grid.Height, effective.SectorSize);
        _isSafe = isSafe;
        _random = random ?? new SystemCombatRandom();
        _behaviorRandom = behaviorRandom ?? new SystemCombatRandom();
        _aiOptions = ai;
        _diagonalFactor = effective.DiagonalFactor;
        _npcRange = effective.NpcInteractRangeTiles;
        _goldPerMonsterLevel = effective.GoldPerMonsterLevel;
    }

    /// <summary>
    /// Cria a zona a partir de um mapa lido do Tiled: a grade do mapa é a
    /// colisão, o primeiro ponto <c>entrada</c> (se houver) é o ponto de
    /// entrada, o primeiro ponto <c>renascimento</c> (se houver) é o ponto de
    /// renascimento, as saídas do mapa ficam guardadas, inativas, e a propriedade
    /// <c>segura</c> do mapa marca a zona como segura e as propriedades
    /// <c>bonus_grupo_xp</c> e <c>bonus_grupo_loot</c> dão o bônus de grupo
    /// (<see cref="PartyBonus"/>). Cada ponto
    /// <c>monstro</c> é resolvido contra os dados do jogo e faz surgir
    /// <c>quantidade</c> monstros, cada um num tile livre sorteado a no máximo
    /// <c>raio</c> (Chebyshev) do ponto, fora das saídas. Cada ponto
    /// <c>npc</c> é resolvido contra <c>data/npcs.json</c> e vira uma entidade
    /// <see cref="EntityKind.Npc"/> parada no tile do ponto, depois dos
    /// monstros (ver <c>docs/tecnico/npcs-e-dialogos.md</c>).
    /// </summary>
    /// <param name="zoneId">Id textual da zona (nome do arquivo sem extensão).</param>
    /// <param name="map">Mapa lido pelo <see cref="TmjZoneReader"/>.</param>
    /// <param name="clock">Relógio do ciclo.</param>
    /// <param name="sessions">Controle das sessões na rede.</param>
    /// <param name="options">Valores do movimento e do combate; padrão <see cref="ZoneOptions"/> (provisórios).</param>
    /// <param name="ids">Alocador de ids compartilhado; sem ele, a zona usa um próprio.</param>
    /// <param name="random">Sorteio do dano; padrão <see cref="SystemCombatRandom"/>.</param>
    /// <param name="gameData">Dados do jogo, obrigatórios quando o mapa tem ponto <c>monstro</c> ou <c>npc</c>.</param>
    /// <param name="behaviorRandom">
    /// Sorteio do comportamento dos monstros, separado do dano; padrão <see cref="SystemCombatRandom"/>.
    /// </param>
    /// <param name="aiOptions">Valores de sistema da IA; padrão <see cref="MonsterAiOptions"/> (provisórios).</param>
    /// <exception cref="ArgumentException">
    /// Id fora do formato; ponto de entrada ou de renascimento num tile
    /// bloqueado; ponto <c>monstro</c> sem dados do jogo, com id inexistente em
    /// <c>data/monsters.json</c>, com nível fora da faixa do monstro, num tile
    /// bloqueado, sem tile livre fora de saída no raio, ou numa zona segura;
    /// ponto <c>npc</c> sem dados do jogo, com id inexistente em
    /// <c>data/npcs.json</c>, num tile bloqueado ou dentro de uma saída.
    /// </exception>
    public static Zone FromMap(
        string zoneId,
        ZoneMap map,
        IClock clock,
        ISessionControl sessions,
        ZoneOptions? options = null,
        EntityIdAllocator? ids = null,
        ICombatRandom? random = null,
        GameData? gameData = null,
        ICombatRandom? behaviorRandom = null,
        MonsterAiOptions? aiOptions = null)
    {
        ArgumentNullException.ThrowIfNull(map);

        var entry = map.Points.FirstOrDefault(p => p.Type == ZonePointType.Entry);
        (int X, int Y)? entryTile = entry is null ? null : (entry.X, entry.Y);
        var respawn = map.Points.FirstOrDefault(p => p.Type == ZonePointType.Respawn);
        (int X, int Y)? respawnTile = respawn is null ? null : (respawn.X, respawn.Y);
        var spawnPoints = ResolveMonsterPoints(zoneId, map, gameData);
        var npcPoints = ResolveNpcPoints(zoneId, map, gameData);
        var (gatherPoints, locals) = ResolveQuestPoints(zoneId, map, gameData);

        var zone = new Zone(
            zoneId, map.Grid, entryTile, respawnTile, clock, sessions, options, ids, map.Exits, map.IsSafe, random, behaviorRandom, aiOptions)
        {
            _npcData = gameData,
            _partyBonus = map.PartyBonus,
        };
        foreach (var point in spawnPoints)
        {
            zone.AddSpawnPoint(point);
        }

        foreach (var (x, y, npc) in npcPoints)
        {
            zone.AddNpc(x, y, npc);
        }

        foreach (var point in gatherPoints)
        {
            zone.AddGatherPoint(point);
        }

        zone._locals.AddRange(locals);
        return zone;
    }

    /// <summary>Id textual da zona (nome do arquivo sem extensão).</summary>
    public string ZoneId => _zoneId;

    /// <summary>Grade de bloqueio da zona.</summary>
    public ZoneGrid Grid => _grid;

    /// <summary>Zona segura: escolher alvo vale, mas nenhum ataque acontece.</summary>
    public bool IsSafe => _isSafe;

    /// <summary>
    /// Bônus de grupo da zona, lido do mapa em <see cref="FromMap"/> (sem bônus
    /// nas zonas criadas sem mapa). Só vale com 2 ou mais elegíveis no abate.
    /// </summary>
    public ZonePartyBonus PartyBonus => _partyBonus;

    /// <summary>Diz se a zona tem ponto de entrada (só assim aceita <see cref="Join"/>).</summary>
    public bool HasEntry => _entry is not null;

    /// <summary>Lê as coordenadas do ponto de entrada.</summary>
    /// <returns><c>false</c> se a zona não tem ponto de entrada.</returns>
    public bool TryGetEntry(out int x, out int y)
    {
        if (_entry is { } entry)
        {
            (x, y) = entry;
            return true;
        }

        (x, y) = (0, 0);
        return false;
    }

    /// <summary>
    /// Lê as coordenadas do primeiro ponto <c>renascimento</c> do mapa (só
    /// zonas criadas por <see cref="FromMap"/> podem ter).
    /// </summary>
    /// <returns><c>false</c> se a zona não tem ponto de renascimento.</returns>
    public bool TryGetRespawn(out int x, out int y)
    {
        if (_respawn is { } respawn)
        {
            (x, y) = respawn;
            return true;
        }

        (x, y) = (0, 0);
        return false;
    }

    /// <summary>
    /// Diz se o tile serve para pôr uma entidade parada: dentro da grade e livre.
    /// </summary>
    public bool IsFreeTile(int x, int y) =>
        x >= 0 && y >= 0 && x < _grid.Width && y < _grid.Height && !_grid.IsBlocked(x, y);

    /// <summary>Saídas da zona, na ordem do mapa (ativas ou não).</summary>
    public IReadOnlyList<ZoneExit> Exits => _exits;

    /// <summary>
    /// Pedidos de troca de zona gerados no último <see cref="Step"/>; a lista
    /// é refeita a cada passo.
    /// </summary>
    public IReadOnlyList<ZoneExitRequest> ExitRequests => _exitRequests;

    /// <summary>Quantidade de entidades na zona (jogadores e criaturas).</summary>
    public int Count => _entities.Count;

    /// <summary>Diz se a sessão tem uma entidade na zona.</summary>
    public bool HasSession(long sessionId) => _bySession.ContainsKey(sessionId);

    /// <summary>Lado do setor da área de interesse, em tiles.</summary>
    public int SectorSize => _sectors.SectorSize;

    /// <summary>Quantidade de entidades registradas nos setores da zona.</summary>
    public int SectorEntityCount => _sectors.Count;

    /// <summary>Diz se a entidade está registrada em algum setor da zona.</summary>
    public bool IsInSectors(int entityId) => _sectors.Contains(entityId);

    /// <summary>
    /// Diz se a sessão observadora vê a entidade da sessão alvo (setores a no
    /// máximo 1 de distância). Uma sessão sempre vê a si mesma; sessão fora
    /// da zona não vê nem é vista.
    /// </summary>
    public bool IsVisibleTo(long observerSessionId, long targetSessionId)
    {
        if (!_bySession.TryGetValue(observerSessionId, out var observer)
            || !_bySession.TryGetValue(targetSessionId, out var target))
        {
            return false;
        }

        return ReferenceEquals(observer, target) || Sees(observer, target.X, target.Y);
    }

    /// <summary>Diz se a saída da posição indicada está ativa.</summary>
    public bool IsExitActive(int exitIndex) =>
        exitIndex >= 0 && exitIndex < _exitActive.Length && _exitActive[exitIndex];

    /// <summary>
    /// Ativa a saída da posição indicada: terminar um passo dentro dela passa a
    /// gerar pedido de troca. Quem chama já conferiu o destino.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Posição fora da lista de saídas.</exception>
    public void ActivateExit(int exitIndex)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(exitIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(exitIndex, _exits.Length);

        _exitActive[exitIndex] = true;
    }

    /// <summary>Lê o estado da entidade da sessão.</summary>
    /// <returns><c>false</c> se a sessão não tem entidade na zona.</returns>
    public bool TryGetEntity(long sessionId, out ZoneEntityInfo info)
    {
        if (_bySession.TryGetValue(sessionId, out var entity))
        {
            info = InfoOf(entity);
            return true;
        }

        info = default;
        return false;
    }

    /// <summary>
    /// Passa a consulta de grupos usada no abate (ver <c>docs/tecnico/grupo.md</c>);
    /// <c>null</c> (o padrão) deixa todo mundo solo.
    /// </summary>
    public void SetParties(IPartyLookup? parties) => _parties = parties;

    /// <summary>Acha a sessão do jogador com o id de entidade nesta zona.</summary>
    /// <returns><c>false</c> se não há jogador (entidade com sessão) com esse id na zona.</returns>
    public bool TryGetPlayerSession(int entityId, out long sessionId)
    {
        if (_byId.TryGetValue(entityId, out var entity) && entity.HasSession && entity.Kind == EntityKind.Player)
        {
            sessionId = entity.SessionId;
            return true;
        }

        sessionId = 0;
        return false;
    }

    /// <summary>
    /// Sessões de jogador a até <paramref name="rangeTiles"/> tiles (Chebyshev,
    /// pelo tile atual) da entidade da sessão, ela incluída, em ordem crescente
    /// de id de entidade. Não usa a área de interesse: vale a distância, não os
    /// setores (o chat local, ver <c>docs/tecnico/chat.md</c>).
    /// </summary>
    /// <returns>Vazia se a sessão não está na zona.</returns>
    public IReadOnlyList<long> PlayerSessionsNear(long sessionId, int rangeTiles)
    {
        if (!_bySession.TryGetValue(sessionId, out var center))
        {
            return [];
        }

        return _entities
            .Where(e => e.HasSession
                && e.Kind == EntityKind.Player
                && TileDistance.Chebyshev(center.X, center.Y, e.X, e.Y) <= rangeTiles)
            .OrderBy(e => e.Id)
            .Select(e => e.SessionId)
            .ToArray();
    }

    /// <summary>Lê o estado de qualquer entidade da zona (jogador ou criatura) pelo id.</summary>
    /// <returns><c>false</c> se não há entidade com esse id na zona.</returns>
    public bool TryGetEntityById(int entityId, out ZoneEntityInfo info)
    {
        if (_byId.TryGetValue(entityId, out var entity))
        {
            info = InfoOf(entity);
            return true;
        }

        info = default;
        return false;
    }

    /// <summary>
    /// Põe a sessão na zona, no ponto de entrada, parada. Envia à própria sessão
    /// o <see cref="ServerWelcome"/> e depois um <see cref="EntitySpawned"/> para
    /// cada entidade no alcance, incluindo a dela; envia às sessões no alcance o
    /// <see cref="EntitySpawned"/> do novo jogador.
    /// </summary>
    /// <param name="sessionId">Sessão que entra.</param>
    /// <param name="name">Nome do personagem, já aceito pelo handshake.</param>
    /// <param name="combat">Perfil de combate; sem ele, nível 1 e sem ataque.</param>
    /// <returns>
    /// Id da entidade (do alocador, nunca reaproveitado). Se a sessão já está
    /// na zona, nada muda e o id existente é devolvido.
    /// </returns>
    /// <exception cref="InvalidOperationException">A zona não tem ponto de entrada.</exception>
    public int Join(long sessionId, string name, PlayerCombatant? combat = null)
    {
        ArgumentNullException.ThrowIfNull(name);

        if (_bySession.TryGetValue(sessionId, out var existing))
        {
            return existing.Id;
        }

        if (_entry is not { } entry)
        {
            throw new InvalidOperationException(
                $"A zona '{_zoneId}' não tem ponto de entrada; só se chega nela por uma saída.");
        }

        return JoinAt(sessionId, name, entry.X, entry.Y, combat);
    }

    /// <summary>
    /// Põe a sessão na zona, parada no tile indicado (a posição salva do
    /// personagem). Envia o mesmo que <see cref="Join"/>: à própria sessão o
    /// <see cref="ServerWelcome"/> e depois um <see cref="EntitySpawned"/> para
    /// cada entidade no alcance, incluindo a dela; às sessões no alcance, o
    /// <see cref="EntitySpawned"/> do novo jogador.
    /// </summary>
    /// <param name="sessionId">Sessão que entra.</param>
    /// <param name="name">Nome do personagem.</param>
    /// <param name="x">Coluna do tile.</param>
    /// <param name="y">Fileira do tile.</param>
    /// <param name="combat">Perfil de combate; sem ele, nível 1 e sem ataque.</param>
    /// <returns>
    /// Id da entidade (do alocador). Se a sessão já está na zona, nada muda e
    /// o id existente é devolvido.
    /// </returns>
    /// <exception cref="ArgumentException">Tile bloqueado ou fora da grade.</exception>
    public int JoinAt(long sessionId, string name, int x, int y, PlayerCombatant? combat = null)
    {
        ArgumentNullException.ThrowIfNull(name);

        if (_bySession.TryGetValue(sessionId, out var existing))
        {
            return existing.Id;
        }

        if (!IsFreeTile(x, y))
        {
            throw new ArgumentException(
                $"O tile de entrada ({x}, {y}) precisa ser livre dentro da zona '{_zoneId}'.",
                nameof(x));
        }

        var entity = AddPlayer(sessionId, _ids.Next(), name, x, y, combat, lastCombatAt: null);

        // A ordem importa: o welcome primeiro, depois o estado da zona.
        _sessions.TrySend(sessionId, new ServerWelcome(entity.Id, _zoneId));
        AnnounceArrival(entity);

        return entity.Id;
    }

    /// <summary>
    /// Põe na zona, parada no tile indicado, a entidade que veio de outra zona
    /// por uma saída, mantendo id, nome, perfil de combate e estado de combate.
    /// Envia à própria sessão o <see cref="ZoneChange"/> e depois um
    /// <see cref="EntitySpawned"/> para cada entidade no alcance, incluindo a
    /// dela; envia às sessões no alcance o <see cref="EntitySpawned"/> do
    /// recém-chegado.
    /// </summary>
    /// <param name="sessionId">Sessão.</param>
    /// <param name="entityId">Id da entidade, o mesmo da zona de origem.</param>
    /// <param name="name">Nome.</param>
    /// <param name="x">Coluna do tile de chegada.</param>
    /// <param name="y">Fileira do tile de chegada.</param>
    /// <param name="inCombat">
    /// Se chega em combate; vale só sem <paramref name="lastCombatAt"/> (marca o
    /// último combate agora).
    /// </param>
    /// <param name="combat">Perfil de combate vindo da zona de origem.</param>
    /// <param name="lastCombatAt">Instante do último combate na zona de origem (mesmo relógio).</param>
    /// <param name="skills">
    /// Efeitos ativos e recargas trazidos da zona de origem, com o tempo
    /// restante; os efeitos já entram nos atributos efetivos e quem vê o
    /// recém-chegado (e ele) recebe o <see cref="EffectApplied"/> de cada um.
    /// </param>
    /// <exception cref="InvalidOperationException">A sessão já está na zona.</exception>
    /// <exception cref="ArgumentException">Tile bloqueado ou fora da grade.</exception>
    public void Arrive(
        long sessionId,
        int entityId,
        string name,
        int x,
        int y,
        bool inCombat,
        PlayerCombatant? combat = null,
        TimeSpan? lastCombatAt = null,
        PlayerSkillState? skills = null)
    {
        ArgumentNullException.ThrowIfNull(name);

        if (_bySession.ContainsKey(sessionId))
        {
            throw new InvalidOperationException($"A sessão {sessionId} já está na zona '{_zoneId}'.");
        }

        if (_grid.IsBlocked(x, y))
        {
            throw new ArgumentException(
                $"O tile de chegada ({x}, {y}) precisa ser livre dentro da zona '{_zoneId}'.",
                nameof(x));
        }

        var last = lastCombatAt ?? (inCombat ? _clock.Elapsed : null);
        var entity = AddPlayer(sessionId, entityId, name, x, y, combat, last);
        RestoreSkillState(entity, skills, _clock.Elapsed);

        _sessions.TrySend(sessionId, new ZoneChange(_zoneId, x, y));
        AnnounceArrival(entity);
        CheckLocals(entity);
    }

    /// <summary>
    /// Lê o que a troca de zona precisa levar adiante: o perfil de combate
    /// (com os atributos base) e o instante do último combate.
    /// </summary>
    /// <returns><c>false</c> se a sessão não está na zona.</returns>
    public bool TryGetTransferState(long sessionId, out PlayerCombatant? combat, out TimeSpan? lastCombatAt) =>
        TryGetTransferState(sessionId, out combat, out lastCombatAt, out _);

    /// <summary>
    /// Lê o que a troca de zona precisa levar adiante: o perfil de combate
    /// (com os atributos base), o instante do último combate e os efeitos
    /// ativos e as recargas, com o tempo restante.
    /// </summary>
    /// <returns><c>false</c> se a sessão não está na zona.</returns>
    public bool TryGetTransferState(
        long sessionId, out PlayerCombatant? combat, out TimeSpan? lastCombatAt, out PlayerSkillState? skills)
    {
        if (!_bySession.TryGetValue(sessionId, out var entity))
        {
            combat = null;
            lastCombatAt = null;
            skills = null;
            return false;
        }

        combat = entity.BaseStats is { } stats && entity.Vitals is { } vitals && entity.Attack is { } attack
            ? new PlayerCombatant(
                entity.Level,
                stats,
                vitals,
                attack,
                entity.ClassId,
                entity.Appearance.ToArray(),
                entity.LearnedSkills.Order(StringComparer.Ordinal).ToArray(),
                entity.Quests,
                entity.Inventory,
                entity.Look,
                entity.LootPreferences,
                entity.SharedPvp)
            : null;
        lastCombatAt = entity.LastCombatAt;
        skills = SkillStateOf(entity, _clock.Elapsed);
        return true;
    }

    /// <summary>
    /// Põe na zona, parado num tile livre, um monstro ou NPC sem sessão. Envia o
    /// <see cref="EntitySpawned"/> dele (com tipo e nível) às sessões que veem o
    /// tile. A criatura nunca recebe mensagem, não anda e não pisa em saída.
    /// </summary>
    /// <param name="kind">Tipo: <see cref="EntityKind.Monster"/> ou <see cref="EntityKind.Npc"/>.</param>
    /// <param name="name">Nome exibido.</param>
    /// <param name="level">Nível.</param>
    /// <param name="x">Coluna do tile.</param>
    /// <param name="y">Fileira do tile.</param>
    /// <param name="stats">Atributos (defesas e vida máxima entram no combate).</param>
    /// <param name="vitals">Vida e mana; padrão cheias, pelos atributos.</param>
    /// <returns>Id da entidade, do alocador.</returns>
    /// <exception cref="ArgumentException">Tipo jogador, tipo desconhecido, ou tile bloqueado ou fora da grade.</exception>
    public int AddCreature(
        EntityKind kind, string name, int level, int x, int y, CharacterStats stats, Vitals? vitals = null)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(stats);

        if (kind is not (EntityKind.Monster or EntityKind.Npc))
        {
            throw new ArgumentException(
                $"Só monstro ou NPC entram sem sessão; o tipo {kind} não serve.", nameof(kind));
        }

        if (!IsFreeTile(x, y))
        {
            throw new ArgumentException(
                $"O tile ({x}, {y}) precisa ser livre dentro da zona '{_zoneId}'.", nameof(x));
        }

        var entity = new Entity(_ids.Next(), sessionId: 0, hasSession: false, name, kind, level, x, y)
        {
            BaseStats = stats,
            Stats = stats,
            Vitals = vitals ?? Vitals.FromStats(stats),
        };
        Register(entity);
        AnnounceArrival(entity);
        return entity.Id;
    }

    /// <summary>
    /// Tira a sessão da zona e dos setores e envia <see cref="EntityDespawned"/>
    /// às sessões que viam a entidade. Quem tinha a entidade como alvo fica sem
    /// alvo. Sessão que não está na zona: nada acontece.
    /// </summary>
    public void Leave(long sessionId)
    {
        if (!_bySession.Remove(sessionId, out var entity))
        {
            return;
        }

        _entities.Remove(entity);
        _byId.Remove(entity.Id);
        _sectors.Remove(entity.Id);

        var despawned = new EntityDespawned(entity.Id);
        foreach (var other in _entities)
        {
            if (other.TargetId == entity.Id)
            {
                other.TargetId = null;
            }

            if (Sees(other, entity.X, entity.Y))
            {
                Send(other, despawned);
            }
        }
    }

    /// <summary>
    /// Guarda a direção desejada da entidade da sessão; <see cref="Direction.None"/>
    /// para ao fim do passo em curso. Direção desconhecida, sessão fora da
    /// zona ou jogador morto: ignorada, sem mudar nada.
    /// </summary>
    public void SetIntent(long sessionId, Direction direction)
    {
        if (!direction.IsDefined()
            || !_bySession.TryGetValue(sessionId, out var entity)
            || IsDeadPlayer(entity))
        {
            return;
        }

        entity.Intent = direction;
    }

    /// <summary>
    /// Escolhe o alvo da entidade da sessão. Só vale entidade desta zona,
    /// visível à sessão (área de interesse) e diferente da própria; o resto é
    /// ignorado, sem exceção e sem mudar o alvo atual. NPC pode ser escolhido,
    /// mas não é atacado; jogador só é atacado pelas regras de PvP (ver
    /// <c>docs/tecnico/pvp.md</c>): por esta escolha, só o marcado ou com
    /// karma. A escolha aceita tira o alvo forçado do <see cref="ForceAttack"/>.
    /// Trocar de alvo não muda o ritmo do ataque. Jogador morto não escolhe alvo.
    /// </summary>
    public void SetTarget(long sessionId, int entityId)
    {
        if (!_bySession.TryGetValue(sessionId, out var entity)
            || IsDeadPlayer(entity)
            || entity.Id == entityId
            || !_byId.TryGetValue(entityId, out var target)
            || !Sees(entity, target.X, target.Y))
        {
            return;
        }

        entity.TargetId = entityId;
        entity.ForcedTargetId = null;
    }

    /// <summary>Tira o alvo (e o forçado) da entidade da sessão; sessão fora da zona: nada acontece.</summary>
    public void ClearTarget(long sessionId)
    {
        if (_bySession.TryGetValue(sessionId, out var entity))
        {
            entity.TargetId = null;
            entity.ForcedTargetId = null;
        }
    }

    /// <summary>
    /// Troca o nível e os atributos base da entidade do jogador (subida de
    /// nível), recalcula os efetivos com os efeitos ativos (as máximas da vida
    /// e da mana acompanham os efetivos) e envia o <see cref="EntityLevelUp"/>
    /// às sessões que veem o tile dela, inclusive a própria.
    /// </summary>
    /// <param name="sessionId">Sessão do jogador.</param>
    /// <param name="level">Nível novo.</param>
    /// <param name="stats">Atributos base do nível novo.</param>
    /// <returns><c>false</c> se a sessão não está na zona.</returns>
    public bool SetPlayerProgress(long sessionId, int level, CharacterStats stats) =>
        SetPlayerProgress(sessionId, level, stats, out _);

    /// <summary>Como <see cref="SetPlayerProgress(long, int, CharacterStats)"/>, devolvendo os atributos efetivos.</summary>
    /// <param name="sessionId">Sessão do jogador.</param>
    /// <param name="level">Nível novo.</param>
    /// <param name="stats">Atributos base do nível novo.</param>
    /// <param name="effective">Atributos efetivos (base mais efeitos); a base quando a sessão não está na zona.</param>
    /// <returns><c>false</c> se a sessão não está na zona.</returns>
    public bool SetPlayerProgress(long sessionId, int level, CharacterStats stats, out CharacterStats effective)
    {
        ArgumentNullException.ThrowIfNull(stats);

        if (!_bySession.TryGetValue(sessionId, out var entity))
        {
            effective = stats;
            return false;
        }

        entity.Level = level;
        entity.BaseStats = stats;
        entity.Stats = stats;
        RecomputeStats(entity);
        effective = entity.Stats;
        SendToViewers(entity, new EntityLevelUp(entity.Id, level));

        // O nível novo pode liberar missões: os marcadores à vista mudam.
        RefreshMarkers(entity);
        return true;
    }

    /// <summary>
    /// Troca os atributos base da entidade do jogador depois de equipar ou
    /// desequipar (classe, nível e equipamento), recalcula os efetivos com os
    /// efeitos ativos (as máximas da vida e da mana acompanham, sem curar),
    /// guarda a aparência e envia o <see cref="EntityAppearance"/> às sessões
    /// que veem o tile dela, inclusive a própria.
    /// </summary>
    /// <param name="sessionId">Sessão do jogador.</param>
    /// <param name="baseStats">Atributos base novos.</param>
    /// <param name="appearance">Os 8 ids do equipamento, na ordem de <c>EquipmentSlot</c>, <c>""</c> no vazio.</param>
    /// <param name="effective">Atributos efetivos (base mais efeitos); a base quando a sessão não está na zona.</param>
    /// <returns><c>false</c> se a sessão não está na zona.</returns>
    public bool SetPlayerEquipment(
        long sessionId, CharacterStats baseStats, IReadOnlyList<string> appearance, out CharacterStats effective)
    {
        ArgumentNullException.ThrowIfNull(baseStats);
        ArgumentNullException.ThrowIfNull(appearance);

        if (!_bySession.TryGetValue(sessionId, out var entity))
        {
            effective = baseStats;
            return false;
        }

        entity.BaseStats = baseStats;
        entity.Stats = baseStats;
        RecomputeStats(entity);
        effective = entity.Stats;
        entity.Appearance = NormalizeAppearance(appearance);
        SendToViewers(entity, AppearanceOf(entity));
        return true;
    }

    /// <summary>
    /// Liga ou desliga a placa de loja de jogador da entidade da sessão (ver
    /// <c>docs/tecnico/2026-12-04-lojas-de-jogador.md</c>) e envia o
    /// <see cref="ShopSign"/> às sessões que veem o tile dela, inclusive a
    /// própria. Título vazio (ou nulo) desliga: o <see cref="ShopSign"/> vai
    /// com o título <c>""</c> e o tipo <see cref="PlayerShopKind.Unknown"/>.
    /// Quem entra na visão depois recebe o <see cref="ShopSign"/> logo depois
    /// do <see cref="EntityAppearance"/>. A placa fica só nesta entidade: a
    /// troca de zona e o renascimento criam outra, sem placa.
    /// </summary>
    /// <returns><c>false</c> se a sessão não está na zona.</returns>
    public bool SetShopSign(long sessionId, PlayerShopKind kind, string? title)
    {
        if (!_bySession.TryGetValue(sessionId, out var entity))
        {
            return false;
        }

        var text = title ?? string.Empty;
        entity.ShopTitle = text;
        entity.ShopKind = text.Length == 0 ? PlayerShopKind.Unknown : kind;
        SendToViewers(entity, new ShopSign(entity.Id, entity.ShopKind, entity.ShopTitle));
        return true;
    }

    /// <summary>
    /// Força o estado "em combate" da entidade da sessão: <c>true</c> marca o
    /// último combate agora (dura <see cref="ZoneOptions.CombatTimeoutMs"/>),
    /// <c>false</c> limpa. Usado pelos testes. Sessão fora da zona: nada muda.
    /// </summary>
    public void SetInCombat(long sessionId, bool value)
    {
        if (_bySession.TryGetValue(sessionId, out var entity))
        {
            entity.LastCombatAt = value ? _clock.Elapsed : null;
        }
    }

    /// <summary>
    /// Um passo da zona. Para cada entidade de jogador cujo passo em curso
    /// acabou, confere antes se ela parou dentro de uma saída ativa: fora de
    /// combate, registra um pedido de troca em <see cref="ExitRequests"/> e não
    /// a move neste passo. Senão, a entidade com direção desejada e sem passo
    /// em curso tenta andar um tile; movimento aceito ocupa o destino já neste
    /// passo e gera <see cref="EntityMoved"/> para a própria sessão e para as
    /// que veem a entidade antes e depois do passo. Se o passo muda o setor,
    /// quem passou a vê-la recebe o <see cref="EntitySpawned"/> dela no tile
    /// de destino, quem deixou de vê-la recebe o <see cref="EntityDespawned"/>,
    /// e ela recebe o <see cref="EntitySpawned"/> de cada entidade que entrou
    /// no alcance e o <see cref="EntityDespawned"/> de cada uma que saiu.
    /// Jogador morto não anda nem pede troca de zona. Antes de tudo, os efeitos
    /// de skill vencidos saem e, logo depois, as marcações de PvP vencidas
    /// (quem vê recebe o <see cref="EntityPvpStatus"/> quando o status muda;
    /// ver <c>docs/tecnico/pvp.md</c>). Depois do movimento dos jogadores, nesta ordem:
    /// fechamento dos diálogos com NPC longe demais, reaparecimentos vencidos,
    /// sumiço dos itens no chão vencidos, IA e movimento dos monstros ativos, pedidos de
    /// skill na ordem de chegada (também em zona segura, ver
    /// <c>docs/tecnico/skills.md</c>), ataques dos jogadores (com a tabela de dano de cada
    /// monstro e, pelas regras de PvP, contra jogadores), a fase dos chefes (fases, ajudantes, alvo e skill de área,
    /// ver <c>docs/tecnico/chefes.md</c>), ataques dos monstros (com as mortes de jogadores, em
    /// <see cref="Deaths"/>) e mortes dos monstros (com os abates, em
    /// <see cref="Kills"/>); ver <c>docs/tecnico/monstros.md</c> e
    /// <c>docs/tecnico/progressao.md</c>.
    /// </summary>
    public void Step()
    {
        var now = _clock.Elapsed;
        _exitRequests.Clear();
        _damagedSessions.Clear();
        _kills.Clear();
        _deaths.Clear();
        _statusChangedSessions.Clear();
        _karmaChangedSessions.Clear();
        RollHealed();
        RollLearnedSkills();
        RollQuestSaves();

        ExpireEffects(now);
        ExpirePvpFlags(now);

        foreach (var entity in _entities)
        {
            if (!entity.HasSession || now < entity.MoveEndsAt || IsDeadPlayer(entity))
            {
                continue;
            }

            if (entity.StepPending)
            {
                // O passo terminou agora: a saída só vale no fim do passo.
                entity.StepPending = false;
                if (!IsInCombat(entity, now) && FindActiveExit(entity.X, entity.Y) is { } exit)
                {
                    _exitRequests.Add(new ZoneExitRequest(entity.SessionId, exit));
                    continue;
                }
            }

            if (!entity.Intent.TryGetOffset(out var dx, out var dy))
            {
                continue;
            }

            var targetX = entity.X + dx;
            var targetY = entity.Y + dy;
            var diagonal = dx != 0 && dy != 0;

            if (_grid.IsBlocked(targetX, targetY))
            {
                continue;
            }

            // Diagonal não corta quina: os dois vizinhos ortogonais precisam estar livres.
            if (diagonal && (_grid.IsBlocked(entity.X + dx, entity.Y) || _grid.IsBlocked(entity.X, entity.Y + dy)))
            {
                continue;
            }

            var fromX = entity.X;
            var fromY = entity.Y;
            var durationMs = PlayerStepMs(entity, diagonal);
            entity.X = targetX;
            entity.Y = targetY;
            entity.MoveEndsAt = now + TimeSpan.FromMilliseconds(durationMs);
            entity.StepPending = true;
            var sectorChanged = _sectors.Move(entity.Id, targetX, targetY);

            var moved = new EntityMoved(entity.Id, targetX, targetY, durationMs);
            SendStep(entity, fromX, fromY, moved, sectorChanged);
        }

        CloseDistantDialogs();
        CheckAllLocals();
        ProcessRespawns(now);
        ProcessGatherRespawns(now);
        ProcessLootExpiry(now);
        RunMonsterAi(now);
        ProcessSkillRequests(now);

        if (!_isSafe)
        {
            foreach (var entity in _entities)
            {
                TryAttack(entity, now);
            }

            ProcessBosses(now);

            foreach (var entity in _entities)
            {
                TryMonsterAttack(entity, now);
            }
        }

        RemoveDeadMonsters(now);
    }

    /// <summary>
    /// Duração do passo do jogador: a da zona; com efeito de passo ativo
    /// (lentidão), o passo reto efetivo e a diagonal = passo efetivo × fator
    /// da diagonal, arredondado.
    /// </summary>
    private int PlayerStepMs(Entity entity, bool diagonal)
    {
        if (!HasStepModifier(entity))
        {
            return diagonal ? _diagonalDurationMs : _straightDurationMs;
        }

        var straight = EffectiveStepMs(entity, _straightDurationMs);
        return diagonal ? (int)Math.Round(straight * _diagonalFactor) : straight;
    }

    /// <summary>
    /// O ataque básico de um jogador, se tudo vale: tem perfil e alvo, está
    /// vivo, o alvo é um monstro vivo (e, se for de ponto, não está voltando
    /// ao ponto), o intervalo passou, o alvo está no alcance (Chebyshev) e há
    /// linha de visão. Fora disso nada acontece (o jogador não anda sozinho).
    /// O monstro de ponto golpeado reage (ver <see cref="Provoke"/>) e soma o
    /// dano efetivo (limitado à vida que tinha antes do golpe) na tabela de
    /// dano por jogador, que decide quem recebe a experiência do abate.
    /// Alvo jogador vale pelas regras de PvP (<see cref="CanHitPlayer"/>, ver
    /// <c>docs/tecnico/pvp.md</c>), com o mesmo alcance, a mesma linha de
    /// visão e o mesmo cálculo de dano; o golpe aplica a marcação
    /// (<see cref="OnPlayerHitPlayer"/>) e, com a vida do alvo em 0, ele
    /// morre com quem bateu como matador.
    /// </summary>
    private void TryAttack(Entity attacker, TimeSpan now)
    {
        if (!attacker.HasSession
            || attacker.TargetId is not { } targetId
            || attacker.Attack is not { } attackType
            || attacker.Stats is not { } attackerStats
            || attacker.Vitals is not { IsDead: false }
            || now < attacker.NextAttackAt
            || !_byId.TryGetValue(targetId, out var target)
            || !(target.Kind == EntityKind.Monster || CanHitPlayer(attacker, target, now))
            || target.Brain is { State: MonsterState.Return }
            || target.Stats is not { } targetStats
            || target.Vitals is not { IsDead: false } targetVitals
            || TileDistance.Chebyshev(attacker.X, attacker.Y, target.X, target.Y) > attackerStats.AttackRangeTiles
            || !LineOfSight.HasLineOfSight(_grid, attacker.X, attacker.Y, target.X, target.Y))
        {
            return;
        }

        var damage = DamageCalculator.Compute(attackType, attackerStats, targetStats, _random);
        var hpBefore = targetVitals.CurrentHp;
        targetVitals.TakeDamage(damage);
        target.Brain?.AddDamage(attacker.Id, Math.Min(damage, hpBefore));
        attacker.NextAttackAt = now + TimeSpan.FromMilliseconds(attackerStats.AttackIntervalMs);
        attacker.LastCombatAt = now;
        target.LastCombatAt = now;

        SendDamage(attacker, target, new EntityDamaged(attacker.Id, target.Id, damage, HpPermille(targetVitals)));

        if (target.Brain is not null && !targetVitals.IsDead)
        {
            Provoke(target, attacker, now);
        }

        if (target.HasSession)
        {
            OnPlayerHitPlayer(attacker, target, now);
            if (targetVitals.IsDead)
            {
                KillPlayer(target, attacker);
            }
        }
    }

    /// <summary>
    /// Envia o <see cref="EntityDamaged"/> (ou o <see cref="EntityHealed"/>)
    /// às sessões que veem o tile do alvo, na ordem das entidades; quem agiu e
    /// o alvo, se forem jogadores, sempre recebem.
    /// </summary>
    private void SendDamage(Entity attacker, Entity target, IServerMessage damaged)
    {
        var attackerNotified = !attacker.HasSession;
        var targetNotified = !target.HasSession;
        foreach (var other in _entities)
        {
            if (!other.HasSession)
            {
                continue;
            }

            var isAttacker = ReferenceEquals(other, attacker);
            var isTarget = ReferenceEquals(other, target);
            if (isAttacker || isTarget || Sees(other, target.X, target.Y))
            {
                attackerNotified |= isAttacker;
                targetNotified |= isTarget;
                Send(other, damaged);
            }
        }

        if (!attackerNotified)
        {
            Send(attacker, damaged);
        }

        if (!targetNotified)
        {
            Send(target, damaged);
        }
    }

    /// <summary>
    /// Vida em milésimos da máxima (0 a 1000), arredondada para cima enquanto
    /// houver vida: só a vida 0 dá 0.
    /// </summary>
    public static int HpPermille(Vitals vitals)
    {
        ArgumentNullException.ThrowIfNull(vitals);

        if (vitals.CurrentHp <= 0)
        {
            return 0;
        }

        var value = (((long)vitals.CurrentHp * 1000) + vitals.MaxHp - 1) / vitals.MaxHp;
        return (int)Math.Clamp(value, 1, 1000);
    }

    /// <summary>
    /// Envia as mensagens de um passo aceito, na ordem estável das entidades da zona.
    /// </summary>
    private void SendStep(Entity entity, int fromX, int fromY, EntityMoved moved, bool sectorChanged)
    {
        foreach (var other in _entities)
        {
            if (ReferenceEquals(other, entity))
            {
                Send(entity, moved);
                continue;
            }

            var sawBefore = Sees(other, fromX, fromY);
            var seesAfter = sectorChanged ? Sees(other, entity.X, entity.Y) : sawBefore;

            if (sawBefore && seesAfter)
            {
                Send(other, moved);
            }
            else if (seesAfter)
            {
                SendSpawned(other, entity);
                SendSpawned(entity, other);
            }
            else if (sawBefore)
            {
                Send(other, new EntityDespawned(entity.Id));
                Send(entity, new EntityDespawned(other.Id));

                // NPC que sai da vista sai da tabela de marcadores.
                other.Markers.Remove(entity.Id);
                entity.Markers.Remove(other.Id);
            }
        }
    }

    /// <summary>Envia à sessão da entidade; entidade sem sessão (criatura) não recebe nada.</summary>
    private void Send(Entity entity, IServerMessage message)
    {
        if (entity.HasSession)
        {
            _sessions.TrySend(entity.SessionId, message);
        }
    }

    private static EntitySpawned SpawnedOf(Entity entity) =>
        new(entity.Id, entity.Name, entity.X, entity.Y, entity.Kind, entity.Level);

    private static EntityAppearance AppearanceOf(Entity entity) => new(entity.Id, entity.Appearance.ToArray(), entity.Look);

    /// <summary>Copia a aparência em 8 posições: falta ou nulo vira <c>""</c>, o excesso é ignorado.</summary>
    private static string[] NormalizeAppearance(IReadOnlyList<string>? appearance)
    {
        var slots = new string[Valdren.Shared.Items.Equipment.SlotCount];
        for (var i = 0; i < slots.Length; i++)
        {
            slots[i] = appearance is not null && i < appearance.Count ? appearance[i] ?? string.Empty : string.Empty;
        }

        return slots;
    }

    /// <summary>
    /// Envia ao receptor o <see cref="EntitySpawned"/> da entidade, logo
    /// depois o <see cref="EntityAppearance"/> se ela é um jogador (seguido
    /// do <see cref="ShopSign"/> de quem tem loja e do
    /// <see cref="EntityPvpStatus"/> de quem está marcado ou com karma), o
    /// <see cref="EntityDied"/> se ela é um jogador morto, e um
    /// <see cref="EffectApplied"/> por efeito ativo dela, com o tempo restante.
    /// </summary>
    private void SendSpawned(Entity receiver, Entity subject)
    {
        if (!receiver.HasSession)
        {
            return;
        }

        Send(receiver, SpawnedOf(subject));
        if (subject.HasSession)
        {
            Send(receiver, AppearanceOf(subject));
            if (subject.ShopTitle.Length > 0)
            {
                Send(receiver, new ShopSign(subject.Id, subject.ShopKind, subject.ShopTitle));
            }

            var pvp = subject.Pvp.StatusAt(_clock.Elapsed);
            if (pvp != PvpStatus.Normal)
            {
                Send(receiver, new EntityPvpStatus(subject.Id, pvp));
            }
        }

        if (subject.Npc is not null)
        {
            SendMarkerOnSpawn(receiver, subject);
        }

        if (IsDeadPlayer(subject))
        {
            Send(receiver, new EntityDied(subject.Id));
        }

        SendActiveEffects(receiver, subject);
    }

    /// <summary>
    /// Envia a mensagem às sessões que veem o tile da entidade, na ordem das
    /// entidades; a própria entidade, se tem sessão, sempre recebe.
    /// </summary>
    private void SendToViewers(Entity entity, IServerMessage message)
    {
        foreach (var other in _entities)
        {
            if (other.HasSession && (ReferenceEquals(other, entity) || Sees(other, entity.X, entity.Y)))
            {
                Send(other, message);
            }
        }
    }

    /// <summary>Jogador (com sessão) com vida 0.</summary>
    private static bool IsDeadPlayer(Entity entity) => entity.HasSession && entity.Vitals is { IsDead: true };

    private ZoneEntityInfo InfoOf(Entity entity) => new(
        entity.Id,
        entity.Name,
        entity.X,
        entity.Y,
        entity.Intent,
        _clock.Elapsed < entity.MoveEndsAt,
        IsInCombat(entity, _clock.Elapsed),
        entity.Kind,
        entity.Level,
        entity.TargetId,
        entity.Vitals?.CurrentHp,
        entity.Vitals?.MaxHp);

    private bool IsInCombat(Entity entity, TimeSpan now) =>
        entity.LastCombatAt is { } last && now < last + _combatTimeout;

    /// <summary>Diz se o observador vê o tile (setores a no máximo 1 de distância).</summary>
    private bool Sees(Entity observer, int x, int y) => _sectors.IsInRange(observer.X, observer.Y, x, y);

    private ZoneExit? FindActiveExit(int x, int y)
    {
        for (var i = 0; i < _exits.Length; i++)
        {
            var exit = _exits[i];
            if (_exitActive[i]
                && x >= exit.X && x < exit.X + exit.Width
                && y >= exit.Y && y < exit.Y + exit.Height)
            {
                return exit;
            }
        }

        return null;
    }

    private Entity AddPlayer(
        long sessionId, int entityId, string name, int x, int y, PlayerCombatant? combat, TimeSpan? lastCombatAt)
    {
        var entity = new Entity(entityId, sessionId, hasSession: true, name, EntityKind.Player, combat?.Level ?? 1, x, y)
        {
            BaseStats = combat?.Stats,
            Stats = combat?.Stats,
            ClassId = combat?.ClassId,
            Vitals = combat?.Vitals,
            Attack = combat?.BasicAttack,
            LastCombatAt = lastCombatAt,
            Appearance = NormalizeAppearance(combat?.Appearance),
            Look = combat?.LookOrDefault ?? CharacterLookDefaults.Look,
            Quests = combat?.Quests,
            Inventory = combat?.Inventory,
            LootPreferences = combat?.Loot,
            Pvp = combat?.Pvp ?? new PvpState(),
            SharedPvp = combat?.Pvp,
        };
        entity.LastSentPvpStatus = entity.Pvp.StatusAt(_clock.Elapsed);
        foreach (var skillId in combat?.LearnedSkills ?? [])
        {
            entity.LearnedSkills.Add(skillId);
        }

        Register(entity);
        _bySession.Add(sessionId, entity);
        return entity;
    }

    private void Register(Entity entity)
    {
        _sectors.Add(entity.Id, entity.X, entity.Y);
        _entities.Add(entity);
        _byId.Add(entity.Id, entity);
    }

    /// <summary>
    /// Envia ao recém-chegado (se tem sessão) um <see cref="EntitySpawned"/> por
    /// entidade no alcance (incluindo a dele) e às sessões no alcance o
    /// <see cref="EntitySpawned"/> dele. Jogador morto vem seguido do
    /// <see cref="EntityDied"/> dele.
    /// </summary>
    private void AnnounceArrival(Entity entity)
    {
        if (entity.HasSession)
        {
            foreach (var other in _entities)
            {
                if (ReferenceEquals(other, entity) || Sees(entity, other.X, other.Y))
                {
                    SendSpawned(entity, other);
                }
            }
        }

        foreach (var other in _entities)
        {
            if (!ReferenceEquals(other, entity) && Sees(other, entity.X, entity.Y))
            {
                SendSpawned(other, entity);
            }
        }
    }

    private sealed class Entity(
        int id, long sessionId, bool hasSession, string name, EntityKind kind, int level, int x, int y)
    {
        public int Id { get; } = id;

        /// <summary>Sessão do jogador; sem sentido quando <see cref="HasSession"/> é falso.</summary>
        public long SessionId { get; } = sessionId;

        /// <summary>Jogador ligado a uma sessão; criaturas não têm.</summary>
        public bool HasSession { get; } = hasSession;

        public string Name { get; } = name;

        public EntityKind Kind { get; } = kind;

        /// <summary>Nível; muda na subida de nível do jogador.</summary>
        public int Level { get; set; } = level;

        public int X { get; set; } = x;

        public int Y { get; set; } = y;

        public Direction Intent { get; set; } = Direction.None;

        public TimeSpan MoveEndsAt { get; set; } = TimeSpan.Zero;

        /// <summary>Há um passo começado cujo fim ainda não foi tratado.</summary>
        public bool StepPending { get; set; }

        /// <summary>
        /// Atributos base (classe e nível do jogador, monstro no nível, ou os
        /// da criatura); <c>null</c> sem perfil. Mudam na subida de nível do jogador.
        /// </summary>
        public CharacterStats? BaseStats { get; set; }

        /// <summary>
        /// Atributos efetivos: a base mais os efeitos ativos, com os pisos;
        /// <c>null</c> sem perfil. São os usados no combate.
        /// </summary>
        public CharacterStats? Stats { get; set; }

        /// <summary>Classe do jogador (para saber que skills estão liberadas); <c>null</c> em criaturas.</summary>
        public string? ClassId { get; init; }

        /// <summary>Ids das skills aprendidas com o mestre da classe; vazio em criaturas.</summary>
        public HashSet<string> LearnedSkills { get; } = new(StringComparer.Ordinal);

        /// <summary>Efeitos com duração ativos, na ordem em que entraram.</summary>
        public List<ActiveEffect> Effects { get; } = [];

        /// <summary>Recargas: id da skill → instante em que libera.</summary>
        public Dictionary<string, TimeSpan> Cooldowns { get; } = new(StringComparer.Ordinal);

        /// <summary>Vida e mana; <c>null</c> sem perfil.</summary>
        public Vitals? Vitals { get; init; }

        /// <summary>Tipo do ataque básico; <c>null</c> quando a entidade não ataca.</summary>
        public AttackType? Attack { get; init; }

        /// <summary>Id do alvo escolhido.</summary>
        public int? TargetId { get; set; }

        /// <summary>Instante a partir do qual o próximo ataque pode sair.</summary>
        public TimeSpan NextAttackAt { get; set; } = TimeSpan.Zero;

        /// <summary>Instante do último ataque dado ou recebido; bloqueia as saídas enquanto em combate.</summary>
        public TimeSpan? LastCombatAt { get; set; }

        /// <summary>Estado da IA; só os monstros de ponto têm.</summary>
        public MonsterBrain? Brain { get; init; }

        /// <summary>
        /// Aparência do jogador: os 8 ids do equipamento, na ordem de
        /// <c>EquipmentSlot</c>, <c>""</c> no vazio. Criaturas ficam com tudo vazio e nunca a enviam.
        /// </summary>
        public string[] Appearance { get; set; } = NormalizeAppearance(null);

        /// <summary>
        /// Aparência escolhida na criação (gênero, pele, penteado e cor do
        /// cabelo); a padrão quando o jogador entrou sem ela. Não muda com o equipamento.
        /// </summary>
        public CharacterLook Look { get; set; } = CharacterLookDefaults.Look;

        /// <summary>
        /// Tipo da loja de jogador aberta; <see cref="PlayerShopKind.Unknown"/>
        /// sem loja. Não passa para a entidade nova da troca de zona nem do renascimento.
        /// </summary>
        public PlayerShopKind ShopKind { get; set; }

        /// <summary>Título da placa da loja de jogador; vazio sem loja.</summary>
        public string ShopTitle { get; set; } = string.Empty;

        /// <summary>Dados do NPC; só as entidades de NPC vindas de ponto <c>npc</c> têm.</summary>
        public NpcData? Npc { get; init; }

        /// <summary>Diálogo aberto do jogador; <c>null</c> sem diálogo.</summary>
        public OpenDialog? Dialog { get; set; }

        /// <summary>Missões do jogador (a instância do personagem em jogo); <c>null</c> sem missões e em criaturas.</summary>
        public QuestLog? Quests { get; init; }

        /// <summary>Inventário do jogador (a instância do personagem em jogo); <c>null</c> sem inventário e em criaturas.</summary>
        public Inventory? Inventory { get; init; }

        /// <summary>Ponto de coleta; só as entidades de item de coleta têm.</summary>
        public GatherPoint? Gather { get; init; }

        /// <summary>Item no chão (loot de monstro, só do dono); só as entidades de item no chão têm.</summary>
        public GroundLoot? Loot { get; init; }

        /// <summary>
        /// Preferências de loot do jogador (a instância do personagem em jogo);
        /// <c>null</c> é auto-loot ligado, e em criaturas não tem sentido.
        /// </summary>
        public LootPreferences? LootPreferences { get; set; }

        /// <summary>
        /// Estado de PvP do jogador, com o karma e a marcação: a instância do
        /// personagem em jogo (<see cref="SharedPvp"/>) ou, quando ele entrou
        /// sem ela, uma própria da entidade. Em criaturas fica vazio e sem uso.
        /// </summary>
        public PvpState Pvp { get; init; } = new();

        /// <summary>
        /// O estado de PvP recebido no perfil de combate (a instância do
        /// personagem em jogo); <c>null</c> se o jogador entrou sem ele. É o
        /// que a troca de zona leva adiante.
        /// </summary>
        public PvpState? SharedPvp { get; init; }

        /// <summary>
        /// Id do jogador escolhido pelo <c>ForceAttack</c> (ataque forçado);
        /// <c>null</c> sem alvo forçado. Qualquer outra escolha de alvo o limpa.
        /// </summary>
        public int? ForcedTargetId { get; set; }

        /// <summary>Último status de PvP enviado a quem vê; o <c>EntityPvpStatus</c> sai quando o calculado muda.</summary>
        public PvpStatus LastSentPvpStatus { get; set; }

        /// <summary>Último marcador de missão enviado ao jogador, por id da entidade do NPC à vista (sem os <see cref="QuestMarker.None"/>).</summary>
        public Dictionary<int, QuestMarker> Markers { get; } = new();
    }
}
