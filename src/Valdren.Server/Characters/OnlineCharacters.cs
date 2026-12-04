using System.Diagnostics.CodeAnalysis;
using Valdren.Server.World;
using Valdren.Shared;
using Valdren.Shared.ActionBar;
using Valdren.Shared.Items;
using Valdren.Shared.Messages;
using Valdren.Shared.Pvp;
using Valdren.Shared.Quests;
using Valdren.Shared.Stats;

namespace Valdren.Server.Characters;

/// <summary>
/// Estado de um personagem dentro do jogo que não fica na zona: id no banco,
/// nome, classe, nível, experiência, atributos calculados, vida e mana
/// atuais, o inventário, o equipamento, as skills aprendidas e as missões. A zona e o tile ficam no <see cref="GameWorld"/>; por isso a troca
/// de zona não precisa levar nada daqui.
/// </summary>
public sealed class OnlineCharacter
{
    /// <summary>Cria o estado do personagem em jogo.</summary>
    /// <param name="characterId">Id do personagem no banco.</param>
    /// <param name="name">Nome.</param>
    /// <param name="classId">Id da classe.</param>
    /// <param name="level">Nível.</param>
    /// <param name="experience">Experiência dentro do nível.</param>
    /// <param name="stats">Atributos calculados (classe, nível e modificadores).</param>
    /// <param name="vitals">Vida e mana atuais.</param>
    /// <param name="inventory">Inventário do personagem.</param>
    /// <param name="equipment">Equipamento do personagem.</param>
    /// <param name="learnedSkills">Ids das skills aprendidas; nulo é nenhuma.</param>
    /// <param name="quests">Missões do personagem; nulo é nenhuma (um estado vazio novo).</param>
    /// <param name="pvp">Estado de PvP, com o karma vindo do banco; nulo é sem karma (um estado novo).</param>
    public OnlineCharacter(
        long characterId,
        string name,
        string classId,
        int level,
        long experience,
        CharacterStats stats,
        Vitals vitals,
        Inventory inventory,
        Equipment equipment,
        IEnumerable<string>? learnedSkills = null,
        QuestLog? quests = null,
        PvpState? pvp = null)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(classId);
        ArgumentNullException.ThrowIfNull(stats);
        ArgumentNullException.ThrowIfNull(vitals);
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(equipment);

