using System.Diagnostics.CodeAnalysis;

namespace Valdren.Shared.Data;

/// <summary>
/// Dados do jogo já validados (classes, monstros, a curva de níveis, as skills, os itens, os nós de diálogo, os NPCs, as missões e os valores de aparência), na
/// ordem dos arquivos e indexados por id com comparação exata (ordinal).
/// Imutável: pode ser lido de qualquer thread. Montado por <see cref="GameDataLoader"/>.
/// </summary>
public sealed class GameData
{
    private readonly Dictionary<string, ClassData> _classes = new(StringComparer.Ordinal);
    private readonly Dictionary<string, MonsterData> _monsters = new(StringComparer.Ordinal);
    private readonly Dictionary<int, LevelData> _levels = new();
    private readonly Dictionary<string, SkillData> _skills = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ItemData> _items = new(StringComparer.Ordinal);
    private readonly Dictionary<string, DialogNodeData> _dialogs = new(StringComparer.Ordinal);
    private readonly Dictionary<string, NpcData> _npcs = new(StringComparer.Ordinal);
    private readonly Dictionary<string, QuestData> _quests = new(StringComparer.Ordinal);
    private readonly Dictionary<string, AppearanceOptionData> _appearance = new(StringComparer.Ordinal);

    /// <summary>Monta o conjunto. Ids repetidos numa coleção são recusados.</summary>
    /// <param name="classes">Classes.</param>
    /// <param name="monsters">Monstros.</param>
    /// <param name="levels">
    /// Curva de níveis; padrão vazia. Curva vazia é só para testes que montam
    /// o <see cref="GameData"/> à mão: com ela, a experiência nunca muda (sem
    /// ganho nem perda). O <see cref="GameDataLoader"/> sempre exige
    /// <c>data/levels.json</c>.
    /// </param>
    /// <param name="skills">Skills; padrão nenhuma (para quem monta à mão).</param>
    /// <param name="items">Itens; padrão nenhum (para quem monta à mão).</param>
    /// <param name="dialogs">Nós de diálogo; padrão nenhum (para quem monta à mão).</param>
    /// <param name="npcs">NPCs; padrão nenhum (para quem monta à mão).</param>
    /// <param name="quests">Missões; padrão nenhuma (para quem monta à mão).</param>
    /// <param name="appearance">Valores de aparência; padrão nenhum (para quem monta à mão).</param>
    /// <exception cref="ArgumentException">Id ou nível repetido.</exception>
    public GameData(
        IEnumerable<ClassData> classes,
        IEnumerable<MonsterData> monsters,
        IEnumerable<LevelData>? levels = null,
        IEnumerable<SkillData>? skills = null,
        IEnumerable<ItemData>? items = null,
        IEnumerable<DialogNodeData>? dialogs = null,
        IEnumerable<NpcData>? npcs = null,
        IEnumerable<QuestData>? quests = null,
        IEnumerable<AppearanceOptionData>? appearance = null)
    {
        ArgumentNullException.ThrowIfNull(classes);
        ArgumentNullException.ThrowIfNull(monsters);

        var classList = classes.ToArray();
        foreach (var item in classList)
        {
            _classes.Add(item.Id, item);
        }

        var monsterList = monsters.ToArray();
        foreach (var item in monsterList)
        {
            _monsters.Add(item.Id, item);
        }

        var levelList = levels?.ToArray() ?? [];
        foreach (var item in levelList)
        {
            _levels.Add(item.Level, item);
        }

        var skillList = skills?.ToArray() ?? [];
        foreach (var item in skillList)
        {
            _skills.Add(item.Id, item);
        }

        var itemList = items?.ToArray() ?? [];
        foreach (var item in itemList)
        {
            _items.Add(item.Id, item);
        }

        var dialogList = dialogs?.ToArray() ?? [];
        foreach (var item in dialogList)
        {
            _dialogs.Add(item.Id, item);
        }

        var npcList = npcs?.ToArray() ?? [];
        foreach (var item in npcList)
        {
            _npcs.Add(item.Id, item);
        }

        var questList = quests?.ToArray() ?? [];
        foreach (var item in questList)
        {
            _quests.Add(item.Id, item);
        }

        var appearanceList = appearance?.ToArray() ?? [];
        foreach (var item in appearanceList)
        {
            _appearance.Add(item.Id, item);
        }

        Classes = classList;
        Monsters = monsterList;
        Levels = levelList;
        Skills = skillList;
        Items = itemList;
        Dialogs = dialogList;
        Npcs = npcList;
        Quests = questList;
        Appearance = appearanceList;
    }

    /// <summary>Valores de aparência, na ordem de <c>data/appearance.json</c>.</summary>
    public IReadOnlyList<AppearanceOptionData> Appearance { get; }

    /// <summary>Valor de aparência pelo id, com comparação exata; <c>false</c> para id desconhecido ou nulo.</summary>
    public bool TryGetAppearance(string? id, [NotNullWhen(true)] out AppearanceOptionData? found)
    {
        if (id is not null && _appearance.TryGetValue(id, out var item))
        {
            found = item;
            return true;
        }

        found = null;
        return false;
    }