        CharacterId = characterId;
        Name = name;
        ClassId = classId;
        Level = level;
        Experience = experience;
        Stats = stats;
        Vitals = vitals;
        Inventory = inventory;
        Equipment = equipment;
        Quests = quests ?? new QuestLog();
        Pvp = pvp ?? new PvpState();
        foreach (var skillId in learnedSkills ?? [])
        {
            _learnedSkills.Add(skillId);
        }
    }

    /// <summary>
    /// Missões do personagem: a mesma instância que a zona usa (mutável, só
    /// na thread do ciclo).
    /// </summary>
    public QuestLog Quests { get; }

    /// <summary>
    /// Estado de PvP (karma e marcação; ver <c>docs/tecnico/pvp.md</c>): a
    /// mesma instância que a zona usa (mutável, só na thread do ciclo). O
    /// karma vem do banco e vai na cópia; a marcação começa vazia e não é gravada.
    /// </summary>
    public PvpState Pvp { get; }

    private readonly HashSet<string> _learnedSkills = new(StringComparer.Ordinal);

    /// <summary>Ids das skills aprendidas com o mestre (sem ordem; só na thread do ciclo).</summary>
    public IReadOnlyCollection<string> LearnedSkills => _learnedSkills;

    /// <summary>Acrescenta uma skill aprendida (copiada da zona no passo).</summary>
    /// <returns><c>false</c> se ela já estava aprendida.</returns>
    public bool Learn(string skillId)
    {
        ArgumentNullException.ThrowIfNull(skillId);
        return _learnedSkills.Add(skillId);
    }

    /// <summary>
    /// Barra de ação do personagem (mutável, só na thread do ciclo; ver
    /// <c>docs/tecnico/barra-de-acao.md</c>). Vazia até o <see cref="GameStep"/>
    /// trocá-la pela carregada na entrada.
    /// </summary>
    public ActionBar ActionBar { get; set; } = new();

    private readonly Dictionary<string, TimeSpan> _itemCooldowns = new(StringComparer.Ordinal);

    /// <summary>
    /// Fim da recarga do item, no relógio do ciclo; <c>null</c> sem recarga
    /// registrada. A recarga fica no personagem em jogo: sobrevive à troca de
    /// zona e à morte e não é gravada.
    /// </summary>
    public TimeSpan? ItemCooldownEnd(string itemId) =>
        _itemCooldowns.TryGetValue(itemId, out var end) ? end : null;

    /// <summary>Marca o fim da recarga do item, no relógio do ciclo.</summary>
    public void SetItemCooldownEnd(string itemId, TimeSpan end)
    {
        ArgumentNullException.ThrowIfNull(itemId);
        _itemCooldowns[itemId] = end;
    }

    /// <summary>Inventário do personagem (mutável, só na thread do ciclo).</summary>
    public Inventory Inventory { get; }

    /// <summary>Equipamento do personagem (mutável, só na thread do ciclo).</summary>
    public Equipment Equipment { get; }

    /// <summary>Id do personagem no banco.</summary>
    public long CharacterId { get; }

    /// <summary>Nome.</summary>
    public string Name { get; }

    /// <summary>Id da classe.</summary>
    public string ClassId { get; }

    /// <summary>Nível (muda na subida de nível, só na thread do ciclo).</summary>
    public int Level { get; private set; }

    /// <summary>
    /// Experiência dentro do nível atual, de 0 até a experiência para o
    /// próximo nível menos 1 (muda no ganho e na morte, só na thread do ciclo).
    /// </summary>
    public long Experience { get; private set; }

    /// <summary>
    /// Atributos efetivos: classe, nível e equipamento mais os efeitos de skill ativos
    /// (mudam na subida de nível e com os efeitos, só na thread do ciclo).
    /// </summary>
    public CharacterStats Stats { get; private set; }

    /// <summary>
    /// Troca nível, experiência e atributos (ganho, subida de nível ou morte).
    /// A vida e a mana não mudam aqui: quem chama ajusta o <see cref="Vitals"/>.
    /// </summary>
    /// <param name="level">Nível.</param>
    /// <param name="experience">Experiência dentro do nível.</param>
    /// <param name="stats">Atributos do nível.</param>
    public void SetProgress(int level, long experience, CharacterStats stats)
    {
        ArgumentNullException.ThrowIfNull(stats);

        Level = level;
        Experience = experience;
        Stats = stats;
    }

    /// <summary>
    /// Troca só os atributos (efetivos, com os efeitos de skill ativos),
    /// sem mudar nível nem experiência.
    /// </summary>
    /// <param name="stats">Atributos efetivos.</param>
    public void SetStats(CharacterStats stats)
    {
        ArgumentNullException.ThrowIfNull(stats);
        Stats = stats;
    }

    /// <summary>Vida e mana atuais (mutável, só na thread do ciclo).</summary>
    public Vitals Vitals { get; }

    /// <summary>
    /// Se o estado mudou no passo atual e o <see cref="PlayerStatus"/> precisa
    /// ser reenviado no fim dele.
    /// </summary>
    public bool StatusChanged { get; set; }

    /// <summary>Monta o <see cref="PlayerStatus"/> com o estado atual.</summary>
    public PlayerStatus ToStatus() => new(
        Level,
        Experience,
        Vitals.CurrentHp,
        Vitals.MaxHp,
        Vitals.CurrentMp,
        Vitals.MaxMp,
        Stats.PhysicalAttack,
        Stats.MagicAttack,
        Stats.PhysicalDefense,
        Stats.MagicDefense,
        Stats.AttackIntervalMs,
        Stats.AttackRangeTiles,
        Stats.HpRegenTenths,
        Stats.MpRegenTenths);
}

/// <summary>
/// Personagens dentro do jogo, por sessão, e montagem das cópias
/// (<see cref="CharacterSnapshot"/>) com a posição do <see cref="GameWorld"/>.
/// </summary>
/// <remarks>Uso exclusivo da thread do ciclo, sem trava.</remarks>
public sealed class OnlineCharacters
{
    private readonly Dictionary<long, OnlineCharacter> _bySession = new();

    // Nome normalizado (CharacterNameRules.Normalize) → sessão, para o convite de grupo por nome.
    private readonly Dictionary<string, long> _byName = new(StringComparer.Ordinal);

    /// <summary>Quantidade de personagens dentro do jogo.</summary>
    public int Count => _bySession.Count;