    /// <summary>
    /// Diz se o texto é o id de um valor de aparência da opção pedida, com
    /// comparação exata (ordinal): <c>Masculino</c>, nulo, vazio ou id de
    /// outra opção são inválidos.
    /// </summary>
    public bool IsAppearance(string? id, AppearanceOption option) =>
        TryGetAppearance(id, out var item) && item.Option == option;

    /// <summary>Missões, na ordem de <c>data/quests.json</c>.</summary>
    public IReadOnlyList<QuestData> Quests { get; }

    /// <summary>Missão pelo id, com comparação exata; <c>false</c> para id desconhecido ou nulo.</summary>
    public bool TryGetQuest(string? id, [NotNullWhen(true)] out QuestData? found)
    {
        if (id is not null && _quests.TryGetValue(id, out var item))
        {
            found = item;
            return true;
        }

        found = null;
        return false;
    }

    /// <summary>Nós de diálogo, na ordem de <c>data/dialogs.json</c>.</summary>
    public IReadOnlyList<DialogNodeData> Dialogs { get; }

    /// <summary>Nó de diálogo pelo id, com comparação exata; <c>false</c> para id desconhecido ou nulo.</summary>
    public bool TryGetDialog(string? id, [NotNullWhen(true)] out DialogNodeData? found)
    {
        if (id is not null && _dialogs.TryGetValue(id, out var item))
        {
            found = item;
            return true;
        }

        found = null;
        return false;
    }

    /// <summary>NPCs, na ordem de <c>data/npcs.json</c>.</summary>
    public IReadOnlyList<NpcData> Npcs { get; }

    /// <summary>NPC pelo id, com comparação exata; <c>false</c> para id desconhecido ou nulo.</summary>
    public bool TryGetNpc(string? id, [NotNullWhen(true)] out NpcData? found)
    {
        if (id is not null && _npcs.TryGetValue(id, out var item))
        {
            found = item;
            return true;
        }

        found = null;
        return false;
    }

    /// <summary>
    /// NPC pelo nome de exibição (o que chega no <c>EntitySpawned</c>), com
    /// comparação exata (ordinal); com nomes repetidos, o primeiro na ordem
    /// do arquivo. <c>false</c> para nome desconhecido ou nulo.
    /// </summary>
    public bool TryGetNpcByName(string? name, [NotNullWhen(true)] out NpcData? found)
    {
        if (name is not null)
        {
            foreach (var item in Npcs)
            {
                if (string.Equals(item.Name, name, StringComparison.Ordinal))
                {
                    found = item;
                    return true;
                }
            }
        }

        found = null;
        return false;
    }

    /// <summary>Itens, na ordem de <c>data/items.json</c>.</summary>
    public IReadOnlyList<ItemData> Items { get; }

    /// <summary>Item pelo id, com comparação exata; <c>false</c> para id desconhecido ou nulo.</summary>
    public bool TryGetItem(string? id, [NotNullWhen(true)] out ItemData? found)
    {
        if (id is not null && _items.TryGetValue(id, out var item))
        {
            found = item;
            return true;
        }

        found = null;
        return false;
    }

    /// <summary>Skills, na ordem de <c>data/skills.json</c>.</summary>
    public IReadOnlyList<SkillData> Skills { get; }

    /// <summary>Skill pelo id, com comparação exata; <c>false</c> para id desconhecido ou nulo.</summary>
    public bool TryGetSkill(string? id, [NotNullWhen(true)] out SkillData? found)
    {
        if (id is not null && _skills.TryGetValue(id, out var item))
        {
            found = item;
            return true;
        }

        found = null;
        return false;
    }

    /// <summary>
    /// Skills liberadas para um personagem da classe no nível: as da classe com
    /// <see cref="SkillData.RequiredLevel"/> até o nível, na ordem do arquivo.
    /// Liberada não é conhecida: o personagem só usa a skill que aprendeu com o
    /// mestre da classe (ver <c>docs/tecnico/mestres-e-barra-de-skills.md</c>)
    /// e que, além disso, está liberada.
    /// </summary>
    public IReadOnlyList<SkillData> UnlockedSkills(string? classId, int level) =>
        Skills.Where(s => IsUnlocked(s, classId, level)).ToArray();

    /// <summary>
    /// Diz se a skill está liberada para a classe no nível (ver
    /// <see cref="UnlockedSkills"/>). Skill de monstro (sem classe) nunca é
    /// liberada, nem para classe nula.
    /// </summary>
    public static bool IsUnlocked(SkillData skill, string? classId, int level)
    {
        ArgumentNullException.ThrowIfNull(skill);
        return skill.ClassId is not null
            && string.Equals(skill.ClassId, classId, StringComparison.Ordinal)
            && skill.RequiredLevel <= level;
    }

    /// <summary>
    /// Skill inicial da classe (<see cref="ClassData.StartingSkill"/>): a que o
    /// personagem novo já nasce sabendo. <c>null</c> para classe desconhecida
    /// ou nula, classe sem skill inicial ou id que não existe nos dados.
    /// </summary>
    public SkillData? StartingSkillOf(string? classId) =>
        TryGetClass(classId, out var cls) && TryGetSkill(cls.StartingSkill, out var skill) ? skill : null;