    /// <summary>Sessões com personagem dentro do jogo (sem ordem garantida).</summary>
    public IEnumerable<long> Sessions => _bySession.Keys;

    /// <summary>Registra o personagem da sessão; substitui o que houver (e o índice por nome).</summary>
    public void Add(long sessionId, OnlineCharacter character)
    {
        ArgumentNullException.ThrowIfNull(character);

        if (_bySession.TryGetValue(sessionId, out var previous))
        {
            RemoveName(sessionId, previous);
        }

        _bySession[sessionId] = character;
        _byName[CharacterNameRules.Normalize(character.Name)] = sessionId;
    }

    /// <summary>Tira a sessão da tabela e do índice por nome.</summary>
    /// <returns><c>false</c> se a sessão não tinha personagem.</returns>
    public bool Remove(long sessionId)
    {
        if (!_bySession.Remove(sessionId, out var character))
        {
            return false;
        }

        RemoveName(sessionId, character);
        return true;
    }

    /// <summary>Lê o personagem da sessão.</summary>
    public bool TryGet(long sessionId, [NotNullWhen(true)] out OnlineCharacter? character) =>
        _bySession.TryGetValue(sessionId, out character);

    /// <summary>
    /// Acha o personagem em jogo pelo nome, sem diferença de caixa
    /// (<see cref="CharacterNameRules.Normalize"/>, a mesma regra da unicidade no banco).
    /// </summary>
    /// <returns><c>false</c> se o nome é nulo ou vazio ou ninguém em jogo o tem.</returns>
    public bool TryGetByName(string? name, out long sessionId, [NotNullWhen(true)] out OnlineCharacter? character)
    {
        if (!string.IsNullOrEmpty(name)
            && _byName.TryGetValue(CharacterNameRules.Normalize(name), out sessionId)
            && _bySession.TryGetValue(sessionId, out character))
        {
            return true;
        }

        sessionId = 0;
        character = null;
        return false;
    }

    private void RemoveName(long sessionId, OnlineCharacter character)
    {
        var key = CharacterNameRules.Normalize(character.Name);
        if (_byName.TryGetValue(key, out var owner) && owner == sessionId)
        {
            _byName.Remove(key);
        }
    }

    /// <summary>
    /// Monta a cópia do personagem da sessão, com a zona e o tile atuais no mundo.
    /// </summary>
    /// <returns><c>null</c> se a sessão não tem personagem ou não está em nenhuma zona.</returns>
    public CharacterSnapshot? Snapshot(long sessionId, GameWorld world, DateTimeOffset takenAt)
    {
        ArgumentNullException.ThrowIfNull(world);

        if (!_bySession.TryGetValue(sessionId, out var character)
            || !world.TryGetZoneOf(sessionId, out var zone)
            || !zone.TryGetEntity(sessionId, out var entity))
        {
            return null;
        }

        // As aprendidas na zona ainda não copiadas (aprendeu e saiu no mesmo
        // passo) entram também: o personagem em jogo nunca perde uma skill.
        if (zone.TryGetLearnedSkills(sessionId, out var inZone))
        {
            foreach (var skillId in inZone)
            {
                character.Learn(skillId);
            }
        }

        return new CharacterSnapshot(
            character.CharacterId,
            zone.ZoneId,
            entity.X,
            entity.Y,
            character.Level,
            character.Experience,
            character.Vitals.CurrentHp,
            character.Vitals.CurrentMp,
            takenAt,
            character.Inventory.ToEntries(),
            character.Equipment.ToEntries(),
            character.LearnedSkills.Order(StringComparer.Ordinal).ToArray(),
            character.Quests.ActiveEntries(),
            character.Quests.CompletedIds,
            character.ActionBar.ToEntries(),
            character.Pvp.Karma);
    }

    /// <summary>Monta a cópia de todos os personagens dentro do jogo.</summary>
    public List<CharacterSnapshot> SnapshotAll(GameWorld world, DateTimeOffset takenAt)
    {
        ArgumentNullException.ThrowIfNull(world);

        var snapshots = new List<CharacterSnapshot>(_bySession.Count);
        foreach (var sessionId in _bySession.Keys)
        {
            if (Snapshot(sessionId, world, takenAt) is { } snapshot)
            {
                snapshots.Add(snapshot);
            }
        }

        return snapshots;
    }
}