    /// <summary>
    /// Diz se a skill é a skill inicial de alguma classe (comparação exata).
    /// </summary>
    public bool IsStartingSkill(string skillId) =>
        Classes.Any(c => string.Equals(c.StartingSkill, skillId, StringComparison.Ordinal));

    /// <summary>
    /// Ordem da barra de skills: as skills dos ids dados que existem nos
    /// dados; primeiro as que são skill inicial de alguma classe (ver
    /// <see cref="IsStartingSkill"/>), para a inicial ficar no espaço 1;
    /// depois em ordem de <see cref="SkillData.RequiredLevel"/>, com empate
    /// pela ordem do arquivo. Ids desconhecidos ou repetidos são ignorados.
    /// </summary>
    /// <param name="skillIds">Ids das skills aprendidas.</param>
    public IReadOnlyList<SkillData> InBarOrder(IEnumerable<string> skillIds)
    {
        ArgumentNullException.ThrowIfNull(skillIds);
        var wanted = new HashSet<string>(skillIds, StringComparer.Ordinal);

        // OrderBy e ThenBy são estáveis: o empate fica na ordem do arquivo.
        return Skills
            .Where(s => wanted.Contains(s.Id))
            .OrderBy(s => IsStartingSkill(s.Id) ? 0 : 1)
            .ThenBy(s => s.RequiredLevel)
            .ToArray();
    }

    /// <summary>
    /// Todas as skills da classe (aprendidas ou não), em ordem de
    /// <see cref="SkillData.RequiredLevel"/>, com empate pela ordem do
    /// arquivo; vazia para classe nula ou sem skills. Usada no livro de skills.
    /// </summary>
    public IReadOnlyList<SkillData> ClassSkills(string? classId) =>
        classId is null
            ? []
            : Skills
                .Where(s => string.Equals(s.ClassId, classId, StringComparison.Ordinal))
                .OrderBy(s => s.RequiredLevel)
                .ToArray();

    /// <summary>Classes, na ordem de <c>data/classes.json</c>.</summary>
    public IReadOnlyList<ClassData> Classes { get; }

    /// <summary>Monstros, na ordem de <c>data/monsters.json</c>.</summary>
    public IReadOnlyList<MonsterData> Monsters { get; }

    /// <summary>
    /// Curva de níveis, na ordem de <c>data/levels.json</c> (do 1 ao 30);
    /// vazia só em dados montados à mão nos testes.
    /// </summary>
    public IReadOnlyList<LevelData> Levels { get; }

    /// <summary>
    /// Experiência para ir do nível ao seguinte; 0 no teto (nível 30), para
    /// nível fora da curva e com a curva vazia.
    /// </summary>
    public int ExperienceToNext(int level) =>
        _levels.TryGetValue(level, out var item) ? item.ExperienceToNext : 0;

    /// <summary>
    /// Porcentagem da experiência do nível perdida ao morrer; 0 para nível
    /// fora da curva e com a curva vazia.
    /// </summary>
    public int DeathLossPercent(int level) =>
        _levels.TryGetValue(level, out var item) ? item.DeathLossPercent : 0;

    /// <summary>Classe pelo id, com comparação exata; <c>false</c> para id desconhecido ou nulo.</summary>
    public bool TryGetClass(string? id, [NotNullWhen(true)] out ClassData? found)
    {
        if (id is not null && _classes.TryGetValue(id, out var item))
        {
            found = item;
            return true;
        }

        found = null;
        return false;
    }

    /// <summary>
    /// Diz se o texto é o id de uma classe, com comparação exata (ordinal):
    /// <c>DK</c>, nulo ou vazio são inválidos.
    /// </summary>
    public bool IsClass(string? id) => TryGetClass(id, out _);

    /// <summary>Nome de exibição da classe; o próprio id quando a classe não existe.</summary>
    public string ClassDisplayName(string id) => TryGetClass(id, out var item) ? item.Name : id;

    /// <summary>Monstro pelo id, com comparação exata; <c>false</c> para id desconhecido ou nulo.</summary>
    public bool TryGetMonster(string? id, [NotNullWhen(true)] out MonsterData? found)
    {
        if (id is not null && _monsters.TryGetValue(id, out var item))
        {
            found = item;
            return true;
        }

        found = null;
        return false;
    }

    /// <summary>
    /// Monstro pelo nome de exibição (o que chega no <c>EntitySpawned</c>),
    /// com comparação exata (ordinal); com nomes repetidos, o primeiro na
    /// ordem do arquivo. <c>false</c> para nome desconhecido ou nulo.
    /// </summary>
    public bool TryGetMonsterByName(string? name, [NotNullWhen(true)] out MonsterData? found)
    {
        if (name is not null)
        {
            foreach (var item in Monsters)
            {
                if (string.Equals(item.Name, name, StringComparison.Ordinal))
                {
                    found = item;
                    return true;
                }
            }
        }

        found = null;
        return false;
    }
}
