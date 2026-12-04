using System.Diagnostics.CodeAnalysis;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Valdren.Shared.Appearance;
using Valdren.Shared.Combat;
using Valdren.Shared.Stats;

namespace Valdren.Shared.Data;

/// <summary>Resultado da carga: os dados, ou a lista completa de erros.</summary>
public sealed class GameDataLoadResult
{
    internal GameDataLoadResult(GameData? data, IReadOnlyList<DataError> errors)
    {
        Data = data;
        Errors = errors;
    }

    /// <summary>Os dados carregados; <c>null</c> se houve qualquer erro.</summary>
    public GameData? Data { get; }

    /// <summary>Todos os erros encontrados, na ordem dos arquivos; vazia com sucesso.</summary>
    public IReadOnlyList<DataError> Errors { get; }

    /// <summary>Se a carga deu certo (sem nenhum erro).</summary>
    [MemberNotNullWhen(true, nameof(Data))]
    public bool Success => Data is not null;
}

/// <summary>
/// Lê e valida os arquivos de <c>data/</c> (ver <c>docs/tecnico/formato-de-dados.md</c>).
/// Lê cada arquivo com <see cref="JsonDocument"/> e confere elemento por
/// elemento contra a <see cref="DataFileSpec"/> do arquivo, juntando todos os
/// erros (arquivo, id ou posição, campo) numa única carga; só monta o
/// <see cref="GameData"/> quando não há nenhum erro.
/// </summary>
public static class GameDataLoader
{
    /// <summary>Valores de <c>behavior</c> no JSON, na ordem de <see cref="MonsterBehavior"/>.</summary>
    public static IReadOnlyList<string> BehaviorNames { get; } = ["passivo", "defensivo", "agressivo"];

    /// <summary>Valores de <c>basicAttack</c> no JSON, na ordem de <see cref="AttackType"/>.</summary>
    public static IReadOnlyList<string> AttackTypeNames { get; } = ["fisico", "magico"];

    /// <summary>
    /// Especificação de <c>data/classes.json</c>: textos, o tipo do ataque
    /// básico (<c>basicAttack</c>: <c>fisico</c> ou <c>magico</c>) e os 20
    /// campos inteiros dos atributos (valor no nível 1 e ganho por nível).
    /// Mínimos: vida, mana e alcance ≥ 1, intervalo do ataque ≥ 100 ms, os
    /// demais (inclusive todos os ganhos por nível) ≥ 0. Opcional:
    /// <c>description</c> (texto curto da classe na tela de criação; não
    /// vazio se presente) e <c>startingEquipment</c>, lista de ids de <c>items.json</c> que o
    /// personagem novo já nasce vestindo; validações extras (ver
    /// <c>docs/tecnico/formato-de-dados.md</c>): cada item é
    /// <c>equipamento</c>, permite a classe e exige o nível 1; no máximo um
    /// item por espaço; nada na mão secundária com arma de duas mãos. Opcional
    /// também: <c>startingSkill</c>, id de <c>skills.json</c> da skill que o
    /// personagem novo já nasce sabendo; precisa ser da própria classe, do
    /// nível 1, de alvo <c>inimigo</c> e com ao menos um efeito <c>dano</c>.
    /// </summary>
    public static DataFileSpec ClassesSpec { get; } = new(
        "classes",
        [
            new DataFieldSpec("name", DataFieldKind.Text),
            new DataFieldSpec("role", DataFieldKind.Text),
            new DataFieldSpec("weapon", DataFieldKind.Text),
            new DataFieldSpec("basicAttack", DataFieldKind.Choice, AllowedValues: AttackTypeNames),
            new DataFieldSpec(ClassDescriptionField, DataFieldKind.Text, Required: false),
            new DataFieldSpec(
                StartingEquipmentField, DataFieldKind.ReferenceList, Required: false, ReferencedCollection: "items"),
            new DataFieldSpec(
                StartingSkillField, DataFieldKind.Reference, Required: false, ReferencedCollection: "skills"),
            .. StatField("maxHp", 1),
            .. StatField("maxMp", 1),
            .. StatField("physicalAttack", 0),
            .. StatField("magicAttack", 0),
            .. StatField("physicalDefense", 0),
            .. StatField("magicDefense", 0),
            .. StatField("attackIntervalMs", 100),
            .. StatField("attackRangeTiles", 1),
            .. StatField("hpRegenTenths", 0),
            .. StatField("mpRegenTenths", 0),
        ]);

    /// <summary>
    /// Especificação de <c>data/monsters.json</c>: textos, faixa de nível,
    /// comportamento, o tipo do ataque básico e os números de combate,
    /// movimento, percepção, reaparecimento e experiência, todos obrigatórios.
    /// Mínimos: <c>minLevel</c> ≥ 1, <c>maxLevel</c> ≥ <c>minLevel</c>,
    /// <c>maxHp</c> ≥ 1, ataques, defesas e ganhos por nível ≥ 0,
    /// <c>attackIntervalMs</c> ≥ 100, <c>attackRangeTiles</c> ≥ 1,
    /// <c>stepDurationMs</c> ≥ 50, <c>perceptionRadiusTiles</c> ≥ 0,
    /// <c>chaseRadiusTiles</c> ≥ 1 e ≥ <c>perceptionRadiusTiles</c>,
    /// <c>respawnMs</c> ≥ 1000, <c>experience</c> e <c>experiencePerLevel</c> ≥ 0.
    /// Opcionais: <c>boss</c> (booleano; ausente é <c>false</c>), que marca o
    /// chefe dos objetivos <c>chefe</c> das missões; <c>skills</c>, lista de
    /// ids de <c>skills.json</c> que a IA usa, cada uma sem <c>classId</c>
    /// (skill de monstro; monstro que não é chefe só lista skill de alvo
    /// <c>inimigo</c>); <c>minGroupSize</c> e <c>maxGroupSize</c>, o
    /// tamanho de grupo (os dois ou nenhum; <c>minGroupSize</c> ≥ 2,
    /// <c>maxGroupSize</c> ≥ <c>minGroupSize</c>), conferido contra a
    /// <c>quantidade</c> dos pontos na montagem da zona; <c>phases</c>, as
    /// fases do chefe (só com <c>boss: true</c>; ver <c>docs/tecnico/chefes.md</c>);
    /// <c>drops</c>, a tabela de loot (cada item com <c>itemId</c> de
    /// <c>items.json</c> sem repetir, <c>chancePercent</c> de 1 a 100 e
    /// <c>quantity</c> de 1 ao <c>maxStack</c> do item; ver <c>docs/tecnico/monstros.md</c>);
    /// <c>appearance</c>, o desenho do monstro no cliente, numa de duas
    /// formas: em camadas (<c>body</c> e <c>head</c> do catálogo LPC,
    /// <c>pieces</c> opcional na ordem do arquivo e <c>attack</c>) ou
    /// criatura (<c>creature</c> do catálogo de criaturas, <c>modulate</c> e
    /// <c>grayscale</c> opcionais); ver <c>docs/tecnico/formato-de-dados.md</c>.
    /// </summary>
    public static DataFileSpec MonstersSpec { get; } = new(
        "monsters",
        [
            new DataFieldSpec("name", DataFieldKind.Text),
            new DataFieldSpec("minLevel", DataFieldKind.Integer, MinValue: 1),
            new DataFieldSpec("maxLevel", DataFieldKind.Integer, AtLeastField: "minLevel"),
            new DataFieldSpec("behavior", DataFieldKind.Choice, AllowedValues: BehaviorNames),
            new DataFieldSpec("basicAttack", DataFieldKind.Choice, AllowedValues: AttackTypeNames),
            .. StatField("maxHp", 1),
            .. StatField("physicalAttack", 0),
            .. StatField("magicAttack", 0),
            .. StatField("physicalDefense", 0),
            .. StatField("magicDefense", 0),
            new DataFieldSpec("attackIntervalMs", DataFieldKind.Integer, MinValue: 100),
            new DataFieldSpec("attackRangeTiles", DataFieldKind.Integer, MinValue: 1),
            new DataFieldSpec("stepDurationMs", DataFieldKind.Integer, MinValue: 50),
            new DataFieldSpec("perceptionRadiusTiles", DataFieldKind.Integer, MinValue: 0),
            new DataFieldSpec(
                "chaseRadiusTiles", DataFieldKind.Integer, MinValue: 1, AtLeastField: "perceptionRadiusTiles"),
            new DataFieldSpec("respawnMs", DataFieldKind.Integer, MinValue: 1000),
            new DataFieldSpec("experience", DataFieldKind.Integer, MinValue: 0),
            new DataFieldSpec("experiencePerLevel", DataFieldKind.Integer, MinValue: 0),
            new DataFieldSpec(BossField, DataFieldKind.Boolean, Required: false),
            new DataFieldSpec(
                MonsterSkillsField, DataFieldKind.ReferenceList, Required: false, ReferencedCollection: "skills"),
            new DataFieldSpec(MinGroupSizeField, DataFieldKind.Integer, Required: false, MinValue: MinGroupSize),
            new DataFieldSpec(
                MaxGroupSizeField, DataFieldKind.Integer, Required: false, MinValue: MinGroupSize, AtLeastField: MinGroupSizeField),
            new DataFieldSpec(PhasesField, DataFieldKind.ObjectList, Required: false),
            new DataFieldSpec(MonsterDropsField, DataFieldKind.ObjectList, Required: false),
            new DataFieldSpec(MonsterAppearanceField, DataFieldKind.Object, Required: false),
        ]);

    private const string BossField = "boss";
    private const string MonsterAppearanceField = "appearance";
    private const string MonsterBodyField = "body";
    private const string MonsterHeadField = "head";
    private const string MonsterPiecesField = "pieces";
    private const string MonsterAttackField = "attack";
    private const string MonsterCreatureField = "creature";
    private const string MonsterModulateField = "modulate";
    private const string MonsterGrayscaleField = "grayscale";

    /// <summary>Valores de <c>appearance.attack</c> dos monstros, na ordem de <see cref="MonsterAttackAnimations"/>.</summary>
    public static IReadOnlyList<string> MonsterAttackNames { get; } = ["slash", "thrust", "shoot", "spellcast"];

    private static readonly CharacterAnimation[] MonsterAttackAnimations =
        [CharacterAnimation.Slash, CharacterAnimation.Thrust, CharacterAnimation.Shoot, CharacterAnimation.Spellcast];

    private static readonly string[] MonsterLayeredFields =
        [MonsterBodyField, MonsterHeadField, MonsterPiecesField, MonsterAttackField];

    private static readonly string[] MonsterCreatureFields =
        [MonsterCreatureField, MonsterModulateField, MonsterGrayscaleField];
    private const string MonsterDropsField = "drops";

    private static readonly DataFieldSpec MonsterDropItemId = new("itemId", DataFieldKind.Text);
    private static readonly DataFieldSpec MonsterDropChance = new("chancePercent", DataFieldKind.Integer, MinValue: 1);
    private static readonly DataFieldSpec MonsterDropQuantity = new("quantity", DataFieldKind.Integer, MinValue: 1);

    private static readonly DataFieldSpec[] MonsterDropFields = [MonsterDropItemId, MonsterDropChance, MonsterDropQuantity];
    private const string MonsterSkillsField = "skills";
    private const string MinGroupSizeField = "minGroupSize";
    private const string MaxGroupSizeField = "maxGroupSize";
    private const string PhasesField = "phases";

    private static readonly DataFieldSpec PhaseHpPercent = new("hpPercent", DataFieldKind.Integer, MinValue: MinPhaseHpPercent);
    private static readonly DataFieldSpec PhaseSummonMonsterId = new("summonMonsterId", DataFieldKind.Text, Required: false);
    private static readonly DataFieldSpec PhaseSummonCount = new(
        "summonCount", DataFieldKind.Integer, Required: false, MinValue: MinPhaseSummonCount);
    private static readonly DataFieldSpec PhaseSummonLevel = new(
        "summonLevel", DataFieldKind.Integer, Required: false, MinValue: StatCalculator.MinLevel);
    private static readonly DataFieldSpec PhaseSelfSkillId = new("selfSkillId", DataFieldKind.Text, Required: false);

    private static readonly DataFieldSpec[] PhaseFields =
        [PhaseHpPercent, PhaseSummonMonsterId, PhaseSummonCount, PhaseSummonLevel, PhaseSelfSkillId];

    /// <summary>Menor <c>hpPercent</c> aceito numa fase de chefe.</summary>
    public const int MinPhaseHpPercent = 1;

    /// <summary>Maior <c>hpPercent</c> aceito numa fase de chefe.</summary>
    public const int MaxPhaseHpPercent = 99;

    /// <summary>Menor <c>summonCount</c> aceito numa fase de chefe.</summary>
    public const int MinPhaseSummonCount = 1;

    /// <summary>Maior <c>summonCount</c> aceito numa fase de chefe (PROVISÓRIO).</summary>
    public const int MaxPhaseSummonCount = 4;

    /// <summary>Menor tamanho de grupo aceito em <c>minGroupSize</c> (um grupo tem pelo menos 2).</summary>
    public const int MinGroupSize = 2;

    /// <summary>
    /// Especificação de <c>data/levels.json</c>: a curva de experiência, um
    /// elemento por nível. Mínimos: <c>level</c> ≥ 1, <c>experienceToNext</c>
    /// e <c>deathLossPercent</c> ≥ 0. Validações extras da curva inteira (ver
    /// <c>docs/tecnico/formato-de-dados.md</c>): níveis exatamente de 1 a
    /// <see cref="StatCalculator.MaxLevel"/>, em ordem, sem faltar nem
    /// repetir; <c>id</c> igual a <c>nivel-&lt;level&gt;</c>;
    /// <c>experienceToNext</c> ≥ 1 antes do último nível e 0 nele;
    /// <c>deathLossPercent</c> ≤ 100.
    /// </summary>
    public static DataFileSpec LevelsSpec { get; } = new(
        "levels",
        [
            new DataFieldSpec("level", DataFieldKind.Integer, MinValue: 1),
            new DataFieldSpec("experienceToNext", DataFieldKind.Integer, MinValue: 0),
            new DataFieldSpec("deathLossPercent", DataFieldKind.Integer, MinValue: 0),
        ]);

    /// <summary>Valores de <c>targetType</c> no JSON, na ordem de <see cref="SkillTargetType"/>.</summary>
    public static IReadOnlyList<string> TargetTypeNames { get; } = ["proprio", "aliado", "inimigo", "area_no_chao"];

    /// <summary>Valores de <c>type</c> dos efeitos no JSON, na ordem de <see cref="SkillEffectType"/>.</summary>
    public static IReadOnlyList<string> EffectTypeNames { get; } = ["dano", "cura", "buff", "debuff"];

    /// <summary>Valores de <c>stat</c> dos efeitos no JSON, na ordem de <see cref="ModifiedStat"/>.</summary>
    public static IReadOnlyList<string> ModifiedStatNames { get; } =
    [
        "maxHp",
        "maxMp",
        "physicalAttack",
        "magicAttack",
        "physicalDefense",
        "magicDefense",
        "attackIntervalMs",
        "attackRangeTiles",
        "hpRegenTenths",
        "mpRegenTenths",
        "stepDurationMs",
    ];

    /// <summary>Valores de <c>mode</c> dos efeitos no JSON, na ordem de <see cref="StatModifierMode"/>.</summary>
    public static IReadOnlyList<string> ModifierModeNames { get; } = ["valor", "porcentagem"];

    /// <summary>
    /// Especificação de <c>data/skills.json</c>: textos, a classe opcional
    /// (<c>classId</c>, id de <c>classes.json</c>; ausente é skill de
    /// monstro), nível exigido, custo de mana, recarga, alcance, tipo de alvo,
    /// raio da área e a lista de efeitos. Mínimos: <c>requiredLevel</c> ≥ 1,
    /// os demais inteiros ≥ 0. Validações extras (ver
    /// <c>docs/tecnico/formato-de-dados.md</c>): <c>requiredLevel</c> ≤
    /// <see cref="StatCalculator.MaxLevel"/>; alcance 0 em <c>proprio</c> e ≥ 1
    /// nos outros; raio ≥ 1 em <c>area_no_chao</c> e 0 nos outros; cada efeito
    /// conferido pelo tipo e pela compatibilidade com o alvo; skill sem
    /// <c>classId</c> só com os alvos <c>inimigo</c>, <c>area_no_chao</c> e
    /// <c>proprio</c> e <c>manaCost</c> 0.
    /// </summary>
    public static DataFileSpec SkillsSpec { get; } = new(
        "skills",
        [
            new DataFieldSpec("name", DataFieldKind.Text),
            new DataFieldSpec("description", DataFieldKind.Text),
            new DataFieldSpec(SkillClassField, DataFieldKind.Reference, Required: false, ReferencedCollection: "classes"),
            new DataFieldSpec("requiredLevel", DataFieldKind.Integer, MinValue: StatCalculator.MinLevel),
            new DataFieldSpec("manaCost", DataFieldKind.Integer, MinValue: 0),
            new DataFieldSpec("cooldownMs", DataFieldKind.Integer, MinValue: 0),
            new DataFieldSpec("rangeTiles", DataFieldKind.Integer, MinValue: 0),
            new DataFieldSpec("targetType", DataFieldKind.Choice, AllowedValues: TargetTypeNames),
            new DataFieldSpec("areaRadiusTiles", DataFieldKind.Integer, MinValue: 0),
            new DataFieldSpec("effects", DataFieldKind.ObjectList),
        ]);

    private const string SkillClassField = "classId";

    /// <summary>Valores de <c>type</c> dos itens no JSON, na ordem de <see cref="ItemType"/>.</summary>
    public static IReadOnlyList<string> ItemTypeNames { get; } = ["equipamento", "missao", "consumivel", "moeda"];

    /// <summary>Valores de <c>slot</c> dos itens no JSON, na ordem de <see cref="EquipmentSlot"/>.</summary>
    public static IReadOnlyList<string> EquipmentSlotNames { get; } =
        ["mao_principal", "mao_secundaria", "elmo", "torso", "perna", "luva", "bota", "capa"];

    /// <summary>
    /// Chaves aceitas em <c>bonuses</c> dos itens, na ordem dos parâmetros de
    /// <see cref="ItemBonuses"/>. PROVISÓRIO: só os atributos de combate que
    /// equipamento costuma dar (ver <c>docs/design/2026-12-02-valores-provisorios-itens.md</c>).
    /// </summary>
    public static IReadOnlyList<string> ItemBonusStatNames { get; } =
        ["maxHp", "maxMp", "physicalAttack", "magicAttack", "physicalDefense", "magicDefense"];

    /// <summary>
    /// Especificação de <c>data/items.json</c>: nome, tipo, se empilha, pilha
    /// máxima e, só em <c>equipamento</c> (obrigatórios nele), espaço, classes
    /// permitidas, nível exigido, duas mãos e bônus. Mínimos: <c>maxStack</c>
    /// e <c>requiredLevel</c> ≥ 1. Validações extras (ver
    /// <c>docs/tecnico/formato-de-dados.md</c>): campos de equipamento só em
    /// <c>equipamento</c> e obrigatórios nele; equipamento não empilha;
    /// <c>maxStack</c> 1 sem pilha e ≥ 2 com pilha; duas mãos só na mão
    /// principal; <c>requiredLevel</c> ≤ <see cref="StatCalculator.MaxLevel"/>;
    /// bônus só com as chaves de <see cref="ItemBonusStatNames"/>, inteiros e
    /// diferentes de 0. Opcional, só em <c>equipamento</c>: <c>visual</c>, a
    /// peça do boneco (<c>piece</c>, do catálogo <see cref="LpcPieces"/> e do
    /// tipo do espaço) e a cor (<c>modulate</c>, <c>#RRGGBB</c>, opcional).
    /// Só em <c>consumivel</c> (obrigatórios nele): <c>restoreHp</c> e
    /// <c>restoreMp</c> (≥ 0, soma ≥ 1) e <c>cooldownMs</c> (≥ 0).
    /// </summary>
    public static DataFileSpec ItemsSpec { get; } = new(
        "items",
        [
            new DataFieldSpec("name", DataFieldKind.Text),
            new DataFieldSpec("type", DataFieldKind.Choice, AllowedValues: ItemTypeNames),
            new DataFieldSpec("stackable", DataFieldKind.Boolean),
            new DataFieldSpec("maxStack", DataFieldKind.Integer, MinValue: 1),
            new DataFieldSpec("slot", DataFieldKind.Choice, Required: false, AllowedValues: EquipmentSlotNames),
            new DataFieldSpec(
                "allowedClasses", DataFieldKind.ReferenceList, Required: false, ReferencedCollection: "classes"),
            new DataFieldSpec("requiredLevel", DataFieldKind.Integer, Required: false, MinValue: StatCalculator.MinLevel),
            new DataFieldSpec("twoHanded", DataFieldKind.Boolean, Required: false),
            new DataFieldSpec("bonuses", DataFieldKind.Object, Required: false),
            new DataFieldSpec(VisualField, DataFieldKind.Object, Required: false),
            new DataFieldSpec(RestoreHpField, DataFieldKind.Integer, Required: false, MinValue: 0),
            new DataFieldSpec(RestoreMpField, DataFieldKind.Integer, Required: false, MinValue: 0),
            new DataFieldSpec(CooldownMsField, DataFieldKind.Integer, Required: false, MinValue: 0),
        ]);

    private const string RestoreHpField = "restoreHp";
    private const string RestoreMpField = "restoreMp";
    private const string CooldownMsField = "cooldownMs";

    /// <summary>
    /// Especificação de <c>data/dialogs.json</c>: um elemento por nó, com o
    /// texto do NPC e a lista de escolhas. Validações extras de cada escolha
    /// (ver <c>docs/tecnico/formato-de-dados.md</c>): <c>text</c> obrigatório;
    /// exatamente um de <c>next</c> (id de outro nó) ou <c>action</c> (id de
    /// <see cref="DialogActionIds.All"/>); opcionais <c>minLevel</c> (1 a
    /// <see cref="StatCalculator.MaxLevel"/>) e <c>classId</c> (id de
    /// <c>classes.json</c>); <c>skillId</c> (id de <c>skills.json</c>)
    /// obrigatório com a ação <c>ensinar-skill</c> e proibido nas outras
    /// escolhas; <c>questId</c> (id de <c>quests.json</c>, conferido depois
    /// da carga das missões) obrigatório com as ações <c>aceitar_missao</c> e
    /// <c>entregar_missao</c> e proibido nas outras; nenhum outro campo. Cada
    /// nó precisa de pelo menos uma escolha sem condição (escolha com
    /// <c>questId</c> conta como condicional).
    /// </summary>
    public static DataFileSpec DialogsSpec { get; } = new(
        "dialogs",
        [
            new DataFieldSpec("text", DataFieldKind.Text),
            new DataFieldSpec(ChoicesField, DataFieldKind.ObjectList),
        ]);

    /// <summary>Valores de <c>kind</c> dos NPCs no JSON, na ordem de <see cref="NpcKind"/>.</summary>
    public static IReadOnlyList<string> NpcKindNames { get; } = ["pessoa", "quadro"];

    /// <summary>
    /// Especificação de <c>data/npcs.json</c>: nome de exibição, o nó
    /// inicial do diálogo (<c>dialog</c>, id de <c>dialogs.json</c>) e o
    /// tipo opcional (<c>kind</c>: <c>pessoa</c> ou <c>quadro</c>; ausente é
    /// <c>pessoa</c>) e a aparência opcional do boneco (<c>appearance</c>, só
    /// em <c>pessoa</c>: o look com ids de <c>appearance.json</c> e as peças
    /// LPC do catálogo, uma por tipo; ver <c>docs/tecnico/formato-de-dados.md</c>).
    /// </summary>
    public static DataFileSpec NpcsSpec { get; } = new(
        "npcs",
        [
            new DataFieldSpec("name", DataFieldKind.Text),
            new DataFieldSpec("dialog", DataFieldKind.Reference, ReferencedCollection: "dialogs"),
            new DataFieldSpec(NpcKindField, DataFieldKind.Choice, Required: false, AllowedValues: NpcKindNames),
            new DataFieldSpec(NpcAppearanceField, DataFieldKind.Object, Required: false),
        ]);

    private const string NpcKindField = "kind";
    private const string NpcAppearanceField = "appearance";
    private const string NpcPiecesField = "pieces";

    /// <summary>Chaves do look em <c>appearance</c> dos NPCs, na ordem de <see cref="CharacterLooks.Options"/>.</summary>
    private static readonly string[] NpcLookFields = ["gender", "skinTone", "hairstyle", "hairColor"];

    /// <summary>Valores de <c>category</c> das missões no JSON, na ordem de <see cref="QuestCategory"/>.</summary>
    public static IReadOnlyList<string> QuestCategoryNames { get; } = ["principal", "secundaria", "repetivel"];

    /// <summary>Valores de <c>type</c> dos objetivos no JSON, na ordem de <see cref="QuestObjectiveType"/>.</summary>
    public static IReadOnlyList<string> QuestObjectiveTypeNames { get; } = ["falar", "derrotar", "coletar", "ir_ate", "chefe"];

    /// <summary>
    /// Especificação de <c>data/quests.json</c>: nome, categoria, os três
    /// textos (oferta, andamento e conclusão), quem dá e quem recebe (ids de
    /// <c>npcs.json</c>), nível mínimo, pré-requisitos opcionais (ids de
    /// <c>quests.json</c>) e a lista de objetivos. Validações extras (ver
    /// <c>docs/tecnico/formato-de-dados.md</c>): <c>minLevel</c> até
    /// <see cref="StatCalculator.MaxLevel"/>; pré-requisito sem a própria
    /// missão e sem ciclo; cada objetivo conferido pelo tipo; o mesmo item de
    /// <c>coletar</c> em uma só missão; a recompensa opcional (<c>rewards</c>)
    /// com <c>experience</c> (0 ou mais) e <c>items</c> (item existente, fora
    /// do tipo <c>missao</c>, sem repetir, quantidade 1 ou mais, <c>classId</c>
    /// opcional de uma classe que pode usar o item); missão
    /// dada por um NPC <c>quadro</c> só pode ser <c>repetivel</c>.
    /// </summary>
    public static DataFileSpec QuestsSpec { get; } = new(
        "quests",
        [
            new DataFieldSpec("name", DataFieldKind.Text),
            new DataFieldSpec("category", DataFieldKind.Choice, AllowedValues: QuestCategoryNames),
            new DataFieldSpec("offerText", DataFieldKind.Text),
            new DataFieldSpec("progressText", DataFieldKind.Text),
            new DataFieldSpec("completionText", DataFieldKind.Text),
            new DataFieldSpec("giverNpcId", DataFieldKind.Reference, ReferencedCollection: "npcs"),
            new DataFieldSpec("receiverNpcId", DataFieldKind.Reference, ReferencedCollection: "npcs"),
            new DataFieldSpec("minLevel", DataFieldKind.Integer, MinValue: StatCalculator.MinLevel),
            new DataFieldSpec(
                RequiredQuestsField, DataFieldKind.ReferenceList, Required: false, ReferencedCollection: "quests"),
            new DataFieldSpec(ObjectivesField, DataFieldKind.ObjectList),
            new DataFieldSpec(RewardsField, DataFieldKind.Object, Required: false),
        ]);

    /// <summary>
    /// Valores de <c>option</c> da aparência no JSON, na ordem de <see cref="AppearanceOption"/>.
    /// </summary>
    public static IReadOnlyList<string> AppearanceOptionNames { get; } = ["genero", "pele", "penteado", "cor-do-cabelo"];

    /// <summary>
    /// Especificação de <c>data/appearance.json</c>: um elemento por valor de
    /// aparência escolhível na criação, com a opção (<c>option</c>: um de
    /// <see cref="AppearanceOptionNames"/>), o texto exibido (<c>name</c>) e
    /// o nome da pasta LPC (<c>lpc</c>). Validações extras (ver
    /// <c>docs/tecnico/formato-de-dados.md</c>): <c>lpc</c> só com minúsculas,
    /// algarismos e <c>_</c> simples entre as partes; <c>lpc</c> sem repetir
    /// dentro da mesma opção; cada opção com pelo menos um elemento.
    /// </summary>
    public static DataFileSpec AppearanceSpec { get; } = new(
        "appearance",
        [
            new DataFieldSpec(AppearanceOptionField, DataFieldKind.Choice, AllowedValues: AppearanceOptionNames),
            new DataFieldSpec("name", DataFieldKind.Text),
            new DataFieldSpec(AppearanceLpcField, DataFieldKind.Text),
        ]);

    private const string AppearanceOptionField = "option";
    private const string AppearanceLpcField = "lpc";

    private static readonly Regex LpcPattern = new(
        "^[a-z0-9]+(_[a-z0-9]+)*\\z", RegexOptions.CultureInvariant);

    /// <summary>Os arquivos do jogo, na ordem de carga.</summary>
    public static IReadOnlyList<DataFileSpec> DefaultSpecs { get; } =
        [ClassesSpec, MonstersSpec, LevelsSpec, SkillsSpec, ItemsSpec, DialogsSpec, NpcsSpec, QuestsSpec, AppearanceSpec];

    /// <summary>Menor porcentagem aceita num modificador em <c>porcentagem</c> (PROVISÓRIO).</summary>
    public const int MinModifierPercent = -100;

    /// <summary>Menor duração de um <c>buff</c> ou <c>debuff</c>, em milissegundos (PROVISÓRIO).</summary>
    public const int MinEffectDurationMs = 100;

    /// <summary>Maior porcentagem de perda na morte aceita em <c>data/levels.json</c>.</summary>
    private const int MaxDeathLossPercent = 100;

    private const string IdField = "id";
    private const string ProvisionalField = "provisorio";

    private static readonly Regex IdPattern = new(
        "^[a-z0-9]+(-[a-z0-9]+)*\\z", RegexOptions.CultureInvariant);

    /// <summary>
    /// Diz se o texto segue a convenção de id: minúsculas sem acento,
    /// algarismos e hífen simples entre as partes, sem hífen no começo ou no fim.
    /// </summary>
    public static bool IsValidId(string? id) => id is not null && IdPattern.IsMatch(id);

    /// <summary>Carga dos arquivos do jogo (<see cref="DefaultSpecs"/>) a partir do conteúdo.</summary>
    /// <param name="files">Nome do arquivo (por exemplo <c>classes.json</c>) → texto JSON.</param>
    public static GameDataLoadResult Load(IReadOnlyDictionary<string, string> files) =>
        Load(files, DefaultSpecs);

    /// <summary>
    /// Carga a partir do conteúdo, com as especificações dadas. As coleções
    /// <c>classes</c>, <c>monsters</c>, <c>levels</c>, <c>skills</c>, <c>items</c>, <c>dialogs</c>,
    /// <c>npcs</c>, <c>quests</c> e <c>appearance</c>, quando presentes, viram o <see cref="GameData"/> e precisam dos campos de
    /// <see cref="ClassesSpec"/>, <see cref="MonstersSpec"/>, <see cref="LevelsSpec"/>,
    /// <see cref="SkillsSpec"/>, <see cref="ItemsSpec"/>, <see cref="DialogsSpec"/>,
    /// <see cref="NpcsSpec"/>, <see cref="QuestsSpec"/> e <see cref="AppearanceSpec"/>; as demais só são validadas.
    /// </summary>
    /// <param name="files">Nome do arquivo → texto JSON. Arquivos fora das especificações são ignorados.</param>
    /// <param name="specs">Arquivos esperados.</param>
    /// <exception cref="ArgumentException">Especificações incoerentes (coleção repetida, referência a coleção que não está na lista, escolha sem valores).</exception>
    public static GameDataLoadResult Load(IReadOnlyDictionary<string, string> files, IReadOnlyList<DataFileSpec> specs) =>
        LoadCore(files, specs, new Dictionary<string, DataError>(StringComparer.Ordinal));

    /// <summary>Carga dos arquivos de uma pasta (por exemplo <c>data/</c> ao lado do executável).</summary>
    /// <param name="dataDir">Pasta dos arquivos.</param>
    /// <param name="specs">Arquivos esperados; padrão <see cref="DefaultSpecs"/>.</param>
    public static GameDataLoadResult LoadDirectory(string dataDir, IReadOnlyList<DataFileSpec>? specs = null)
    {
        ArgumentNullException.ThrowIfNull(dataDir);
        specs ??= DefaultSpecs;

        var files = new Dictionary<string, string>(StringComparer.Ordinal);
        var readErrors = new Dictionary<string, DataError>(StringComparer.Ordinal);
        foreach (var spec in specs)
        {
            var path = Path.Combine(dataDir, spec.FileName);
            if (!File.Exists(path))
            {
                continue;
            }

            try
            {
                files[spec.FileName] = File.ReadAllText(path, Encoding.UTF8);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                readErrors[spec.FileName] = new DataError(
                    spec.FileName, null, null, $"não foi possível ler o arquivo: {ex.Message}");
            }
        }

        return LoadCore(files, specs, readErrors);
    }

    private static GameDataLoadResult LoadCore(
        IReadOnlyDictionary<string, string> files,
        IReadOnlyList<DataFileSpec> specs,
        IReadOnlyDictionary<string, DataError> readErrors)
    {
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(specs);
        CheckSpecs(specs);

        var errors = new List<DataError>();
        var collections = new Dictionary<string, List<ParsedItem>>(StringComparer.Ordinal);
        var references = new List<PendingReference>();

        foreach (var spec in specs)
        {
            if (readErrors.TryGetValue(spec.FileName, out var readError))
            {
                errors.Add(readError);
                continue;
            }

            if (!files.TryGetValue(spec.FileName, out var text))
            {
                errors.Add(new DataError(spec.FileName, null, null, "arquivo ausente"));
                continue;
            }

            JsonDocument document;
            try
            {
                document = JsonDocument.Parse(text);
            }
            catch (JsonException ex)
            {
                errors.Add(new DataError(
                    spec.FileName,
                    null,
                    null,
                    $"JSON malformado (linha {(ex.LineNumber ?? 0) + 1}, coluna {(ex.BytePositionInLine ?? 0) + 1})"));
                continue;
            }

            using (document)
            {
                var items = ValidateFile(spec, document.RootElement, errors, references);
                if (items is not null)
                {
                    collections[spec.Collection] = items;
                }
            }
        }

        foreach (var reference in references)
        {
            // Coleção alvo sem arquivo válido: o erro dela já foi registrado.
            if (!collections.TryGetValue(reference.TargetCollection, out var targets))
            {
                continue;
            }

            if (!targets.Exists(t => string.Equals(t.Id, reference.Value, StringComparison.Ordinal)))
            {
                errors.Add(new DataError(
                    reference.File,
                    reference.Item,
                    reference.Field,
                    $"id '{reference.Value}' não existe em {reference.TargetCollection}.json"));
            }
        }

        // A curva só é conferida inteira quando os elementos passaram pela especificação.
        if (collections.TryGetValue(LevelsSpec.Collection, out var levelItems)
            && !errors.Exists(e => e.File == LevelsSpec.FileName))
        {
            ValidateLevelCurve(levelItems, errors);
        }

        if (collections.TryGetValue(SkillsSpec.Collection, out var skillItems))
        {
            ValidateSkills(skillItems, errors);

            if (collections.TryGetValue(ClassesSpec.Collection, out var startingSkillClasses))
            {
                ValidateStartingSkill(startingSkillClasses, skillItems, errors);
            }
        }

        if (collections.TryGetValue(MonstersSpec.Collection, out var groupMonsters))
        {
            // O item dos drops só é conferido contra items.json quando a coleção existe;
            // sem ela, o erro dela já foi registrado.
            ValidateMonsterDrops(
                groupMonsters,
                collections.TryGetValue(ItemsSpec.Collection, out var dropItems) ? dropItems : null,
                errors);
            ValidateMonsterGroupSize(groupMonsters, errors);
            ValidateMonsterPhases(groupMonsters, skillItems, errors);
            ValidateMonsterAppearance(groupMonsters, errors);

            // As skills dos monstros só são conferidas quando monsters.json e
            // skills.json não tiveram outros erros (as referências já valeram).
            if (skillItems is not null
                && !errors.Exists(e => e.File == MonstersSpec.FileName || e.File == SkillsSpec.FileName))
            {
                ValidateMonsterSkills(groupMonsters, skillItems, errors);
            }
        }

        if (collections.TryGetValue(ItemsSpec.Collection, out var itemItems))
        {
            ValidateItems(itemItems, errors);

            if (collections.TryGetValue(ClassesSpec.Collection, out var startingClasses))
            {
                ValidateStartingEquipment(startingClasses, itemItems, errors);
            }
        }

        if (collections.TryGetValue(DialogsSpec.Collection, out var dialogItems))
        {
            ValidateDialogs(
                dialogItems,
                collections.TryGetValue(ClassesSpec.Collection, out var dialogClasses) ? dialogClasses : null,
                collections.TryGetValue(SkillsSpec.Collection, out var dialogSkills) ? dialogSkills : null,
                errors);
        }

        if (collections.TryGetValue(QuestsSpec.Collection, out var questItems))
        {
            ValidateQuests(
                questItems,
                collections.TryGetValue(NpcsSpec.Collection, out var questNpcs) ? questNpcs : null,
                collections.TryGetValue(MonstersSpec.Collection, out var questMonsters) ? questMonsters : null,
                collections.TryGetValue(ItemsSpec.Collection, out var questItemList) ? questItemList : null,
                collections.TryGetValue(ClassesSpec.Collection, out var questClasses) ? questClasses : null,
                errors);

            // O questId das escolhas só é conferido quando os dois arquivos não
            // tiveram outros erros: dialogs.json vem antes de quests.json na carga.
            if (dialogItems is not null
                && !errors.Exists(e => e.File == DialogsSpec.FileName || e.File == QuestsSpec.FileName))
            {
                ValidateDialogQuests(dialogItems, questItems, errors);
            }
        }

        if (collections.TryGetValue(AppearanceSpec.Collection, out var appearanceItems))
        {
            ValidateAppearance(appearanceItems, errors);
        }

        if (collections.TryGetValue(NpcsSpec.Collection, out var appearanceNpcs))
        {
            // O look só é conferido contra appearance.json quando a coleção
            // carregou sem erros; com erros nela (ou sem o arquivo), o erro
            // dela já basta. Sem a coleção e sem erro dela (arquivo fora das
            // especificações), a aparência é recusada.
            var appearanceFailed = errors.Exists(e => e.File == AppearanceSpec.FileName);
            var appearanceMissing = appearanceItems is null && !appearanceFailed;
            ValidateNpcAppearance(
                appearanceNpcs, appearanceMissing, appearanceFailed ? null : appearanceItems, errors);
        }

        if (errors.Count > 0)
        {
            return new GameDataLoadResult(null, errors);
        }

        var classes = collections.TryGetValue(ClassesSpec.Collection, out var classItems)
            ? classItems.Select(i => new ClassData(
                i.Id,
                i.Text("name"),
                i.Text("role"),
                i.Text("weapon"),
                ReadStats(i, string.Empty),
                ReadStats(i, PerLevelSuffix),
                (AttackType)IndexOf(AttackTypeNames, i.Text("basicAttack")),
                i.Values.TryGetValue(StartingEquipmentField, out var starting)
                    ? starting.EnumerateArray().Select(e => e.GetString()!).ToArray()
                    : null,
                i.Values.ContainsKey(ClassDescriptionField) ? i.Text(ClassDescriptionField) : null,
                i.Values.ContainsKey(StartingSkillField) ? i.Text(StartingSkillField) : null))
            : [];
        var monsters = collections.TryGetValue(MonstersSpec.Collection, out var monsterItems)
            ? monsterItems.Select(ReadMonster)
            : [];

        var levels = collections.TryGetValue(LevelsSpec.Collection, out var levelList)
            ? levelList.Select(i => new LevelData(
                i.Id, i.Integer("level"), i.Integer("experienceToNext"), i.Integer("deathLossPercent")))
            : [];

        var skills = collections.TryGetValue(SkillsSpec.Collection, out var skillList)
            ? skillList.Select(ReadSkill)
            : [];

        var gameItems = collections.TryGetValue(ItemsSpec.Collection, out var itemList)
            ? itemList.Select(ReadItem)
            : [];

        var dialogs = collections.TryGetValue(DialogsSpec.Collection, out var dialogList)
            ? dialogList.Select(ReadDialog)
            : [];

        var npcs = collections.TryGetValue(NpcsSpec.Collection, out var npcList)
            ? npcList.Select(i => new NpcData(
                i.Id, i.Text("name"), i.Text("dialog"), ReadNpcKind(i), ReadNpcAppearance(i)))
            : [];

        var quests = collections.TryGetValue(QuestsSpec.Collection, out var questList)
            ? questList.Select(ReadQuest)
            : [];

        var appearance = collections.TryGetValue(AppearanceSpec.Collection, out var appearanceList)
            ? appearanceList.Select(i => new AppearanceOptionData(
                i.Id,
                (AppearanceOption)IndexOf(AppearanceOptionNames, i.Text(AppearanceOptionField)),
                i.Text("name"),
                i.Text(AppearanceLpcField)))
            : [];

        return new GameDataLoadResult(
            new GameData(classes, monsters, levels, skills, gameItems, dialogs, npcs, quests, appearance), []);
    }

    /// <summary>
    /// Validações da aparência depois da especificação: <c>lpc</c> no formato
    /// de pasta LPC (impede barra, ponto e <c>..</c>), <c>lpc</c> sem repetir
    /// dentro da mesma opção e cada opção com pelo menos um elemento. Só usa
    /// os campos que já passaram pela especificação.
    /// </summary>
    private static void ValidateAppearance(List<ParsedItem> items, List<DataError> errors)
    {
        var file = AppearanceSpec.FileName;
        var optionField = AppearanceSpec.Fields[0];
        var lpcField = AppearanceSpec.Fields[2];
        var present = new HashSet<int>();
        var lpcByOption = new Dictionary<(int Option, string Lpc), string>();
        foreach (var item in items)
        {
            var hasOption = item.Values.TryGetValue(AppearanceOptionField, out var optionValue)
                && ValidateValue(optionField, optionValue, out _) is null;
            var option = hasOption ? IndexOf(AppearanceOptionNames, optionValue.GetString()!) : -1;
            if (hasOption)
            {
                present.Add(option);
            }

            if (!item.Values.TryGetValue(AppearanceLpcField, out var lpcValue)
                || ValidateValue(lpcField, lpcValue, out _) is not null)
            {
                continue;
            }

            var lpc = lpcValue.GetString()!;
            if (!LpcPattern.IsMatch(lpc))
            {
                errors.Add(new DataError(
                    file,
                    item.Id,
                    AppearanceLpcField,
                    $"valor '{lpc}' fora do formato (minúsculas sem acento, algarismos e _ simples entre as partes)"));
                continue;
            }

            if (!hasOption)
            {
                continue;
            }

            if (lpcByOption.TryGetValue((option, lpc), out var first))
            {
                errors.Add(new DataError(
                    file,
                    item.Id,
                    AppearanceLpcField,
                    $"valor '{lpc}' repetido na opção {AppearanceOptionNames[option]} (já usado em '{first}')"));
            }
            else
            {
                lpcByOption[(option, lpc)] = item.Id;
            }
        }

        for (var option = 0; option < AppearanceOptionNames.Count; option++)
        {
            if (!present.Contains(option))
            {
                errors.Add(new DataError(
                    file, null, AppearanceOptionField, $"nenhum elemento com a opção {AppearanceOptionNames[option]}"));
            }
        }
    }

    /// <summary>
    /// Validações da <c>appearance</c> dos NPCs depois da especificação: só
    /// em NPC <c>pessoa</c>; só as chaves do look e <c>pieces</c>, sem
    /// repetir; as quatro chaves do look obrigatórias, texto e com id de
    /// <c>appearance.json</c> na opção certa (conferido só quando
    /// <paramref name="appearance"/> veio; com <paramref name="appearanceMissing"/>,
    /// a aparência é recusada); <c>pieces</c> opcional, lista de objetos de peça (ver
    /// <see cref="ValidatePieceObject"/>), sem peça de corpo, cabeça ou cabelo
    /// e sem dois do mesmo tipo.
    /// </summary>
    /// <param name="npcs">NPCs já passados pela especificação.</param>
    /// <param name="appearanceMissing">Se a coleção de aparência não existe e não teve erro próprio (a aparência é recusada).</param>
    /// <param name="appearance">Valores de aparência sem erros, ou <c>null</c> (não confere os ids).</param>
    /// <param name="errors">Lista de erros.</param>
    private static void ValidateNpcAppearance(
        List<ParsedItem> npcs, bool appearanceMissing, List<ParsedItem>? appearance, List<DataError> errors)
    {
        var file = NpcsSpec.FileName;
        Dictionary<string, int>? optionById = null;
        if (appearance is not null)
        {
            optionById = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var value in appearance)
            {
                if (TryChoice(value, AppearanceOptionField, AppearanceOptionNames, out var option))
                {
                    optionById.TryAdd(value.Id, option);
                }
            }
        }

        foreach (var npc in npcs)
        {
            if (!npc.Values.TryGetValue(NpcAppearanceField, out var element)
                || element.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            if (ReadNpcKind(npc) == NpcKind.NoticeBoard)
            {
                errors.Add(new DataError(file, npc.Id, NpcAppearanceField, "quadro não tem aparência"));
                continue;
            }

            if (appearanceMissing)
            {
                errors.Add(new DataError(
                    file,
                    npc.Id,
                    NpcAppearanceField,
                    $"{AppearanceSpec.FileName} não foi carregado; sem ele a aparência não pode ser conferida"));
                continue;
            }

            var seen = new HashSet<string>(StringComparer.Ordinal);
            var look = new JsonElement?[NpcLookFields.Length];
            JsonElement? pieces = null;
            foreach (var property in element.EnumerateObject())
            {
                var path = $"{NpcAppearanceField}.{property.Name}";
                if (!seen.Add(property.Name))
                {
                    errors.Add(new DataError(file, npc.Id, path, "campo repetido"));
                    continue;
                }

                var lookIndex = Array.IndexOf(NpcLookFields, property.Name);
                if (lookIndex >= 0)
                {
                    look[lookIndex] = property.Value;
                }
                else if (property.Name == NpcPiecesField)
                {
                    pieces = property.Value;
                }
                else
                {
                    errors.Add(new DataError(file, npc.Id, path, "campo desconhecido"));
                }
            }

            for (var i = 0; i < NpcLookFields.Length; i++)
            {
                var path = $"{NpcAppearanceField}.{NpcLookFields[i]}";
                if (look[i] is not { } value)
                {
                    errors.Add(new DataError(file, npc.Id, path, "campo obrigatório ausente"));
                    continue;
                }

                if (ValidateValue(new DataFieldSpec(NpcLookFields[i], DataFieldKind.Text), value, out _) is { } problem)
                {
                    errors.Add(new DataError(file, npc.Id, path, problem));
                    continue;
                }

                var option = (int)CharacterLooks.Options[i];
                var id = value.GetString()!;
                if (optionById is not null && (!optionById.TryGetValue(id, out var found) || found != option))
                {
                    errors.Add(new DataError(
                        file,
                        npc.Id,
                        path,
                        $"id '{id}' não existe em {AppearanceSpec.FileName} como {AppearanceOptionNames[option]}"));
                }
            }

            if (pieces is { } list)
            {
                ValidateNpcPieces(file, npc.Id, list, errors);
            }
        }
    }

    /// <summary>Confere a lista <c>appearance.pieces</c> de um NPC (ver <see cref="ValidateNpcAppearance"/>).</summary>
    private static void ValidateNpcPieces(string file, string npc, JsonElement pieces, List<DataError> errors)
    {
        var listPath = $"{NpcAppearanceField}.{NpcPiecesField}";
        if (pieces.ValueKind != JsonValueKind.Array)
        {
            errors.Add(new DataError(file, npc, listPath, $"esperado lista de objetos, veio {Describe(pieces.ValueKind)}"));
            return;
        }

        var kinds = new HashSet<LpcPieceKind>();
        var position = 0;
        foreach (var entry in pieces.EnumerateArray())
        {
            var path = $"{listPath}[{position}]";
            position++;
            if (entry.ValueKind != JsonValueKind.Object)
            {
                errors.Add(new DataError(file, npc, path, $"esperado objeto, veio {Describe(entry.ValueKind)}"));
                continue;
            }

            ValidatePieceObject(
                file,
                npc,
                path,
                entry,
                (_, found) => found.Kind switch
                {
                    LpcPieceKind.Body or LpcPieceKind.Head =>
                        $"peça de {LpcPieces.KindName(found.Kind)} não entra em {NpcPiecesField}; use gender e skinTone",
                    LpcPieceKind.Hair =>
                        $"peça de {LpcPieces.KindName(found.Kind)} não entra em {NpcPiecesField}; use hairstyle e hairColor",
                    _ when !kinds.Add(found.Kind) => $"já há peça de {LpcPieces.KindName(found.Kind)}",
                    _ => null,
                },
                errors);
        }
    }

    /// <summary>A aparência do NPC, ou <c>null</c> sem o campo (só depois da validação).</summary>
    private static NpcAppearance? ReadNpcAppearance(ParsedItem item)
    {
        if (!item.Values.TryGetValue(NpcAppearanceField, out var element))
        {
            return null;
        }

        var look = new Messages.CharacterLook(
            element.GetProperty(NpcLookFields[0]).GetString()!,
            element.GetProperty(NpcLookFields[1]).GetString()!,
            element.GetProperty(NpcLookFields[2]).GetString()!,
            element.GetProperty(NpcLookFields[3]).GetString()!);
        var pieces = element.TryGetProperty(NpcPiecesField, out var list)
            ? list.EnumerateArray()
                .Select(p => new NpcAppearancePiece(
                    p.GetProperty(VisualPieceField).GetString()!,
                    p.TryGetProperty(VisualModulateField, out var color) ? color.GetString() : null))
                .ToArray()
            : [];
        return new NpcAppearance(look, pieces);
    }

    private const string ChoicesField = "choices";

    private static readonly DataFieldSpec ChoiceText = new("text", DataFieldKind.Text);
    private static readonly DataFieldSpec ChoiceNext = new("next", DataFieldKind.Text, Required: false);
    private static readonly DataFieldSpec ChoiceAction = new(
        "action", DataFieldKind.Choice, Required: false, AllowedValues: DialogActionIds.All);
    private static readonly DataFieldSpec ChoiceMinLevel = new(
        "minLevel", DataFieldKind.Integer, Required: false, MinValue: StatCalculator.MinLevel);
    private static readonly DataFieldSpec ChoiceClassId = new("classId", DataFieldKind.Text, Required: false);
    private static readonly DataFieldSpec ChoiceSkillId = new("skillId", DataFieldKind.Text, Required: false);
    private static readonly DataFieldSpec ChoiceQuestId = new("questId", DataFieldKind.Text, Required: false);

    /// <summary>Campos de cada escolha de diálogo, na ordem em que são conferidos.</summary>
    private static DataFieldSpec[] ChoiceFields =>
        [ChoiceText, ChoiceNext, ChoiceAction, ChoiceMinLevel, ChoiceClassId, ChoiceSkillId, ChoiceQuestId];

    /// <summary>
    /// Validações dos nós de diálogo depois da especificação: cada escolha
    /// conferida campo a campo (<c>next</c> contra os nós, <c>classId</c>
    /// contra as classes quando <c>classes.json</c> carregou, <c>skillId</c>
    /// contra as skills quando <c>skills.json</c> carregou), exatamente um
    /// de <c>next</c> ou <c>action</c>, <c>skillId</c> obrigatório com a ação
    /// <c>ensinar-skill</c> e proibido nas outras escolhas, e pelo menos uma
    /// escolha sem condição por nó.
    /// </summary>
    private static void ValidateDialogs(
        List<ParsedItem> nodes, List<ParsedItem>? classes, List<ParsedItem>? skills, List<DataError> errors)
    {
        var file = DialogsSpec.FileName;
        var nodeIds = new HashSet<string>(nodes.Select(n => n.Id), StringComparer.Ordinal);
        var classIds = classes is null ? null : new HashSet<string>(classes.Select(c => c.Id), StringComparer.Ordinal);
        var skillIds = skills is null ? null : new HashSet<string>(skills.Select(s => s.Id), StringComparer.Ordinal);
        foreach (var node in nodes)
        {
            if (!node.Values.TryGetValue(ChoicesField, out var choices)
                || ValidateValue(DialogsSpec.Fields[1], choices, out _) is not null)
            {
                continue;
            }

            var hasUnconditional = false;
            var index = 0;
            foreach (var choice in choices.EnumerateArray())
            {
                var path = $"{ChoicesField}[{index}]";
                index++;
                if (ValidateChoice(file, node.Id, path, choice, nodeIds, classIds, skillIds, errors))
                {
                    hasUnconditional = true;
                }
            }

            if (!hasUnconditional)
            {
                errors.Add(new DataError(
                    file, node.Id, ChoicesField, "o nó precisa de pelo menos uma escolha sem condição"));
            }
        }
    }

    /// <summary>Confere uma escolha; devolve se ela não tem condição (<c>minLevel</c>, <c>classId</c> nem missão).</summary>
    private static bool ValidateChoice(
        string file,
        string node,
        string path,
        JsonElement choice,
        HashSet<string> nodeIds,
        HashSet<string>? classIds,
        HashSet<string>? skillIds,
        List<DataError> errors)
    {
        var values = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var property in choice.EnumerateObject())
        {
            if (!values.TryAdd(property.Name, property.Value))
            {
                errors.Add(new DataError(file, node, $"{path}.{property.Name}", "campo repetido"));
            }
        }

        var fields = ChoiceFields;
        foreach (var name in values.Keys)
        {
            if (!fields.Any(f => f.Name == name))
            {
                errors.Add(new DataError(file, node, $"{path}.{name}", "campo desconhecido"));
            }
        }

        foreach (var field in fields)
        {
            var fieldPath = $"{path}.{field.Name}";
            if (!values.TryGetValue(field.Name, out var value))
            {
                if (field.Required)
                {
                    errors.Add(new DataError(file, node, fieldPath, "campo obrigatório ausente"));
                }

                continue;
            }

            if (ValidateValue(field, value, out var number) is { } problem)
            {
                errors.Add(new DataError(file, node, fieldPath, problem));
                continue;
            }

            if (field == ChoiceNext && !nodeIds.Contains(value.GetString()!))
            {
                errors.Add(new DataError(
                    file, node, fieldPath, $"id '{value.GetString()}' não existe em {DialogsSpec.FileName}"));
            }
            else if (field == ChoiceClassId && classIds is not null && !classIds.Contains(value.GetString()!))
            {
                errors.Add(new DataError(
                    file, node, fieldPath, $"id '{value.GetString()}' não existe em {ClassesSpec.FileName}"));
            }
            else if (field == ChoiceMinLevel && number > StatCalculator.MaxLevel)
            {
                errors.Add(new DataError(
                    file, node, fieldPath, $"{number} é maior que o máximo {StatCalculator.MaxLevel}"));
            }
            else if (field == ChoiceSkillId && skillIds is not null && !skillIds.Contains(value.GetString()!))
            {
                errors.Add(new DataError(
                    file, node, fieldPath, $"id '{value.GetString()}' não existe em {SkillsSpec.FileName}"));
            }
        }

        var hasNext = values.ContainsKey(ChoiceNext.Name);
        var hasAction = values.ContainsKey(ChoiceAction.Name);
        if (hasNext && hasAction)
        {
            errors.Add(new DataError(file, node, path, "a escolha precisa de next ou action, não dos dois"));
        }
        else if (!hasNext && !hasAction)
        {
            errors.Add(new DataError(file, node, path, "a escolha precisa de next ou action"));
        }

        var teaches = values.TryGetValue(ChoiceAction.Name, out var actionValue)
            && actionValue.ValueKind == JsonValueKind.String
            && string.Equals(actionValue.GetString(), DialogActionIds.TeachSkill, StringComparison.Ordinal);
        var hasSkill = values.ContainsKey(ChoiceSkillId.Name);
        if (teaches && !hasSkill)
        {
            errors.Add(new DataError(
                file, node, $"{path}.{ChoiceSkillId.Name}", $"a ação {DialogActionIds.TeachSkill} precisa de skillId"));
        }
        else if (hasSkill && !teaches)
        {
            errors.Add(new DataError(
                file, node, $"{path}.{ChoiceSkillId.Name}", $"skillId só vale com a ação {DialogActionIds.TeachSkill}"));
        }

        var actionId = values.TryGetValue(ChoiceAction.Name, out var questAction) && questAction.ValueKind == JsonValueKind.String
            ? questAction.GetString()
            : null;
        var usesQuest = DialogActionIds.UsesQuest(actionId);
        var hasQuest = values.ContainsKey(ChoiceQuestId.Name);
        if (usesQuest && !hasQuest)
        {
            errors.Add(new DataError(
                file, node, $"{path}.{ChoiceQuestId.Name}", $"a ação {actionId} precisa de questId"));
        }
        else if (hasQuest && !usesQuest)
        {
            errors.Add(new DataError(
                file,
                node,
                $"{path}.{ChoiceQuestId.Name}",
                $"questId só vale com as ações {DialogActionIds.AcceptQuest} e {DialogActionIds.DeliverQuest}"));
        }

        return !values.ContainsKey(ChoiceMinLevel.Name)
            && !values.ContainsKey(ChoiceClassId.Name)
            && !hasQuest
            && !usesQuest;
    }

    /// <summary>
    /// Confere o <c>questId</c> de cada escolha contra as missões carregadas
    /// (só chamado quando <c>dialogs.json</c> e <c>quests.json</c> não
    /// tiveram outros erros).
    /// </summary>
    private static void ValidateDialogQuests(List<ParsedItem> nodes, List<ParsedItem> quests, List<DataError> errors)
    {
        var questIds = new HashSet<string>(quests.Select(q => q.Id), StringComparer.Ordinal);
        foreach (var node in nodes)
        {
            var index = 0;
            foreach (var choice in node.Values[ChoicesField].EnumerateArray())
            {
                if (choice.TryGetProperty(ChoiceQuestId.Name, out var questId)
                    && !questIds.Contains(questId.GetString()!))
                {
                    errors.Add(new DataError(
                        DialogsSpec.FileName,
                        node.Id,
                        $"{ChoicesField}[{index}].{ChoiceQuestId.Name}",
                        $"id '{questId.GetString()}' não existe em {QuestsSpec.FileName}"));
                }

                index++;
            }
        }
    }

    private static DialogNodeData ReadDialog(ParsedItem item) => new(
        item.Id,
        item.Text("text"),
        item.Values[ChoicesField].EnumerateArray().Select(ReadChoice).ToArray());

    private static DialogChoiceData ReadChoice(JsonElement choice)
    {
        string? OptionalText(DataFieldSpec field) =>
            choice.TryGetProperty(field.Name, out var value) ? value.GetString() : null;

        return new DialogChoiceData(
            choice.GetProperty(ChoiceText.Name).GetString()!,
            OptionalText(ChoiceNext),
            OptionalText(ChoiceAction),
            choice.TryGetProperty(ChoiceMinLevel.Name, out var minLevel) ? minLevel.GetInt32() : null,
            OptionalText(ChoiceClassId),
            OptionalText(ChoiceSkillId),
            OptionalText(ChoiceQuestId));
    }

    private const string RequiredQuestsField = "requiredQuests";
    private const string ObjectivesField = "objectives";
    private const string ObjectiveTypeField = "type";
    private const string DropsField = "drops";

    private static readonly DataFieldSpec ObjectiveNpcId = new("npcId", DataFieldKind.Text);
    private static readonly DataFieldSpec ObjectiveMonsterId = new("monsterId", DataFieldKind.Text);
    private static readonly DataFieldSpec ObjectiveItemId = new("itemId", DataFieldKind.Text);
    private static readonly DataFieldSpec ObjectiveLocalId = new("localId", DataFieldKind.Text);
    private static readonly DataFieldSpec ObjectiveCount = new("count", DataFieldKind.Integer, MinValue: 1);
    private static readonly DataFieldSpec ObjectiveDrops = new(DropsField, DataFieldKind.ObjectList, Required: false);
    private static readonly DataFieldSpec DropMonsterId = new("monsterId", DataFieldKind.Text);
    private static readonly DataFieldSpec DropChance = new("chancePercent", DataFieldKind.Integer, MinValue: 1);

    private const string RewardsField = "rewards";
    private static readonly DataFieldSpec RewardExperience = new("experience", DataFieldKind.Integer, Required: false, MinValue: 0);
    private static readonly DataFieldSpec RewardItems = new("items", DataFieldKind.ObjectList, Required: false);
    private static readonly DataFieldSpec RewardItemId = new("itemId", DataFieldKind.Text);
    private static readonly DataFieldSpec RewardQuantity = new("quantity", DataFieldKind.Integer, MinValue: 1);
    private static readonly DataFieldSpec RewardClassId = new("classId", DataFieldKind.Text, Required: false);

    /// <summary>Maior chance de queda aceita, em porcentagem.</summary>
    private const int MaxDropChancePercent = 100;

    /// <summary>Campos de cada tipo de objetivo, além de <c>type</c>.</summary>
    private static DataFieldSpec[] ObjectiveFields(QuestObjectiveType type) => type switch
    {
        QuestObjectiveType.Talk => [ObjectiveNpcId],
        QuestObjectiveType.Defeat => [ObjectiveMonsterId, ObjectiveCount],
        QuestObjectiveType.Collect => [ObjectiveItemId, ObjectiveCount, ObjectiveDrops],
        QuestObjectiveType.GoTo => [ObjectiveLocalId],
        _ => [ObjectiveMonsterId],
    };

    /// <summary>
    /// Validações das missões depois da especificação e das referências:
    /// <c>minLevel</c> até o teto, pré-requisitos sem a própria missão e sem
    /// ciclo, cada objetivo conferido pelo tipo (campos, valores e
    /// referências, quando o arquivo alvo carregou) e o mesmo item de
    /// <c>coletar</c> em uma só missão, salvo um encadeamento em que cada
    /// missão exige diretamente a anterior, e a anterior não é
    /// <c>repetivel</c> e dá o item a todos (ver <see cref="IsCollectChain"/>);
    /// missão dada por NPC <c>quadro</c> precisa ser <c>repetivel</c>.
    /// </summary>
    private static void ValidateQuests(
        List<ParsedItem> quests,
        List<ParsedItem>? npcs,
        List<ParsedItem>? monsters,
        List<ParsedItem>? items,
        List<ParsedItem>? classes,
        List<DataError> errors)
    {
        var file = QuestsSpec.FileName;
        var classIds = classes is null ? null : new HashSet<string>(classes.Select(c => c.Id), StringComparer.Ordinal);
        var npcIds = npcs is null ? null : new HashSet<string>(npcs.Select(n => n.Id), StringComparer.Ordinal);
        var noticeBoards = npcs is null
            ? null
            : new HashSet<string>(
                npcs.Where(n => TryChoice(n, NpcKindField, NpcKindNames, out var kind) && kind == (int)NpcKind.NoticeBoard)
                    .Select(n => n.Id),
                StringComparer.Ordinal);
        var monsterById = monsters?.ToDictionary(m => m.Id, StringComparer.Ordinal);
        var itemById = items?.ToDictionary(i => i.Id, StringComparer.Ordinal);
        var questIds = new HashSet<string>(quests.Select(q => q.Id), StringComparer.Ordinal);
        var collectedBy = new Dictionary<string, List<(ParsedItem Quest, string Path)>>(StringComparer.Ordinal);
        var requirements = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        foreach (var quest in quests)
        {
            if (TryInteger(quest, "minLevel", out var level) && level > StatCalculator.MaxLevel)
            {
                errors.Add(new DataError(file, quest.Id, "minLevel", $"{level} é maior que o máximo {StatCalculator.MaxLevel}"));
            }

            // O quadro de avisos só dá repetíveis (docs/design/2026-12-01-regiao-campos-de-tharn.md, seção 3).
            if (noticeBoards is not null
                && quest.Values.TryGetValue("giverNpcId", out var giver)
                && giver.ValueKind == JsonValueKind.String
                && noticeBoards.Contains(giver.GetString()!)
                && TryChoice(quest, "category", QuestCategoryNames, out var category)
                && category != (int)QuestCategory.Repeatable)
            {
                errors.Add(new DataError(
                    file,
                    quest.Id,
                    "giverNpcId",
                    $"o quadro de avisos '{giver.GetString()}' só dá missões {QuestCategoryNames[(int)QuestCategory.Repeatable]}"));
            }

            var required = new List<string>();
            requirements[quest.Id] = required;
            if (quest.Values.TryGetValue(RequiredQuestsField, out var list) && list.ValueKind == JsonValueKind.Array)
            {
                var index = 0;
                foreach (var element in list.EnumerateArray())
                {
                    if (element.ValueKind == JsonValueKind.String && element.GetString() is { } requiredId)
                    {
                        if (string.Equals(requiredId, quest.Id, StringComparison.Ordinal))
                        {
                            errors.Add(new DataError(
                                file, quest.Id, $"{RequiredQuestsField}[{index}]", "a missão não pode exigir a si mesma"));
                        }
                        else if (questIds.Contains(requiredId))
                        {
                            required.Add(requiredId);
                        }
                    }

                    index++;
                }
            }

            if (quest.Values.TryGetValue(ObjectivesField, out var objectives) && objectives.ValueKind == JsonValueKind.Array)
            {
                var index = 0;
                foreach (var objective in objectives.EnumerateArray())
                {
                    if (objective.ValueKind == JsonValueKind.Object)
                    {
                        var path = $"{ObjectivesField}[{index}]";
                        var collected = ValidateObjective(file, quest.Id, path, objective, npcIds, monsterById, itemById, errors);
                        if (collected is not null)
                        {
                            if (!collectedBy.TryGetValue(collected, out var collectors))
                            {
                                collectors = [];
                                collectedBy[collected] = collectors;
                            }

                            collectors.Add((quest, $"{path}.{ObjectiveItemId.Name}"));
                        }
                    }

                    index++;
                }
            }

            if (quest.Values.TryGetValue(RewardsField, out var rewards) && rewards.ValueKind == JsonValueKind.Object)
            {
                ValidateRewards(file, quest.Id, rewards, itemById, classIds, errors);
            }
        }

        // Validado depois do laço para não depender da ordem das missões no arquivo.
        foreach (var (collected, collectors) in collectedBy)
        {
            if (collectors.Count < 2 || IsCollectChain(collected, collectors.Select(c => c.Quest).ToList(), requirements))
            {
                continue;
            }

            var first = collectors[0].Quest.Id;
            foreach (var (quest, path) in collectors.Skip(1))
            {
                errors.Add(new DataError(file, quest.Id, path, $"o item '{collected}' já é coletado na missão '{first}'"));
            }
        }

        foreach (var quest in quests)
        {
            if (ReachesItself(quest.Id, requirements))
            {
                errors.Add(new DataError(file, quest.Id, RequiredQuestsField, "pré-requisitos em ciclo: a missão acaba exigindo a si mesma"));
            }
        }
    }

    /// <summary>
    /// Se as missões que coletam o mesmo item formam um encadeamento
    /// permitido: uma ordem em que cada missão, menos a primeira, tem a
    /// anterior como pré-requisito direto, e a anterior não é
    /// <c>repetivel</c> e dá o item em <c>rewards.items</c> sem
    /// <c>classId</c>. Assim duas delas nunca ficam ativas ao mesmo tempo.
    /// Uma missão que coleta o item duas vezes não forma encadeamento.
    /// </summary>
    private static bool IsCollectChain(
        string itemId, List<ParsedItem> collectors, Dictionary<string, List<string>> requirements)
    {
        if (collectors.Select(q => q.Id).Distinct(StringComparer.Ordinal).Count() != collectors.Count)
        {
            return false;
        }

        bool Links(ParsedItem from, ParsedItem to) =>
            requirements.TryGetValue(to.Id, out var required)
            && required.Contains(from.Id, StringComparer.Ordinal)
            && !(TryChoice(from, "category", QuestCategoryNames, out var category) && category == (int)QuestCategory.Repeatable)
            && GivesToEveryone(from, itemId);

        var starts = collectors.Where(b => !collectors.Any(a => !ReferenceEquals(a, b) && Links(a, b))).ToList();
        if (starts.Count != 1)
        {
            return false;
        }

        var visited = new HashSet<string>(StringComparer.Ordinal) { starts[0].Id };
        var current = starts[0];
        while (visited.Count < collectors.Count)
        {
            var next = collectors
                .Where(q => !visited.Contains(q.Id)
                    && Links(current, q)
                    && !collectors.Any(a => !ReferenceEquals(a, q) && !visited.Contains(a.Id) && Links(a, q)))
                .ToList();
            if (next.Count != 1)
            {
                return false;
            }

            current = next[0];
            visited.Add(current.Id);
        }

        return true;
    }

    /// <summary>Se a missão dá o item em <c>rewards.items</c> sem <c>classId</c> (todo personagem o recebe).</summary>
    private static bool GivesToEveryone(ParsedItem quest, string itemId)
    {
        if (!quest.Values.TryGetValue(RewardsField, out var rewards)
            || rewards.ValueKind != JsonValueKind.Object
            || !rewards.TryGetProperty(RewardItems.Name, out var list)
            || list.ValueKind != JsonValueKind.Array)
        {
            return false;
        }

        return list.EnumerateArray().Any(entry =>
            entry.ValueKind == JsonValueKind.Object
            && entry.TryGetProperty(RewardItemId.Name, out var id)
            && id.ValueKind == JsonValueKind.String
            && string.Equals(id.GetString(), itemId, StringComparison.Ordinal)
            && !entry.TryGetProperty(RewardClassId.Name, out _));
    }

    /// <summary>Se, seguindo os pré-requisitos a partir da missão, volta-se a ela.</summary>
    private static bool ReachesItself(string start, Dictionary<string, List<string>> requirements)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var pending = new Stack<string>(requirements[start]);
        while (pending.Count > 0)
        {
            var current = pending.Pop();
            if (string.Equals(current, start, StringComparison.Ordinal))
            {
                return true;
            }

            if (!seen.Add(current) || !requirements.TryGetValue(current, out var next))
            {
                continue;
            }

            foreach (var id in next)
            {
                pending.Push(id);
            }
        }

        return false;
    }

    /// <summary>
    /// Confere um objetivo: tipo, campos do tipo, valores e referências.
    /// Devolve o item de um <c>coletar</c> com item válido (para a regra do
    /// item em uma só missão); <c>null</c> nos outros casos.
    /// </summary>
    private static string? ValidateObjective(
        string file,
        string quest,
        string path,
        JsonElement objective,
        HashSet<string>? npcIds,
        Dictionary<string, ParsedItem>? monsters,
        Dictionary<string, ParsedItem>? items,
        List<DataError> errors)
    {
        var values = ReadObjectFields(file, quest, path, objective, errors);

        var typePath = $"{path}.{ObjectiveTypeField}";
        if (!values.TryGetValue(ObjectiveTypeField, out var typeElement))
        {
            errors.Add(new DataError(file, quest, typePath, "campo obrigatório ausente"));
            return null;
        }

        var typeSpec = new DataFieldSpec(ObjectiveTypeField, DataFieldKind.Choice, AllowedValues: QuestObjectiveTypeNames);
        if (ValidateValue(typeSpec, typeElement, out _) is { } typeProblem)
        {
            errors.Add(new DataError(file, quest, typePath, typeProblem));
            return null;
        }

        var type = (QuestObjectiveType)IndexOf(QuestObjectiveTypeNames, typeElement.GetString()!);
        var fields = ObjectiveFields(type);
        foreach (var name in values.Keys)
        {
            if (name != ObjectiveTypeField && !fields.Any(f => f.Name == name))
            {
                errors.Add(new DataError(file, quest, $"{path}.{name}", "campo desconhecido"));
            }
        }

        string? collected = null;
        foreach (var field in fields)
        {
            var fieldPath = $"{path}.{field.Name}";
            if (!values.TryGetValue(field.Name, out var value))
            {
                if (field.Required)
                {
                    errors.Add(new DataError(file, quest, fieldPath, "campo obrigatório ausente"));
                }

                continue;
            }

            if (ValidateValue(field, value, out _) is { } problem)
            {
                errors.Add(new DataError(file, quest, fieldPath, problem));
                continue;
            }

            if (field == ObjectiveNpcId)
            {
                var id = value.GetString()!;
                if (npcIds is not null && !npcIds.Contains(id))
                {
                    errors.Add(new DataError(file, quest, fieldPath, $"id '{id}' não existe em {NpcsSpec.FileName}"));
                }
            }
            else if (field == ObjectiveMonsterId)
            {
                var id = value.GetString()!;
                if (monsters is null)
                {
                    continue;
                }

                if (!monsters.TryGetValue(id, out var monster))
                {
                    errors.Add(new DataError(file, quest, fieldPath, $"id '{id}' não existe em {MonstersSpec.FileName}"));
                }
                else if (type == QuestObjectiveType.Boss && !(TryBoolean(monster, BossField, out var boss) && boss))
                {
                    errors.Add(new DataError(file, quest, fieldPath, $"o monstro '{id}' não é chefe (boss)"));
                }
            }
            else if (field == ObjectiveItemId)
            {
                var id = value.GetString()!;
                if (items is null)
                {
                    collected = id;
                }
                else if (!items.TryGetValue(id, out var item))
                {
                    errors.Add(new DataError(file, quest, fieldPath, $"id '{id}' não existe em {ItemsSpec.FileName}"));
                }
                else if (TryChoice(item, "type", ItemTypeNames, out var itemType) && itemType != (int)ItemType.Quest)
                {
                    errors.Add(new DataError(
                        file, quest, fieldPath, $"o item '{id}' não é do tipo {ItemTypeNames[(int)ItemType.Quest]}"));
                }
                else
                {
                    collected = id;
                }
            }
            else if (field == ObjectiveLocalId)
            {
                var id = value.GetString()!;
                if (!IsValidId(id))
                {
                    errors.Add(new DataError(
                        file,
                        quest,
                        fieldPath,
                        $"id '{id}' fora da convenção (minúsculas sem acento, algarismos e hífen simples entre as partes)"));
                }
            }
            else if (field == ObjectiveDrops)
            {
                ValidateDrops(file, quest, fieldPath, value, monsters, errors);
            }
        }

        return collected;
    }

    /// <summary>Confere a lista <c>drops</c> (já uma lista não vazia de objetos).</summary>
    private static void ValidateDrops(
        string file,
        string quest,
        string path,
        JsonElement drops,
        Dictionary<string, ParsedItem>? monsters,
        List<DataError> errors)
    {
        var seenMonsters = new HashSet<string>(StringComparer.Ordinal);
        var index = 0;
        foreach (var drop in drops.EnumerateArray())
        {
            var dropPath = $"{path}[{index}]";
            index++;
            var values = ReadObjectFields(file, quest, dropPath, drop, errors);
            foreach (var name in values.Keys)
            {
                if (name != DropMonsterId.Name && name != DropChance.Name)
                {
                    errors.Add(new DataError(file, quest, $"{dropPath}.{name}", "campo desconhecido"));
                }
            }

            foreach (var field in new[] { DropMonsterId, DropChance })
            {
                var fieldPath = $"{dropPath}.{field.Name}";
                if (!values.TryGetValue(field.Name, out var value))
                {
                    errors.Add(new DataError(file, quest, fieldPath, "campo obrigatório ausente"));
                    continue;
                }

                if (ValidateValue(field, value, out var number) is { } problem)
                {
                    errors.Add(new DataError(file, quest, fieldPath, problem));
                    continue;
                }

                if (field == DropChance)
                {
                    if (number > MaxDropChancePercent)
                    {
                        errors.Add(new DataError(file, quest, fieldPath, $"{number} é maior que o máximo {MaxDropChancePercent}"));
                    }

                    continue;
                }

                var monsterId = value.GetString()!;
                if (!seenMonsters.Add(monsterId))
                {
                    errors.Add(new DataError(file, quest, fieldPath, $"monstro '{monsterId}' repetido em {DropsField}"));
                }
                else if (monsters is not null && !monsters.ContainsKey(monsterId))
                {
                    errors.Add(new DataError(file, quest, fieldPath, $"id '{monsterId}' não existe em {MonstersSpec.FileName}"));
                }
            }
        }
    }

    /// <summary>
    /// Confere a recompensa (<c>rewards</c>, já um objeto): só
    /// <c>experience</c> (inteiro 0 ou mais) e <c>items</c> (lista não vazia);
    /// cada item com <c>itemId</c> existente em <c>items.json</c> (de
    /// qualquer tipo, inclusive <c>missao</c>) e sem repetir, <c>quantity</c> 1 ou mais e
    /// <c>classId</c> opcional (classe existente em <c>classes.json</c> e,
    /// num equipamento, entre as classes permitidas do item).
    /// </summary>
    private static void ValidateRewards(
        string file,
        string quest,
        JsonElement rewards,
        Dictionary<string, ParsedItem>? items,
        HashSet<string>? classIds,
        List<DataError> errors)
    {
        var values = ReadObjectFields(file, quest, RewardsField, rewards, errors);
        foreach (var name in values.Keys)
        {
            if (name != RewardExperience.Name && name != RewardItems.Name)
            {
                errors.Add(new DataError(file, quest, $"{RewardsField}.{name}", "campo desconhecido"));
            }
        }

        if (values.TryGetValue(RewardExperience.Name, out var experience)
            && ValidateValue(RewardExperience, experience, out _) is { } experienceProblem)
        {
            errors.Add(new DataError(file, quest, $"{RewardsField}.{RewardExperience.Name}", experienceProblem));
        }

        if (!values.TryGetValue(RewardItems.Name, out var list))
        {
            return;
        }

        var listPath = $"{RewardsField}.{RewardItems.Name}";
        if (ValidateValue(RewardItems, list, out _) is { } listProblem)
        {
            errors.Add(new DataError(file, quest, listPath, listProblem));
            return;
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        var index = 0;
        foreach (var entry in list.EnumerateArray())
        {
            var entryPath = $"{listPath}[{index}]";
            index++;
            var fields = ReadObjectFields(file, quest, entryPath, entry, errors);
            foreach (var name in fields.Keys)
            {
                if (name != RewardItemId.Name && name != RewardQuantity.Name && name != RewardClassId.Name)
                {
                    errors.Add(new DataError(file, quest, $"{entryPath}.{name}", "campo desconhecido"));
                }
            }

            string? validItemId = null;
            foreach (var field in new[] { RewardItemId, RewardQuantity })
            {
                var fieldPath = $"{entryPath}.{field.Name}";
                if (!fields.TryGetValue(field.Name, out var value))
                {
                    errors.Add(new DataError(file, quest, fieldPath, "campo obrigatório ausente"));
                    continue;
                }

                if (ValidateValue(field, value, out _) is { } problem)
                {
                    errors.Add(new DataError(file, quest, fieldPath, problem));
                    continue;
                }

                if (field != RewardItemId)
                {
                    continue;
                }

                var id = value.GetString()!;
                if (!seen.Add(id))
                {
                    errors.Add(new DataError(file, quest, fieldPath, $"id '{id}' repetido"));
                }
                else if (items is not null && RewardItemProblem(id, items) is { } itemProblem)
                {
                    // Sem items.json carregado, o erro dele já foi registrado.
                    errors.Add(new DataError(file, quest, fieldPath, itemProblem));
                }
                else
                {
                    validItemId = id;
                }
            }

            if (fields.TryGetValue(RewardClassId.Name, out var classValue))
            {
                ValidateRewardClass(file, quest, $"{entryPath}.{RewardClassId.Name}", classValue, validItemId, items, classIds, errors);
            }
        }
    }

    /// <summary>
    /// Confere o <c>classId</c> de um item de recompensa: texto, classe
    /// existente (quando <c>classes.json</c> carregou) e, num equipamento
    /// válido, classe entre as permitidas do item.
    /// </summary>
    private static void ValidateRewardClass(
        string file,
        string quest,
        string path,
        JsonElement value,
        string? itemId,
        Dictionary<string, ParsedItem>? items,
        HashSet<string>? classIds,
        List<DataError> errors)
    {
        if (ValidateValue(RewardClassId, value, out _) is { } problem)
        {
            errors.Add(new DataError(file, quest, path, problem));
            return;
        }

        var classId = value.GetString()!;
        if (classIds is not null && !classIds.Contains(classId))
        {
            errors.Add(new DataError(file, quest, path, $"id '{classId}' não existe em {ClassesSpec.FileName}"));
            return;
        }

        if (itemId is null
            || items is null
            || !items.TryGetValue(itemId, out var item)
            || !TryChoice(item, "type", ItemTypeNames, out var itemType)
            || itemType != (int)ItemType.Equipment)
        {
            return;
        }

        if (item.Values.TryGetValue("allowedClasses", out var allowed)
            && allowed.ValueKind == JsonValueKind.Array
            && !allowed.EnumerateArray().Any(a =>
                a.ValueKind == JsonValueKind.String && string.Equals(a.GetString(), classId, StringComparison.Ordinal)))
        {
            errors.Add(new DataError(
                file, quest, path, $"a classe '{classId}' não está nas classes permitidas do item '{itemId}'"));
        }
    }

    /// <summary>
    /// Problema de um item de recompensa: só item inexistente; <c>null</c> se
    /// serve. Item do tipo <c>missao</c> é aceito (decisão do dono em
    /// 2026-12-02, #131).
    /// </summary>
    private static string? RewardItemProblem(string id, Dictionary<string, ParsedItem> items) =>
        items.ContainsKey(id) ? null : $"id '{id}' não existe em {ItemsSpec.FileName}";

    /// <summary>Lê os campos de um objeto, registrando os repetidos (vale o primeiro).</summary>
    private static Dictionary<string, JsonElement> ReadObjectFields(
        string file, string item, string path, JsonElement element, List<DataError> errors)
    {
        var values = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var property in element.EnumerateObject())
        {
            if (!values.TryAdd(property.Name, property.Value))
            {
                errors.Add(new DataError(file, item, $"{path}.{property.Name}", "campo repetido"));
            }
        }

        return values;
    }

    /// <summary>O tipo do NPC: <c>kind</c> ausente é <see cref="NpcKind.Person"/>.</summary>
    private static NpcKind ReadNpcKind(ParsedItem item) =>
        TryChoice(item, NpcKindField, NpcKindNames, out var kind) ? (NpcKind)kind : NpcKind.Person;

    private static QuestData ReadQuest(ParsedItem item) => new(
        item.Id,
        item.Text("name"),
        (QuestCategory)IndexOf(QuestCategoryNames, item.Text("category")),
        item.Text("offerText"),
        item.Text("progressText"),
        item.Text("completionText"),
        item.Text("giverNpcId"),
        item.Text("receiverNpcId"),
        item.Integer("minLevel"),
        item.Values.TryGetValue(RequiredQuestsField, out var required)
            ? required.EnumerateArray().Select(e => e.GetString()!).ToArray()
            : [],
        item.Values[ObjectivesField].EnumerateArray().Select(ReadObjective).ToArray(),
        item.Values.TryGetValue(RewardsField, out var rewards) ? ReadRewards(rewards) : null);

    private static QuestRewardData ReadRewards(JsonElement rewards) => new(
        rewards.TryGetProperty(RewardExperience.Name, out var experience) ? experience.GetInt32() : 0,
        rewards.TryGetProperty(RewardItems.Name, out var items)
            ? items.EnumerateArray()
                .Select(i => new QuestRewardItemData(
                    i.GetProperty(RewardItemId.Name).GetString()!,
                    i.GetProperty(RewardQuantity.Name).GetInt32(),
                    i.TryGetProperty(RewardClassId.Name, out var classId) ? classId.GetString() : null))
                .ToArray()
            : []);

    private static QuestObjectiveData ReadObjective(JsonElement objective)
    {
        var type = (QuestObjectiveType)IndexOf(QuestObjectiveTypeNames, objective.GetProperty(ObjectiveTypeField).GetString()!);
        string Text(DataFieldSpec field) => objective.GetProperty(field.Name).GetString()!;
        int Count() => objective.GetProperty(ObjectiveCount.Name).GetInt32();

        return type switch
        {
            QuestObjectiveType.Talk => new QuestObjectiveData(type, NpcId: Text(ObjectiveNpcId)),
            QuestObjectiveType.Defeat => new QuestObjectiveData(type, MonsterId: Text(ObjectiveMonsterId), Count: Count()),
            QuestObjectiveType.Collect => new QuestObjectiveData(
                type,
                ItemId: Text(ObjectiveItemId),
                Count: Count(),
                Drops: objective.TryGetProperty(DropsField, out var drops)
                    ? drops.EnumerateArray()
                        .Select(d => new QuestDropData(
                            d.GetProperty(DropMonsterId.Name).GetString()!,
                            d.GetProperty(DropChance.Name).GetInt32()))
                        .ToArray()
                    : null),
            QuestObjectiveType.GoTo => new QuestObjectiveData(type, LocalId: Text(ObjectiveLocalId)),
            _ => new QuestObjectiveData(type, MonsterId: Text(ObjectiveMonsterId)),
        };
    }

    private const string BonusesField = "bonuses";

    /// <summary>Campos que só existem em <c>equipamento</c>, com o texto do problema quando aparecem em outro tipo.</summary>
    private static readonly (string Field, string OnlyEquipment)[] EquipmentFields =
    [
        ("slot", "só equipamento tem espaço"),
        ("allowedClasses", "só equipamento tem classes permitidas"),
        ("requiredLevel", "só equipamento tem nível exigido"),
        ("twoHanded", "só equipamento tem duas mãos"),
        (BonusesField, "só equipamento tem bônus"),
    ];

    /// <summary>
    /// Validações dos itens depois da especificação: campos de equipamento
    /// só em <c>equipamento</c> e obrigatórios nele, pilha coerente com
    /// <c>stackable</c>, duas mãos só na mão principal, nível exigido até o
    /// teto e os bônus. Só usa os campos que já passaram pela especificação.
    /// </summary>
    private static void ValidateItems(List<ParsedItem> items, List<DataError> errors)
    {
        var file = ItemsSpec.FileName;
        const int max = StatCalculator.MaxLevel;
        foreach (var item in items)
        {
            ItemType? type = TryChoice(item, "type", ItemTypeNames, out var typeIndex) ? (ItemType)typeIndex : null;
            var hasStackable = TryBoolean(item, "stackable", out var stackable);

            if (type == ItemType.Equipment)
            {
                foreach (var (field, _) in EquipmentFields)
                {
                    if (!item.Values.ContainsKey(field))
                    {
                        errors.Add(new DataError(file, item.Id, field, "campo obrigatório ausente em equipamento"));
                    }
                }

                if (hasStackable && stackable)
                {
                    errors.Add(new DataError(file, item.Id, "stackable", "equipamento não empilha"));
                }
            }
            else if (type is not null)
            {
                foreach (var (field, problem) in EquipmentFields)
                {
                    if (item.Values.ContainsKey(field))
                    {
                        errors.Add(new DataError(file, item.Id, field, problem));
                    }
                }

                if (item.Values.ContainsKey(VisualField))
                {
                    errors.Add(new DataError(file, item.Id, VisualField, "só equipamento tem visual"));
                }
            }

            if (type == ItemType.Consumable)
            {
                ValidateConsumable(file, item, errors);
            }
            else if (type is not null)
            {
                foreach (var (field, problem) in ConsumableFields)
                {
                    if (item.Values.ContainsKey(field))
                    {
                        errors.Add(new DataError(file, item.Id, field, problem));
                    }
                }
            }

            if (hasStackable && TryInteger(item, "maxStack", out var maxStack) && maxStack >= 1)
            {
                if (!stackable && maxStack != 1)
                {
                    errors.Add(new DataError(
                        file, item.Id, "maxStack", $"item que não empilha precisa de maxStack 1, veio {maxStack}"));
                }
                else if (stackable && maxStack < 2)
                {
                    errors.Add(new DataError(
                        file, item.Id, "maxStack", $"item que empilha precisa de maxStack pelo menos 2, veio {maxStack}"));
                }
            }

            if (type != ItemType.Equipment)
            {
                continue;
            }

            if (TryBoolean(item, "twoHanded", out var twoHanded)
                && twoHanded
                && TryChoice(item, "slot", EquipmentSlotNames, out var slotIndex)
                && slotIndex != (int)EquipmentSlot.MainHand)
            {
                errors.Add(new DataError(
                    file,
                    item.Id,
                    "twoHanded",
                    $"só a mão principal pode ser de duas mãos, veio {EquipmentSlotNames[slotIndex]}"));
            }

            if (TryInteger(item, "requiredLevel", out var level) && level > max)
            {
                errors.Add(new DataError(file, item.Id, "requiredLevel", $"{level} é maior que o máximo {max}"));
            }

            if (item.Values.TryGetValue(BonusesField, out var bonuses) && bonuses.ValueKind == JsonValueKind.Object)
            {
                ValidateBonuses(file, item.Id, bonuses, errors);
            }

            if (item.Values.TryGetValue(VisualField, out var visual) && visual.ValueKind == JsonValueKind.Object)
            {
                EquipmentSlot? slot = TryChoice(item, "slot", EquipmentSlotNames, out var visualSlot)
                    ? (EquipmentSlot)visualSlot
                    : null;
                ValidateVisual(file, item.Id, visual, slot, errors);
            }
        }
    }

    /// <summary>Campos que só existem em <c>consumivel</c>, com o texto do problema quando aparecem em outro tipo.</summary>
    private static readonly (string Field, string OnlyConsumable)[] ConsumableFields =
    [
        (RestoreHpField, "só consumível restaura vida"),
        (RestoreMpField, "só consumível restaura mana"),
        (CooldownMsField, "só consumível tem recarga"),
    ];

    /// <summary>
    /// Confere um consumível: os três campos obrigatórios e a soma de
    /// <c>restoreHp</c> e <c>restoreMp</c> pelo menos 1 (quando os dois são
    /// inteiros válidos).
    /// </summary>
    private static void ValidateConsumable(string file, ParsedItem item, List<DataError> errors)
    {
        foreach (var (field, _) in ConsumableFields)
        {
            if (!item.Values.ContainsKey(field))
            {
                errors.Add(new DataError(file, item.Id, field, "campo obrigatório ausente em consumível"));
            }
        }

        if (TryInteger(item, RestoreHpField, out var hp)
            && TryInteger(item, RestoreMpField, out var mp)
            && hp >= 0
            && mp >= 0
            && hp + mp < 1)
        {
            errors.Add(new DataError(
                file, item.Id, RestoreHpField, $"{RestoreHpField} + {RestoreMpField} precisa ser pelo menos 1, veio {hp + mp}"));
        }
    }

    private const string VisualField = "visual";
    private const string VisualPieceField = "piece";
    private const string VisualModulateField = "modulate";

    private static readonly Regex ColorPattern = new("^#[0-9a-fA-F]{6}\\z", RegexOptions.CultureInvariant);

    /// <summary>
    /// Confere o <c>visual</c> de um equipamento: só as chaves <c>piece</c> e
    /// <c>modulate</c>, sem repetição; <c>piece</c> obrigatória, do catálogo
    /// <see cref="LpcPieces"/> e do tipo aceito no espaço do item (quando o
    /// espaço é válido); <c>modulate</c> opcional, cor <c>#RRGGBB</c>.
    /// </summary>
    private static void ValidateVisual(
        string file, string item, JsonElement visual, EquipmentSlot? slot, List<DataError> errors) =>
        ValidatePieceObject(
            file,
            item,
            VisualField,
            visual,
            (pieceId, found) => slot is { } s && found.Kind != LpcPieces.KindFor(s)
                ? $"peça '{pieceId}' é de {LpcPieces.KindName(found.Kind)}, o item é de {EquipmentSlotNames[(int)s]}"
                : null,
            errors);

    /// <summary>
    /// Confere um objeto de peça LPC (o <c>visual</c> dos itens e cada
    /// elemento de <c>appearance.pieces</c> dos NPCs): só as chaves
    /// <c>piece</c> e <c>modulate</c>, sem repetição; <c>piece</c>
    /// obrigatória, texto e do catálogo <see cref="LpcPieces"/>, mais a
    /// conferência extra de quem chama; <c>modulate</c> opcional, cor
    /// <c>#RRGGBB</c>. Os erros usam <paramref name="path"/> como prefixo do campo.
    /// </summary>
    /// <param name="file">Arquivo dos erros.</param>
    /// <param name="item">Elemento dos erros.</param>
    /// <param name="path">Caminho do objeto, por exemplo <c>visual</c> ou <c>appearance.pieces[0]</c>.</param>
    /// <param name="element">O objeto.</param>
    /// <param name="check">Conferência extra da peça achada no catálogo: devolve o problema ou <c>null</c>.</param>
    /// <param name="errors">Lista de erros.</param>
    /// <returns>A peça do catálogo, quando <c>piece</c> é válida e passou na conferência extra; senão <c>null</c>.</returns>
    private static LpcPiece? ValidatePieceObject(
        string file,
        string item,
        string path,
        JsonElement element,
        Func<string, LpcPiece, string?> check,
        List<DataError> errors)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        JsonElement? piece = null;
        JsonElement? modulate = null;
        LpcPiece? result = null;
        foreach (var property in element.EnumerateObject())
        {
            var propertyPath = $"{path}.{property.Name}";
            if (!seen.Add(property.Name))
            {
                errors.Add(new DataError(file, item, propertyPath, "campo repetido"));
                continue;
            }

            switch (property.Name)
            {
                case VisualPieceField:
                    piece = property.Value;
                    break;
                case VisualModulateField:
                    modulate = property.Value;
                    break;
                default:
                    errors.Add(new DataError(file, item, propertyPath, "campo desconhecido"));
                    break;
            }
        }

        var piecePath = $"{path}.{VisualPieceField}";
        if (piece is not { } pieceValue)
        {
            errors.Add(new DataError(file, item, piecePath, "campo obrigatório ausente"));
        }
        else if (ValidateValue(new DataFieldSpec(VisualPieceField, DataFieldKind.Text), pieceValue, out _) is { } problem)
        {
            errors.Add(new DataError(file, item, piecePath, problem));
        }
        else
        {
            var pieceId = pieceValue.GetString()!;
            if (!LpcPieces.TryGet(pieceId, out var found))
            {
                errors.Add(new DataError(file, item, piecePath, $"peça '{pieceId}' não existe no catálogo"));
            }
            else if (check(pieceId, found) is { } extra)
            {
                errors.Add(new DataError(file, item, piecePath, extra));
            }
            else
            {
                result = found;
            }
        }

        if (modulate is { } color
            && (color.ValueKind != JsonValueKind.String || !ColorPattern.IsMatch(color.GetString()!)))
        {
            var came = color.ValueKind == JsonValueKind.String ? $"'{color.GetString()}'" : Describe(color.ValueKind);
            errors.Add(new DataError(
                file, item, $"{path}.{VisualModulateField}", $"esperado cor #RRGGBB, veio {came}"));
        }

        return result;
    }

    private const string StartingEquipmentField = "startingEquipment";

    /// <summary>Campo opcional com o id da skill inicial da classe.</summary>
    private const string StartingSkillField = "startingSkill";

    /// <summary>
    /// Validações do <c>startingSkill</c> das classes depois das referências:
    /// a skill é da própria classe (<c>classId</c>), exige o nível 1, tem alvo
    /// <c>inimigo</c> e ao menos um efeito <c>dano</c>. Id que não existe em
    /// <c>skills.json</c> já foi registrado como referência e é pulado aqui;
    /// campos da skill com erro próprio também.
    /// </summary>
    private static void ValidateStartingSkill(
        List<ParsedItem> classes, List<ParsedItem> skills, List<DataError> errors)
    {
        var file = ClassesSpec.FileName;
        var byId = new Dictionary<string, ParsedItem>(StringComparer.Ordinal);
        foreach (var skill in skills)
        {
            byId.TryAdd(skill.Id, skill);
        }

        foreach (var cls in classes)
        {
            if (!cls.Values.TryGetValue(StartingSkillField, out var element)
                || element.ValueKind != JsonValueKind.String
                || element.GetString() is not { } skillId
                || !byId.TryGetValue(skillId, out var skill))
            {
                continue;
            }

            if (!skill.Values.TryGetValue(SkillClassField, out var classElement)
                || classElement.ValueKind != JsonValueKind.String
                || !string.Equals(classElement.GetString(), cls.Id, StringComparison.Ordinal))
            {
                var owner = skill.Values.TryGetValue(SkillClassField, out var ownerElement)
                    && ownerElement.ValueKind == JsonValueKind.String
                    ? $"da classe '{ownerElement.GetString()}'"
                    : "sem classId";
                errors.Add(new DataError(
                    file,
                    cls.Id,
                    StartingSkillField,
                    $"a skill '{skillId}' é {owner}; a skill inicial precisa ser da classe '{cls.Id}'"));
            }

            if (TryInteger(skill, "requiredLevel", out var level) && level != StatCalculator.MinLevel)
            {
                errors.Add(new DataError(
                    file,
                    cls.Id,
                    StartingSkillField,
                    $"a skill '{skillId}' exige o nível {level}; a skill inicial precisa ser do nível {StatCalculator.MinLevel}"));
            }

            if (TryChoice(skill, "targetType", TargetTypeNames, out var target)
                && target != (int)SkillTargetType.Enemy)
            {
                errors.Add(new DataError(
                    file,
                    cls.Id,
                    StartingSkillField,
                    $"a skill '{skillId}' tem alvo {TargetTypeNames[target]}; a skill inicial precisa de alvo {TargetTypeNames[(int)SkillTargetType.Enemy]}"));
            }

            if (skill.Values.TryGetValue("effects", out var effects)
                && effects.ValueKind == JsonValueKind.Array
                && !effects.EnumerateArray().Any(e =>
                    e.ValueKind == JsonValueKind.Object
                    && e.TryGetProperty(EffectTypeField, out var type)
                    && type.ValueKind == JsonValueKind.String
                    && string.Equals(
                        type.GetString(),
                        EffectTypeNames[(int)SkillEffectType.Damage],
                        StringComparison.Ordinal)))
            {
                errors.Add(new DataError(
                    file,
                    cls.Id,
                    StartingSkillField,
                    $"a skill '{skillId}' não tem efeito {EffectTypeNames[(int)SkillEffectType.Damage]}; a skill inicial precisa causar dano"));
            }
        }
    }

    /// <summary>Campo opcional com o texto curto da classe (tela de criação).</summary>
    private const string ClassDescriptionField = "description";

    /// <summary>
    /// Validações do <c>startingEquipment</c> das classes depois das
    /// referências: cada item é <c>equipamento</c>, tem a classe em
    /// <c>allowedClasses</c> e exige o nível 1; no máximo um item por espaço;
    /// nada na mão secundária quando a lista tem arma de duas mãos. Ids que
    /// não existem em <c>items.json</c> já foram registrados como referência
    /// e são pulados aqui; campos do item com erro próprio também.
    /// </summary>
    private static void ValidateStartingEquipment(
        List<ParsedItem> classes, List<ParsedItem> items, List<DataError> errors)
    {
        var file = ClassesSpec.FileName;
        var byId = items.ToDictionary(i => i.Id, StringComparer.Ordinal);
        foreach (var cls in classes)
        {
            if (!cls.Values.TryGetValue(StartingEquipmentField, out var list) || list.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            var bySlot = new Dictionary<int, string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            string? twoHandedId = null;
            string? offHandId = null;
            string? offHandPath = null;
            var index = 0;
            foreach (var element in list.EnumerateArray())
            {
                var path = $"{StartingEquipmentField}[{index}]";
                index++;
                if (element.ValueKind != JsonValueKind.String
                    || element.GetString() is not { } itemId
                    || !seen.Add(itemId)
                    || !byId.TryGetValue(itemId, out var item))
                {
                    // Id repetido já tem o erro da lista de referências.
                    continue;
                }

                if (!TryChoice(item, "type", ItemTypeNames, out var typeIndex))
                {
                    continue;
                }

                if (typeIndex != (int)ItemType.Equipment)
                {
                    errors.Add(new DataError(file, cls.Id, path, $"item '{itemId}' não é equipamento"));
                    continue;
                }

                if (item.Values.TryGetValue("allowedClasses", out var allowed)
                    && allowed.ValueKind == JsonValueKind.Array
                    && !allowed.EnumerateArray().Any(a =>
                        a.ValueKind == JsonValueKind.String && string.Equals(a.GetString(), cls.Id, StringComparison.Ordinal)))
                {
                    errors.Add(new DataError(
                        file, cls.Id, path, $"a classe '{cls.Id}' não está nas classes permitidas do item '{itemId}'"));
                }

                if (TryInteger(item, "requiredLevel", out var level) && level != StatCalculator.MinLevel)
                {
                    errors.Add(new DataError(
                        file,
                        cls.Id,
                        path,
                        $"item '{itemId}' exige o nível {level}; o equipamento inicial precisa ser do nível {StatCalculator.MinLevel}"));
                }

                if (!TryChoice(item, "slot", EquipmentSlotNames, out var slotIndex))
                {
                    continue;
                }

                if (bySlot.TryGetValue(slotIndex, out var other))
                {
                    errors.Add(new DataError(
                        file,
                        cls.Id,
                        path,
                        $"item '{itemId}' no espaço {EquipmentSlotNames[slotIndex]}, já ocupado por '{other}'"));
                    continue;
                }

                bySlot[slotIndex] = itemId;
                if (TryBoolean(item, "twoHanded", out var twoHanded) && twoHanded)
                {
                    twoHandedId = itemId;
                }

                if (slotIndex == (int)EquipmentSlot.OffHand)
                {
                    offHandId = itemId;
                    offHandPath = path;
                }
            }

            if (twoHandedId is not null && offHandId is not null)
            {
                errors.Add(new DataError(
                    file,
                    cls.Id,
                    offHandPath,
                    $"item '{offHandId}' na {EquipmentSlotNames[(int)EquipmentSlot.OffHand]} com a arma de duas mãos '{twoHandedId}'"));
            }
        }
    }

    /// <summary>Confere os bônus: chaves conhecidas e únicas, valores inteiros diferentes de 0.</summary>
    private static void ValidateBonuses(string file, string item, JsonElement bonuses, List<DataError> errors)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var integer = new DataFieldSpec("bonus", DataFieldKind.Integer);
        foreach (var property in bonuses.EnumerateObject())
        {
            var path = $"{BonusesField}.{property.Name}";
            if (!seen.Add(property.Name))
            {
                errors.Add(new DataError(file, item, path, "campo repetido"));
                continue;
            }

            if (IndexOf(ItemBonusStatNames, property.Name) < 0)
            {
                errors.Add(new DataError(file, item, path, "campo desconhecido"));
                continue;
            }

            if (ValidateValue(integer, property.Value, out var value) is { } problem)
            {
                errors.Add(new DataError(file, item, path, problem));
            }
            else if (value == 0)
            {
                errors.Add(new DataError(file, item, path, "0 não muda o atributo"));
            }
        }
    }

    private static bool TryBoolean(ParsedItem item, string field, out bool value)
    {
        value = false;
        if (!item.Values.TryGetValue(field, out var element)
            || element.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
        {
            return false;
        }

        value = element.GetBoolean();
        return true;
    }

    private static ItemData ReadItem(ParsedItem item)
    {
        var type = (ItemType)IndexOf(ItemTypeNames, item.Text("type"));
        EquipmentData? equipment = null;
        if (type == ItemType.Equipment)
        {
            var bonuses = item.Values[BonusesField];
            int Bonus(string name) => bonuses.TryGetProperty(name, out var value) ? value.GetInt32() : 0;

            equipment = new EquipmentData(
                (EquipmentSlot)IndexOf(EquipmentSlotNames, item.Text("slot")),
                item.Values["allowedClasses"].EnumerateArray().Select(e => e.GetString()!).ToArray(),
                item.Integer("requiredLevel"),
                item.Values["twoHanded"].GetBoolean(),
                new ItemBonuses(
                    Bonus("maxHp"),
                    Bonus("maxMp"),
                    Bonus("physicalAttack"),
                    Bonus("magicAttack"),
                    Bonus("physicalDefense"),
                    Bonus("magicDefense")),
                item.Values.TryGetValue(VisualField, out var visual)
                    ? new ItemVisual(
                        visual.GetProperty(VisualPieceField).GetString()!,
                        visual.TryGetProperty(VisualModulateField, out var modulate) ? modulate.GetString() : null)
                    : null);
        }

        var consumable = type == ItemType.Consumable
            ? new ConsumableData(
                item.Integer(RestoreHpField),
                item.Integer(RestoreMpField),
                item.Integer(CooldownMsField))
            : null;

        return new ItemData(
            item.Id,
            item.Text("name"),
            type,
            item.Values["stackable"].GetBoolean(),
            item.Integer("maxStack"),
            equipment,
            consumable);
    }

    private const string EffectTypeField = "type";

    private static readonly DataFieldSpec EffectAttackType = new("attackType", DataFieldKind.Choice, AllowedValues: AttackTypeNames);
    private static readonly DataFieldSpec EffectPower = new("power", DataFieldKind.Integer, MinValue: 0);
    private static readonly DataFieldSpec EffectAttackPercent = new("attackPercent", DataFieldKind.Integer, MinValue: 0);
    private static readonly DataFieldSpec EffectStat = new("stat", DataFieldKind.Choice, AllowedValues: ModifiedStatNames);
    private static readonly DataFieldSpec EffectMode = new("mode", DataFieldKind.Choice, AllowedValues: ModifierModeNames);
    private static readonly DataFieldSpec EffectValue = new("value", DataFieldKind.Integer);
    private static readonly DataFieldSpec EffectDuration = new("durationMs", DataFieldKind.Integer, MinValue: MinEffectDurationMs);

    /// <summary>Campos de cada tipo de efeito, além de <c>type</c>.</summary>
    private static DataFieldSpec[] EffectFields(SkillEffectType type) => type switch
    {
        SkillEffectType.Damage => [EffectAttackType, EffectPower, EffectAttackPercent],
        SkillEffectType.Heal => [EffectPower, EffectAttackPercent],
        _ => [EffectStat, EffectMode, EffectValue, EffectDuration],
    };

    /// <summary>
    /// Validações das skills depois da especificação: nível exigido até o
    /// teto, alcance e raio coerentes com o tipo de alvo e cada efeito
    /// conferido pelo tipo (campos, valores e compatibilidade com o alvo).
    /// Só usa os campos que já passaram pela especificação.
    /// </summary>
    private static void ValidateSkills(List<ParsedItem> items, List<DataError> errors)
    {
        var file = SkillsSpec.FileName;
        const int max = StatCalculator.MaxLevel;
        foreach (var item in items)
        {
            if (TryInteger(item, "requiredLevel", out var level) && level > max)
            {
                errors.Add(new DataError(file, item.Id, "requiredLevel", $"{level} é maior que o máximo {max}"));
            }

            SkillTargetType? target = TryChoice(item, "targetType", TargetTypeNames, out var targetIndex)
                ? (SkillTargetType)targetIndex
                : null;

            // Skill de monstro (sem classId): nunca aliado (monstro não cura nem protege jogador)
            // e sem mana (monstro não tem mana). Área e próprio são só de chefe (conferido em monsters.json).
            if (!item.Values.ContainsKey(SkillClassField))
            {
                if (target is SkillTargetType.Ally)
                {
                    errors.Add(new DataError(
                        file,
                        item.Id,
                        "targetType",
                        $"skill de monstro (sem classId) só aceita os alvos {TargetTypeNames[(int)SkillTargetType.Enemy]}, {TargetTypeNames[(int)SkillTargetType.GroundArea]} e {TargetTypeNames[(int)SkillTargetType.Self]}, veio {TargetTypeNames[(int)SkillTargetType.Ally]}"));
                }

                if (TryInteger(item, "manaCost", out var mana) && mana != 0)
                {
                    errors.Add(new DataError(
                        file, item.Id, "manaCost", $"skill de monstro (sem classId) precisa de manaCost 0, veio {mana}"));
                }
            }

            if (target is { } t)
            {
                var name = TargetTypeNames[(int)t];
                if (TryInteger(item, "rangeTiles", out var range) && range >= 0)
                {
                    if (t == SkillTargetType.Self && range != 0)
                    {
                        errors.Add(new DataError(file, item.Id, "rangeTiles", $"o alvo {name} precisa de alcance 0, veio {range}"));
                    }
                    else if (t != SkillTargetType.Self && range < 1)
                    {
                        errors.Add(new DataError(
                            file, item.Id, "rangeTiles", $"o alvo {name} precisa de alcance pelo menos 1, veio {range}"));
                    }
                }

                if (TryInteger(item, "areaRadiusTiles", out var radius) && radius >= 0)
                {
                    if (t == SkillTargetType.GroundArea && radius < 1)
                    {
                        errors.Add(new DataError(
                            file, item.Id, "areaRadiusTiles", $"o alvo {name} precisa de raio pelo menos 1, veio {radius}"));
                    }
                    else if (t != SkillTargetType.GroundArea && radius != 0)
                    {
                        errors.Add(new DataError(
                            file,
                            item.Id,
                            "areaRadiusTiles",
                            $"só o alvo {TargetTypeNames[(int)SkillTargetType.GroundArea]} tem raio; o alvo {name} precisa de 0, veio {radius}"));
                    }
                }
            }

            if (item.Values.TryGetValue("effects", out var effects) && effects.ValueKind == JsonValueKind.Array)
            {
                var index = 0;
                foreach (var effect in effects.EnumerateArray())
                {
                    if (effect.ValueKind == JsonValueKind.Object)
                    {
                        ValidateEffect(file, item.Id, $"effects[{index}]", effect, target, errors);
                    }

                    index++;
                }
            }
        }
    }

    /// <summary>Confere um efeito: tipo, campos do tipo, valores e compatibilidade com o alvo.</summary>
    private static void ValidateEffect(
        string file, string item, string path, JsonElement effect, SkillTargetType? target, List<DataError> errors)
    {
        var values = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        var repeated = new List<string>();
        foreach (var property in effect.EnumerateObject())
        {
            if (!values.TryAdd(property.Name, property.Value))
            {
                repeated.Add(property.Name);
            }
        }

        foreach (var name in repeated)
        {
            errors.Add(new DataError(file, item, $"{path}.{name}", "campo repetido"));
        }

        var typePath = $"{path}.{EffectTypeField}";
        if (!values.TryGetValue(EffectTypeField, out var typeElement))
        {
            errors.Add(new DataError(file, item, typePath, "campo obrigatório ausente"));
            return;
        }

        var typeSpec = new DataFieldSpec(EffectTypeField, DataFieldKind.Choice, AllowedValues: EffectTypeNames);
        if (ValidateValue(typeSpec, typeElement, out _) is { } typeProblem)
        {
            errors.Add(new DataError(file, item, typePath, typeProblem));
            return;
        }

        var typeName = typeElement.GetString()!;
        var type = (SkillEffectType)IndexOf(EffectTypeNames, typeName);
        var fields = EffectFields(type);
        foreach (var name in values.Keys)
        {
            if (name != EffectTypeField && !fields.Any(f => f.Name == name))
            {
                errors.Add(new DataError(file, item, $"{path}.{name}", "campo desconhecido"));
            }
        }

        var integers = new Dictionary<string, int>(StringComparer.Ordinal);
        var choices = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var field in fields)
        {
            var fieldPath = $"{path}.{field.Name}";
            if (!values.TryGetValue(field.Name, out var value))
            {
                errors.Add(new DataError(file, item, fieldPath, "campo obrigatório ausente"));
                continue;
            }

            if (ValidateValue(field, value, out var number) is { } problem)
            {
                errors.Add(new DataError(file, item, fieldPath, problem));
                continue;
            }

            if (field.Kind == DataFieldKind.Integer)
            {
                integers[field.Name] = number;
            }
            else
            {
                choices[field.Name] = value.GetString()!;
            }
        }

        if (type == SkillEffectType.Heal
            && integers.TryGetValue(EffectPower.Name, out var power)
            && integers.TryGetValue(EffectAttackPercent.Name, out var percent)
            && (long)power + percent < 1)
        {
            errors.Add(new DataError(
                file, item, path, $"power + attackPercent precisa ser pelo menos 1, veio {(long)power + percent}"));
        }

        if (integers.TryGetValue(EffectValue.Name, out var amount))
        {
            if (amount == 0)
            {
                errors.Add(new DataError(file, item, $"{path}.{EffectValue.Name}", "0 não muda o atributo"));
            }
            else if (choices.TryGetValue(EffectMode.Name, out var mode)
                && IndexOf(ModifierModeNames, mode) == (int)StatModifierMode.Percent
                && amount < MinModifierPercent)
            {
                errors.Add(new DataError(
                    file,
                    item,
                    $"{path}.{EffectValue.Name}",
                    $"{amount} é menor que o mínimo {MinModifierPercent} em {ModifierModeNames[(int)StatModifierMode.Percent]}"));
            }
        }

        if (target is { } t && !SkillData.Fits(t, type))
        {
            errors.Add(new DataError(
                file, item, typePath, $"efeito '{typeName}' não serve para o alvo {TargetTypeNames[(int)t]}"));
        }
    }

    private static bool TryInteger(ParsedItem item, string field, out int value)
    {
        value = 0;
        return item.Values.TryGetValue(field, out var element)
            && element.ValueKind == JsonValueKind.Number
            && element.TryGetInt32(out value);
    }

    private static bool TryChoice(ParsedItem item, string field, IReadOnlyList<string> names, out int index)
    {
        index = -1;
        if (!item.Values.TryGetValue(field, out var element) || element.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        index = IndexOf(names, element.GetString()!);
        return index >= 0;
    }

    private static SkillData ReadSkill(ParsedItem item) => new(
        item.Id,
        item.Text("name"),
        item.Text("description"),
        item.Values.ContainsKey(SkillClassField) ? item.Text(SkillClassField) : null,
        item.Integer("requiredLevel"),
        item.Integer("manaCost"),
        item.Integer("cooldownMs"),
        item.Integer("rangeTiles"),
        (SkillTargetType)IndexOf(TargetTypeNames, item.Text("targetType")),
        item.Integer("areaRadiusTiles"),
        item.Values["effects"].EnumerateArray().Select(ReadEffect).ToArray());

    private static SkillEffectData ReadEffect(JsonElement effect)
    {
        var type = (SkillEffectType)IndexOf(EffectTypeNames, effect.GetProperty(EffectTypeField).GetString()!);
        int Integer(DataFieldSpec field) => effect.GetProperty(field.Name).GetInt32();
        int Choice(DataFieldSpec field) => IndexOf(field.AllowedValues!, effect.GetProperty(field.Name).GetString()!);

        return type switch
        {
            SkillEffectType.Damage => new SkillEffectData(
                type,
                AttackType: (AttackType)Choice(EffectAttackType),
                Power: Integer(EffectPower),
                AttackPercent: Integer(EffectAttackPercent)),
            SkillEffectType.Heal => new SkillEffectData(
                type,
                Power: Integer(EffectPower),
                AttackPercent: Integer(EffectAttackPercent)),
            _ => new SkillEffectData(
                type,
                Stat: (ModifiedStat)Choice(EffectStat),
                Mode: (StatModifierMode)Choice(EffectMode),
                Value: Integer(EffectValue),
                DurationMs: Integer(EffectDuration)),
        };
    }

    /// <summary>
    /// Validações da curva inteira, depois que cada elemento passou pela
    /// <see cref="LevelsSpec"/>: id, teto, mínimo antes do teto, porcentagem
    /// máxima e a sequência de níveis.
    /// </summary>
    private static void ValidateLevelCurve(List<ParsedItem> items, List<DataError> errors)
    {
        var file = LevelsSpec.FileName;
        const int max = StatCalculator.MaxLevel;
        var levels = new List<int>(items.Count);
        foreach (var item in items)
        {
            var level = item.Integer("level");
            var toNext = item.Integer("experienceToNext");
            var loss = item.Integer("deathLossPercent");
            levels.Add(level);

            var expectedId = $"nivel-{level}";
            if (!string.Equals(item.Id, expectedId, StringComparison.Ordinal))
            {
                errors.Add(new DataError(file, item.Id, IdField, $"id '{item.Id}' diferente de '{expectedId}'"));
            }

            if (level > max)
            {
                errors.Add(new DataError(file, item.Id, "level", $"{level} é maior que o máximo {max}"));
            }
            else if (level == max && toNext != 0)
            {
                errors.Add(new DataError(
                    file, item.Id, "experienceToNext", $"o nível {max} é o teto e precisa ter 0, veio {toNext}"));
            }
            else if (level < max && toNext < 1)
            {
                errors.Add(new DataError(
                    file, item.Id, "experienceToNext", $"{toNext} é menor que o mínimo 1 antes do nível {max}"));
            }

            if (loss > MaxDeathLossPercent)
            {
                errors.Add(new DataError(
                    file, item.Id, "deathLossPercent", $"{loss} é maior que o máximo {MaxDeathLossPercent}"));
            }
        }

        var collection = LevelsSpec.Collection;
        var repeated = levels.GroupBy(l => l).Where(g => g.Count() > 1).Select(g => g.Key).Order().ToArray();
        foreach (var level in repeated)
        {
            errors.Add(new DataError(file, null, collection, $"nível {level} repetido"));
        }

        for (var level = 1; level <= max; level++)
        {
            if (!levels.Contains(level))
            {
                errors.Add(new DataError(file, null, collection, $"falta o nível {level}"));
            }
        }

        if (repeated.Length == 0 && !levels.SequenceEqual(levels.Order()))
        {
            errors.Add(new DataError(file, null, collection, "os níveis precisam estar em ordem crescente"));
        }
    }

    private const string PerLevelSuffix = "PerLevel";

    /// <summary>Campo do nível 1 (com o mínimo dado) e o de ganho por nível (mínimo 0).</summary>
    private static DataFieldSpec[] StatField(string name, int minValue) =>
    [
        new DataFieldSpec(name, DataFieldKind.Integer, MinValue: minValue),
        new DataFieldSpec(name + PerLevelSuffix, DataFieldKind.Integer, MinValue: 0),
    ];

    private static CharacterStats ReadStats(ParsedItem item, string suffix) => new(
        item.Integer("maxHp" + suffix),
        item.Integer("maxMp" + suffix),
        item.Integer("physicalAttack" + suffix),
        item.Integer("magicAttack" + suffix),
        item.Integer("physicalDefense" + suffix),
        item.Integer("magicDefense" + suffix),
        item.Integer("attackIntervalMs" + suffix),
        item.Integer("attackRangeTiles" + suffix),
        item.Integer("hpRegenTenths" + suffix),
        item.Integer("mpRegenTenths" + suffix));

    /// <summary>
    /// Monta o monstro: mana máxima 1 e regeneração 0 fixas, intervalo e
    /// alcance do ataque sem ganho por nível.
    /// </summary>
    private static MonsterData ReadMonster(ParsedItem item) => new(
        item.Id,
        item.Text("name"),
        item.Integer("minLevel"),
        item.Integer("maxLevel"),
        (MonsterBehavior)IndexOf(BehaviorNames, item.Text("behavior")),
        new CharacterStats(
            item.Integer("maxHp"),
            1,
            item.Integer("physicalAttack"),
            item.Integer("magicAttack"),
            item.Integer("physicalDefense"),
            item.Integer("magicDefense"),
            item.Integer("attackIntervalMs"),
            item.Integer("attackRangeTiles"),
            0,
            0),
        new CharacterStats(
            item.Integer("maxHp" + PerLevelSuffix),
            0,
            item.Integer("physicalAttack" + PerLevelSuffix),
            item.Integer("magicAttack" + PerLevelSuffix),
            item.Integer("physicalDefense" + PerLevelSuffix),
            item.Integer("magicDefense" + PerLevelSuffix),
            0,
            0,
            0,
            0),
        (AttackType)IndexOf(AttackTypeNames, item.Text("basicAttack")),
        item.Integer("stepDurationMs"),
        item.Integer("perceptionRadiusTiles"),
        item.Integer("chaseRadiusTiles"),
        item.Integer("respawnMs"),
        item.Integer("experience"),
        item.Integer("experiencePerLevel"),
        item.Values.TryGetValue(BossField, out var boss) && boss.GetBoolean(),
        item.Values.TryGetValue(MonsterSkillsField, out var skills)
            ? skills.EnumerateArray().Select(e => e.GetString()!).ToArray()
            : null,
        item.Values.TryGetValue(MinGroupSizeField, out var minGroup) ? minGroup.GetInt32() : null,
        item.Values.TryGetValue(MaxGroupSizeField, out var maxGroup) ? maxGroup.GetInt32() : null,
        item.Values.TryGetValue(PhasesField, out var phases)
            ? phases.EnumerateArray().Select(ReadPhase).ToArray()
            : null,
        item.Values.TryGetValue(MonsterDropsField, out var drops)
            ? drops.EnumerateArray()
                .Select(d => new MonsterDropData(
                    d.GetProperty(MonsterDropItemId.Name).GetString()!,
                    d.GetProperty(MonsterDropChance.Name).GetInt32(),
                    d.GetProperty(MonsterDropQuantity.Name).GetInt32()))
                .ToArray()
            : null,
        ReadMonsterAppearance(item));

    /// <summary>A aparência do monstro, ou <c>null</c> sem o campo (só depois da validação).</summary>
    private static MonsterAppearance? ReadMonsterAppearance(ParsedItem item)
    {
        if (!item.Values.TryGetValue(MonsterAppearanceField, out var element))
        {
            return null;
        }

        if (element.TryGetProperty(MonsterCreatureField, out var creature))
        {
            return MonsterAppearance.OfCreature(
                creature.GetString()!,
                element.TryGetProperty(MonsterModulateField, out var color) ? color.GetString() : null,
                element.TryGetProperty(MonsterGrayscaleField, out var gray) && gray.GetBoolean());
        }

        var pieces = element.TryGetProperty(MonsterPiecesField, out var list)
            ? list.EnumerateArray()
                .Select(p => new NpcAppearancePiece(
                    p.GetProperty(VisualPieceField).GetString()!,
                    p.TryGetProperty(VisualModulateField, out var pieceColor) ? pieceColor.GetString() : null))
                .ToArray()
            : [];
        return MonsterAppearance.Layered(
            element.GetProperty(MonsterBodyField).GetString()!,
            element.GetProperty(MonsterHeadField).GetString()!,
            pieces,
            MonsterAttackAnimations[IndexOf(MonsterAttackNames, element.GetProperty(MonsterAttackField).GetString()!)]);
    }

    /// <summary>
    /// Validações da <c>appearance</c> dos monstros depois da especificação:
    /// só as chaves conhecidas, sem repetir; exatamente uma das formas, em
    /// camadas (<c>body</c> e <c>head</c>) ou criatura (<c>creature</c>), sem
    /// misturar os campos das duas. Em camadas: <c>body</c> peça de corpo e
    /// <c>head</c> de cabeça do catálogo <see cref="LpcPieces"/>; <c>pieces</c>
    /// opcional, lista de objetos de peça (ver <see cref="ValidatePieceObject"/>)
    /// sem corpo, cabeça ou cabelo, podendo repetir o tipo; <c>attack</c>
    /// obrigatório, um de <see cref="MonsterAttackNames"/>. Criatura:
    /// <c>creature</c> do catálogo <see cref="CreatureSheets"/>; <c>modulate</c>
    /// opcional, cor <c>#RRGGBB</c>; <c>grayscale</c> opcional, booleano.
    /// </summary>
    private static void ValidateMonsterAppearance(List<ParsedItem> monsters, List<DataError> errors)
    {
        var file = MonstersSpec.FileName;
        foreach (var monster in monsters)
        {
            if (!monster.Values.TryGetValue(MonsterAppearanceField, out var element)
                || element.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var seen = new HashSet<string>(StringComparer.Ordinal);
            var values = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
            foreach (var property in element.EnumerateObject())
            {
                var path = $"{MonsterAppearanceField}.{property.Name}";
                if (!seen.Add(property.Name))
                {
                    errors.Add(new DataError(file, monster.Id, path, "campo repetido"));
                    continue;
                }

                if (Array.IndexOf(MonsterLayeredFields, property.Name) < 0
                    && Array.IndexOf(MonsterCreatureFields, property.Name) < 0)
                {
                    errors.Add(new DataError(file, monster.Id, path, "campo desconhecido"));
                    continue;
                }

                values[property.Name] = property.Value;
            }

            var layered = values.ContainsKey(MonsterBodyField) || values.ContainsKey(MonsterHeadField);
            var creature = values.ContainsKey(MonsterCreatureField);
            if (layered && creature)
            {
                errors.Add(new DataError(
                    file, monster.Id, MonsterAppearanceField, "use body e head ou creature, não as duas formas"));
            }
            else if (layered)
            {
                ValidateLayeredMonsterAppearance(file, monster.Id, values, errors);
            }
            else if (creature)
            {
                ValidateCreatureMonsterAppearance(file, monster.Id, values, errors);
            }
            else
            {
                errors.Add(new DataError(
                    file, monster.Id, MonsterAppearanceField, "falta a forma: body e head, ou creature"));
            }
        }
    }

    /// <summary>Confere a forma em camadas da <c>appearance</c> de um monstro (ver <see cref="ValidateMonsterAppearance"/>).</summary>
    private static void ValidateLayeredMonsterAppearance(
        string file, string monster, Dictionary<string, JsonElement> values, List<DataError> errors)
    {
        foreach (var name in MonsterCreatureFields)
        {
            if (values.ContainsKey(name))
            {
                errors.Add(new DataError(
                    file, monster, $"{MonsterAppearanceField}.{name}", "só na forma de criatura (creature)"));
            }
        }

        ValidateMonsterBasePiece(file, monster, values, MonsterBodyField, LpcPieceKind.Body, errors);
        ValidateMonsterBasePiece(file, monster, values, MonsterHeadField, LpcPieceKind.Head, errors);

        if (values.TryGetValue(MonsterPiecesField, out var pieces))
        {
            var listPath = $"{MonsterAppearanceField}.{MonsterPiecesField}";
            if (pieces.ValueKind != JsonValueKind.Array)
            {
                errors.Add(new DataError(file, monster, listPath, $"esperado lista de objetos, veio {Describe(pieces.ValueKind)}"));
            }
            else
            {
                var position = 0;
                foreach (var entry in pieces.EnumerateArray())
                {
                    var path = $"{listPath}[{position}]";
                    position++;
                    if (entry.ValueKind != JsonValueKind.Object)
                    {
                        errors.Add(new DataError(file, monster, path, $"esperado objeto, veio {Describe(entry.ValueKind)}"));
                        continue;
                    }

                    ValidatePieceObject(
                        file,
                        monster,
                        path,
                        entry,
                        (_, found) => found.Kind switch
                        {
                            LpcPieceKind.Body => $"peça de {LpcPieces.KindName(found.Kind)} não entra em {MonsterPiecesField}; use body",
                            LpcPieceKind.Head => $"peça de {LpcPieces.KindName(found.Kind)} não entra em {MonsterPiecesField}; use head",
                            LpcPieceKind.Hair => $"peça de {LpcPieces.KindName(found.Kind)} não entra em {MonsterPiecesField}; o monstro não tem cabelo",
                            _ => null,
                        },
                        errors);
                }
            }
        }

        var attackPath = $"{MonsterAppearanceField}.{MonsterAttackField}";
        if (!values.TryGetValue(MonsterAttackField, out var attack))
        {
            errors.Add(new DataError(file, monster, attackPath, "campo obrigatório ausente"));
        }
        else if (ValidateValue(
                new DataFieldSpec(MonsterAttackField, DataFieldKind.Choice, AllowedValues: MonsterAttackNames), attack, out _)
            is { } problem)
        {
            errors.Add(new DataError(file, monster, attackPath, problem));
        }
    }

    /// <summary>Confere o <c>body</c> ou o <c>head</c> da forma em camadas: obrigatório, texto, do catálogo e do tipo certo.</summary>
    private static void ValidateMonsterBasePiece(
        string file,
        string monster,
        Dictionary<string, JsonElement> values,
        string field,
        LpcPieceKind kind,
        List<DataError> errors)
    {
        var path = $"{MonsterAppearanceField}.{field}";
        if (!values.TryGetValue(field, out var value))
        {
            errors.Add(new DataError(file, monster, path, "campo obrigatório ausente"));
            return;
        }

        if (ValidateValue(new DataFieldSpec(field, DataFieldKind.Text), value, out _) is { } problem)
        {
            errors.Add(new DataError(file, monster, path, problem));
            return;
        }

        var id = value.GetString()!;
        if (!LpcPieces.TryGet(id, out var found))
        {
            errors.Add(new DataError(file, monster, path, $"peça '{id}' não existe no catálogo"));
        }
        else if (found.Kind != kind)
        {
            errors.Add(new DataError(
                file,
                monster,
                path,
                $"peça '{id}' é de {LpcPieces.KindName(found.Kind)}, esperado {LpcPieces.KindName(kind)}"));
        }
    }

    /// <summary>Confere a forma de criatura da <c>appearance</c> de um monstro (ver <see cref="ValidateMonsterAppearance"/>).</summary>
    private static void ValidateCreatureMonsterAppearance(
        string file, string monster, Dictionary<string, JsonElement> values, List<DataError> errors)
    {
        foreach (var name in MonsterLayeredFields)
        {
            if (values.ContainsKey(name))
            {
                errors.Add(new DataError(
                    file, monster, $"{MonsterAppearanceField}.{name}", "só na forma em camadas (body e head)"));
            }
        }

        var creaturePath = $"{MonsterAppearanceField}.{MonsterCreatureField}";
        var creature = values[MonsterCreatureField];
        if (ValidateValue(new DataFieldSpec(MonsterCreatureField, DataFieldKind.Text), creature, out _) is { } problem)
        {
            errors.Add(new DataError(file, monster, creaturePath, problem));
        }
        else if (!CreatureSheets.TryGet(creature.GetString(), out _))
        {
            errors.Add(new DataError(
                file, monster, creaturePath, $"criatura '{creature.GetString()}' não existe no catálogo"));
        }

        if (values.TryGetValue(MonsterModulateField, out var color)
            && (color.ValueKind != JsonValueKind.String || !ColorPattern.IsMatch(color.GetString()!)))
        {
            var came = color.ValueKind == JsonValueKind.String ? $"'{color.GetString()}'" : Describe(color.ValueKind);
            errors.Add(new DataError(
                file, monster, $"{MonsterAppearanceField}.{MonsterModulateField}", $"esperado cor #RRGGBB, veio {came}"));
        }

        if (values.TryGetValue(MonsterGrayscaleField, out var gray)
            && ValidateValue(new DataFieldSpec(MonsterGrayscaleField, DataFieldKind.Boolean), gray, out _) is { } grayProblem)
        {
            errors.Add(new DataError(file, monster, $"{MonsterAppearanceField}.{MonsterGrayscaleField}", grayProblem));
        }
    }

    /// <summary>
    /// Tabela de loot dos monstros (<c>drops</c>, já uma lista não vazia de
    /// objetos): em cada item, só <c>itemId</c>, <c>chancePercent</c> e
    /// <c>quantity</c>, todos obrigatórios; <c>itemId</c> existente em
    /// <c>items.json</c> (conferido quando a coleção carregou) e sem repetir
    /// no mesmo monstro; <c>chancePercent</c> de 1 a 100; <c>quantity</c> de 1
    /// ao <c>maxStack</c> do item (1 em item que não empilha).
    /// </summary>
    private static void ValidateMonsterDrops(List<ParsedItem> monsters, List<ParsedItem>? items, List<DataError> errors)
    {
        var file = MonstersSpec.FileName;
        Dictionary<string, ParsedItem>? itemById = null;
        if (items is not null)
        {
            itemById = new Dictionary<string, ParsedItem>(StringComparer.Ordinal);
            foreach (var item in items)
            {
                itemById.TryAdd(item.Id, item);
            }
        }

        foreach (var monster in monsters)
        {
            if (!monster.Values.TryGetValue(MonsterDropsField, out var drops)
                || ValidateValue(MonstersSpec.Fields.First(f => f.Name == MonsterDropsField), drops, out _) is not null)
            {
                continue;
            }

            var seen = new HashSet<string>(StringComparer.Ordinal);
            var index = 0;
            foreach (var drop in drops.EnumerateArray())
            {
                var path = $"{MonsterDropsField}[{index}]";
                index++;
                var values = ReadObjectFields(file, monster.Id, path, drop, errors);
                foreach (var name in values.Keys)
                {
                    if (!MonsterDropFields.Any(f => f.Name == name))
                    {
                        errors.Add(new DataError(file, monster.Id, $"{path}.{name}", "campo desconhecido"));
                    }
                }

                ParsedItem? dropItem = null;
                foreach (var field in MonsterDropFields)
                {
                    var fieldPath = $"{path}.{field.Name}";
                    if (!values.TryGetValue(field.Name, out var value))
                    {
                        errors.Add(new DataError(file, monster.Id, fieldPath, "campo obrigatório ausente"));
                        continue;
                    }

                    if (ValidateValue(field, value, out var number) is { } problem)
                    {
                        errors.Add(new DataError(file, monster.Id, fieldPath, problem));
                        continue;
                    }

                    if (field == MonsterDropItemId)
                    {
                        var id = value.GetString()!;
                        if (!seen.Add(id))
                        {
                            errors.Add(new DataError(file, monster.Id, fieldPath, $"item '{id}' repetido em {MonsterDropsField}"));
                        }
                        else if (itemById is not null && !itemById.TryGetValue(id, out dropItem))
                        {
                            errors.Add(new DataError(file, monster.Id, fieldPath, $"id '{id}' não existe em {ItemsSpec.FileName}"));
                        }
                    }
                    else if (field == MonsterDropChance && number > MaxDropChancePercent)
                    {
                        errors.Add(new DataError(
                            file, monster.Id, fieldPath, $"{number} é maior que o máximo {MaxDropChancePercent}"));
                    }
                    else if (field == MonsterDropQuantity
                        && dropItem is not null
                        && MaxStackOf(dropItem) is { } maxStack
                        && number > maxStack)
                    {
                        errors.Add(new DataError(
                            file,
                            monster.Id,
                            fieldPath,
                            $"{number} é maior que a pilha máxima {maxStack} do item '{dropItem.Id}'"));
                    }
                }
            }
        }
    }

    /// <summary>Pilha máxima do item: 1 em item que não empilha; <c>null</c> sem os campos válidos.</summary>
    private static int? MaxStackOf(ParsedItem item)
    {
        if (TryBoolean(item, "stackable", out var stackable) && !stackable)
        {
            return 1;
        }

        return TryInteger(item, "maxStack", out var maxStack) ? maxStack : null;
    }

    private static BossPhaseData ReadPhase(JsonElement phase)
    {
        string? OptionalText(DataFieldSpec field) =>
            phase.TryGetProperty(field.Name, out var value) ? value.GetString() : null;
        int OptionalInteger(DataFieldSpec field) =>
            phase.TryGetProperty(field.Name, out var value) ? value.GetInt32() : 0;

        return new BossPhaseData(
            phase.GetProperty(PhaseHpPercent.Name).GetInt32(),
            OptionalText(PhaseSummonMonsterId),
            OptionalInteger(PhaseSummonCount),
            OptionalInteger(PhaseSummonLevel),
            OptionalText(PhaseSelfSkillId));
    }

    /// <summary>
    /// Tamanho de grupo dos monstros: <c>minGroupSize</c> e
    /// <c>maxGroupSize</c> vêm juntos (os mínimos e a ordem já passaram pela
    /// especificação).
    /// </summary>
    private static void ValidateMonsterGroupSize(List<ParsedItem> monsters, List<DataError> errors)
    {
        foreach (var monster in monsters)
        {
            var hasMin = monster.Values.ContainsKey(MinGroupSizeField);
            var hasMax = monster.Values.ContainsKey(MaxGroupSizeField);
            if (hasMin != hasMax)
            {
                errors.Add(new DataError(
                    MonstersSpec.FileName,
                    monster.Id,
                    hasMin ? MinGroupSizeField : MaxGroupSizeField,
                    $"{MinGroupSizeField} e {MaxGroupSizeField} vêm juntos"));
            }
        }
    }

    /// <summary>
    /// Cada skill da lista <c>skills</c> de um monstro precisa ser de monstro
    /// (sem <c>classId</c>); monstro que não é chefe só lista skill de alvo
    /// <c>inimigo</c> (área e próprio são do comportamento de chefe). Só
    /// chamado quando <c>monsters.json</c> e <c>skills.json</c> não tiveram
    /// outros erros (as referências existem).
    /// </summary>
    private static void ValidateMonsterSkills(List<ParsedItem> monsters, List<ParsedItem> skills, List<DataError> errors)
    {
        var byId = skills.ToDictionary(s => s.Id, StringComparer.Ordinal);
        foreach (var monster in monsters)
        {
            if (!monster.Values.TryGetValue(MonsterSkillsField, out var list))
            {
                continue;
            }

            var isBoss = TryBoolean(monster, BossField, out var boss) && boss;
            var index = 0;
            foreach (var element in list.EnumerateArray())
            {
                var path = $"{MonsterSkillsField}[{index}]";
                index++;
                if (!byId.TryGetValue(element.GetString()!, out var skill))
                {
                    continue;
                }

                if (skill.Values.ContainsKey(SkillClassField))
                {
                    errors.Add(new DataError(
                        MonstersSpec.FileName,
                        monster.Id,
                        path,
                        $"a skill '{skill.Id}' é da classe {skill.Text(SkillClassField)}; monstro só usa skill sem classId"));
                }
                else if (!isBoss
                    && TryChoice(skill, "targetType", TargetTypeNames, out var target)
                    && target != (int)SkillTargetType.Enemy)
                {
                    errors.Add(new DataError(
                        MonstersSpec.FileName,
                        monster.Id,
                        path,
                        $"a skill '{skill.Id}' tem alvo {TargetTypeNames[target]}; só chefe usa skill de área ou de alvo {TargetTypeNames[(int)SkillTargetType.Self]}"));
                }
            }
        }
    }

    /// <summary>
    /// Fases dos chefes (<c>phases</c>, já uma lista não vazia de objetos):
    /// só em monstro com <c>boss: true</c>; em cada fase, só os campos
    /// conhecidos; <c>hpPercent</c> de 1 a 99 e estritamente decrescente na
    /// lista; <c>summonMonsterId</c> (monstro existente que não é chefe),
    /// <c>summonCount</c> (1 a 4) e <c>summonLevel</c> (dentro da faixa do
    /// ajudante) juntos ou nenhum; <c>selfSkillId</c> opcional, da lista
    /// <c>skills</c> do próprio chefe e de alvo <c>proprio</c> (conferido
    /// quando <c>skills.json</c> carregou); fase sem chamado nem skill é recusada.
    /// </summary>
    private static void ValidateMonsterPhases(List<ParsedItem> monsters, List<ParsedItem>? skills, List<DataError> errors)
    {
        var file = MonstersSpec.FileName;
        var monstersById = new Dictionary<string, ParsedItem>(StringComparer.Ordinal);
        foreach (var monster in monsters)
        {
            monstersById.TryAdd(monster.Id, monster);
        }

        var skillsById = skills is null ? null : new Dictionary<string, ParsedItem>(StringComparer.Ordinal);
        foreach (var skill in skills ?? [])
        {
            skillsById!.TryAdd(skill.Id, skill);
        }

        foreach (var monster in monsters)
        {
            if (!monster.Values.TryGetValue(PhasesField, out var phases) || phases.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            if (!(TryBoolean(monster, BossField, out var boss) && boss))
            {
                errors.Add(new DataError(file, monster.Id, PhasesField, "só monstro com boss true tem fases"));
                continue;
            }

            var ownSkills = monster.Values.TryGetValue(MonsterSkillsField, out var skillList) && skillList.ValueKind == JsonValueKind.Array
                ? skillList.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.String).Select(e => e.GetString()!).ToHashSet(StringComparer.Ordinal)
                : new HashSet<string>(StringComparer.Ordinal);

            int? previousPercent = null;
            var index = 0;
            foreach (var phase in phases.EnumerateArray())
            {
                var path = $"{PhasesField}[{index}]";
                index++;
                if (phase.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                previousPercent = ValidatePhase(
                    file, monster.Id, path, phase, previousPercent, ownSkills, monstersById, skillsById, errors);
            }
        }
    }

    /// <summary>Confere uma fase; devolve o <c>hpPercent</c> válido dela (para a ordem) ou o anterior.</summary>
    private static int? ValidatePhase(
        string file,
        string boss,
        string path,
        JsonElement phase,
        int? previousPercent,
        HashSet<string> ownSkills,
        Dictionary<string, ParsedItem> monsters,
        Dictionary<string, ParsedItem>? skills,
        List<DataError> errors)
    {
        var values = ReadObjectFields(file, boss, path, phase, errors);
        foreach (var name in values.Keys)
        {
            if (!PhaseFields.Any(f => f.Name == name))
            {
                errors.Add(new DataError(file, boss, $"{path}.{name}", "campo desconhecido"));
            }
        }

        var valid = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        var numbers = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var field in PhaseFields)
        {
            var fieldPath = $"{path}.{field.Name}";
            if (!values.TryGetValue(field.Name, out var value))
            {
                if (field.Required)
                {
                    errors.Add(new DataError(file, boss, fieldPath, "campo obrigatório ausente"));
                }

                continue;
            }

            if (ValidateValue(field, value, out var number) is { } problem)
            {
                errors.Add(new DataError(file, boss, fieldPath, problem));
                continue;
            }

            valid[field.Name] = value;
            if (field.Kind == DataFieldKind.Integer)
            {
                numbers[field.Name] = number;
            }
        }

        // hpPercent: até 99 e estritamente decrescente na lista.
        var result = previousPercent;
        if (numbers.TryGetValue(PhaseHpPercent.Name, out var percent))
        {
            var percentPath = $"{path}.{PhaseHpPercent.Name}";
            if (percent > MaxPhaseHpPercent)
            {
                errors.Add(new DataError(file, boss, percentPath, $"{percent} é maior que o máximo {MaxPhaseHpPercent}"));
            }
            else
            {
                if (previousPercent is { } previous && percent >= previous)
                {
                    errors.Add(new DataError(
                        file, boss, percentPath, $"{percent} não é menor que o da fase anterior ({previous})"));
                }

                result = percent;
            }
        }

        // Chamado: os três campos juntos ou nenhum.
        var summonFields = new[] { PhaseSummonMonsterId, PhaseSummonCount, PhaseSummonLevel };
        var present = summonFields.Count(f => values.ContainsKey(f.Name));
        var hasSummon = present == summonFields.Length;
        if (present > 0 && !hasSummon)
        {
            errors.Add(new DataError(
                file,
                boss,
                path,
                $"{PhaseSummonMonsterId.Name}, {PhaseSummonCount.Name} e {PhaseSummonLevel.Name} vêm juntos"));
        }

        if (numbers.TryGetValue(PhaseSummonCount.Name, out var count) && count > MaxPhaseSummonCount)
        {
            errors.Add(new DataError(
                file, boss, $"{path}.{PhaseSummonCount.Name}", $"{count} é maior que o máximo {MaxPhaseSummonCount}"));
        }

        if (valid.TryGetValue(PhaseSummonMonsterId.Name, out var summonElement))
        {
            var summonPath = $"{path}.{PhaseSummonMonsterId.Name}";
            var summonId = summonElement.GetString()!;
            if (!monsters.TryGetValue(summonId, out var summoned))
            {
                errors.Add(new DataError(file, boss, summonPath, $"id '{summonId}' não existe em {MonstersSpec.FileName}"));
            }
            else if (TryBoolean(summoned, BossField, out var summonedIsBoss) && summonedIsBoss)
            {
                errors.Add(new DataError(file, boss, summonPath, $"o monstro '{summonId}' é chefe; chefe não chama chefe"));
            }
            else if (numbers.TryGetValue(PhaseSummonLevel.Name, out var level)
                && TryInteger(summoned, "minLevel", out var minLevel)
                && TryInteger(summoned, "maxLevel", out var maxLevel)
                && (level < minLevel || level > maxLevel))
            {
                errors.Add(new DataError(
                    file,
                    boss,
                    $"{path}.{PhaseSummonLevel.Name}",
                    $"nível {level} fora da faixa do monstro '{summonId}' ({minLevel} a {maxLevel})"));
            }
        }

        // Skill no próprio chefe: da lista skills dele e de alvo proprio.
        var hasSelfSkill = values.ContainsKey(PhaseSelfSkillId.Name);
        if (valid.TryGetValue(PhaseSelfSkillId.Name, out var selfElement))
        {
            var selfPath = $"{path}.{PhaseSelfSkillId.Name}";
            var skillId = selfElement.GetString()!;
            if (!ownSkills.Contains(skillId))
            {
                errors.Add(new DataError(
                    file, boss, selfPath, $"a skill '{skillId}' não está na lista {MonsterSkillsField} do chefe"));
            }
            else if (skills is not null
                && skills.TryGetValue(skillId, out var skill)
                && TryChoice(skill, "targetType", TargetTypeNames, out var target)
                && target != (int)SkillTargetType.Self)
            {
                errors.Add(new DataError(
                    file,
                    boss,
                    selfPath,
                    $"a skill '{skillId}' tem alvo {TargetTypeNames[target]}; {PhaseSelfSkillId.Name} precisa de alvo {TargetTypeNames[(int)SkillTargetType.Self]}"));
            }
        }

        if (present == 0 && !hasSelfSkill)
        {
            errors.Add(new DataError(file, boss, path, "fase sem chamado nem selfSkillId"));
        }

        return result;
    }

    private static void CheckSpecs(IReadOnlyList<DataFileSpec> specs)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var spec in specs)
        {
            if (!names.Add(spec.Collection))
            {
                throw new ArgumentException($"Coleção '{spec.Collection}' repetida nas especificações.", nameof(specs));
            }
        }

        foreach (var spec in specs)
        {
            foreach (var field in spec.Fields)
            {
                if (field.Kind is DataFieldKind.Reference or DataFieldKind.ReferenceList
                    && (field.ReferencedCollection is null || !names.Contains(field.ReferencedCollection)))
                {
                    throw new ArgumentException(
                        $"O campo '{field.Name}' de '{spec.Collection}' referencia uma coleção que não está nas especificações.",
                        nameof(specs));
                }

                if (field.Kind == DataFieldKind.Choice && (field.AllowedValues is null || field.AllowedValues.Count == 0))
                {
                    throw new ArgumentException(
                        $"O campo '{field.Name}' de '{spec.Collection}' é uma escolha sem valores permitidos.",
                        nameof(specs));
                }
            }
        }
    }

    private static List<ParsedItem>? ValidateFile(
        DataFileSpec spec, JsonElement root, List<DataError> errors, List<PendingReference> references)
    {
        var file = spec.FileName;
        if (root.ValueKind != JsonValueKind.Object)
        {
            errors.Add(new DataError(file, null, null, $"a raiz precisa ser um objeto, veio {Describe(root.ValueKind)}"));
            return null;
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        var hasProvisional = false;
        JsonElement? collection = null;
        foreach (var property in root.EnumerateObject())
        {
            if (!seen.Add(property.Name))
            {
                errors.Add(new DataError(file, null, property.Name, "campo repetido"));
                continue;
            }

            if (property.Name == ProvisionalField)
            {
                hasProvisional = true;
                if (property.Value.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                {
                    errors.Add(new DataError(
                        file, null, ProvisionalField, $"esperado booleano (true ou false), veio {Describe(property.Value.ValueKind)}"));
                }
            }
            else if (property.Name == spec.Collection)
            {
                collection = property.Value;
            }
            else
            {
                errors.Add(new DataError(file, null, property.Name, "campo desconhecido"));
            }
        }

        if (!hasProvisional)
        {
            errors.Add(new DataError(file, null, ProvisionalField, "campo obrigatório ausente"));
        }

        if (collection is not { } list)
        {
            errors.Add(new DataError(file, null, spec.Collection, "campo obrigatório ausente"));
            return null;
        }

        if (list.ValueKind != JsonValueKind.Array)
        {
            errors.Add(new DataError(file, null, spec.Collection, $"esperado lista, veio {Describe(list.ValueKind)}"));
            return null;
        }

        var items = new List<ParsedItem>();
        var idPositions = new Dictionary<string, int>(StringComparer.Ordinal);
        var index = 0;
        foreach (var element in list.EnumerateArray())
        {
            ValidateItem(spec, element, index, errors, references, idPositions, items);
            index++;
        }

        return items;
    }

    private static void ValidateItem(
        DataFileSpec spec,
        JsonElement element,
        int index,
        List<DataError> errors,
        List<PendingReference> references,
        Dictionary<string, int> idPositions,
        List<ParsedItem> items)
    {
        var file = spec.FileName;
        var position = $"[{index}]";
        if (element.ValueKind != JsonValueKind.Object)
        {
            errors.Add(new DataError(file, position, null, $"esperado objeto, veio {Describe(element.ValueKind)}"));
            return;
        }

        var values = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        var repeated = new List<string>();
        foreach (var property in element.EnumerateObject())
        {
            if (!values.TryAdd(property.Name, property.Value.Clone()))
            {
                repeated.Add(property.Name);
            }
        }

        // O id identifica o elemento nas mensagens; sem id válido e único, vale a posição.
        var item = position;
        string? id = null;
        if (!values.TryGetValue(IdField, out var idElement))
        {
            errors.Add(new DataError(file, position, IdField, "campo obrigatório ausente"));
        }
        else if (idElement.ValueKind != JsonValueKind.String)
        {
            errors.Add(new DataError(file, position, IdField, $"esperado texto, veio {Describe(idElement.ValueKind)}"));
        }
        else
        {
            var text = idElement.GetString()!;
            if (!IsValidId(text))
            {
                errors.Add(new DataError(
                    file,
                    position,
                    IdField,
                    $"id '{text}' fora da convenção (minúsculas sem acento, algarismos e hífen simples entre as partes)"));
            }
            else if (idPositions.TryGetValue(text, out var first))
            {
                errors.Add(new DataError(file, position, IdField, $"id '{text}' repetido (já usado em [{first}])"));
            }
            else
            {
                id = text;
                item = text;
                idPositions[text] = index;
            }
        }

        foreach (var name in repeated)
        {
            errors.Add(new DataError(file, item, name, "campo repetido"));
        }

        foreach (var name in values.Keys)
        {
            if (name != IdField && !spec.Fields.Any(f => f.Name == name))
            {
                errors.Add(new DataError(file, item, name, "campo desconhecido"));
            }
        }

        var integers = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var field in spec.Fields)
        {
            if (!values.TryGetValue(field.Name, out var value))
            {
                if (field.Required)
                {
                    errors.Add(new DataError(file, item, field.Name, "campo obrigatório ausente"));
                }

                continue;
            }

            var problem = ValidateValue(field, value, out var number);
            if (problem is not null)
            {
                errors.Add(new DataError(file, item, field.Name, problem));
                continue;
            }

            if (field.Kind == DataFieldKind.Integer)
            {
                integers[field.Name] = number;
            }
            else if (field.Kind == DataFieldKind.Reference)
            {
                references.Add(new PendingReference(file, item, field.Name, field.ReferencedCollection!, value.GetString()!));
            }
            else if (field.Kind == DataFieldKind.ReferenceList)
            {
                ValidateReferenceList(file, item, field, value, errors, references);
            }
        }

        foreach (var field in spec.Fields)
        {
            if (field.AtLeastField is { } other
                && integers.TryGetValue(field.Name, out var value)
                && integers.TryGetValue(other, out var floor)
                && value < floor)
            {
                errors.Add(new DataError(file, item, field.Name, $"{value} é menor que {other} ({floor})"));
            }
        }

        if (id is not null)
        {
            items.Add(new ParsedItem(id, values));
        }
    }

    /// <summary>
    /// Confere cada elemento de uma <see cref="DataFieldKind.ReferenceList"/>
    /// (a lista já passou por <see cref="ValidateValue"/>): texto não vazio e
    /// sem repetição; cada um vira uma referência pendente no campo <c>&lt;nome&gt;[n]</c>.
    /// </summary>
    private static void ValidateReferenceList(
        string file,
        string item,
        DataFieldSpec field,
        JsonElement list,
        List<DataError> errors,
        List<PendingReference> references)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var index = 0;
        foreach (var element in list.EnumerateArray())
        {
            var path = $"{field.Name}[{index}]";
            index++;
            if (element.ValueKind != JsonValueKind.String)
            {
                errors.Add(new DataError(file, item, path, $"esperado texto, veio {Describe(element.ValueKind)}"));
                continue;
            }

            var text = element.GetString()!;
            if (string.IsNullOrWhiteSpace(text))
            {
                errors.Add(new DataError(file, item, path, "texto vazio"));
                continue;
            }

            if (!seen.Add(text))
            {
                errors.Add(new DataError(file, item, path, $"id '{text}' repetido"));
                continue;
            }

            references.Add(new PendingReference(file, item, path, field.ReferencedCollection!, text));
        }
    }

    /// <summary>Confere um valor contra o tipo do campo; devolve o problema ou <c>null</c>.</summary>
    private static string? ValidateValue(DataFieldSpec field, JsonElement value, out int number)
    {
        number = 0;
        switch (field.Kind)
        {
            case DataFieldKind.Boolean:
                return value.ValueKind is JsonValueKind.True or JsonValueKind.False
                    ? null
                    : $"esperado booleano (true ou false), veio {Describe(value.ValueKind)}";

            case DataFieldKind.Object:
                return value.ValueKind == JsonValueKind.Object
                    ? null
                    : $"esperado objeto, veio {Describe(value.ValueKind)}";

            case DataFieldKind.ReferenceList:
                if (value.ValueKind != JsonValueKind.Array)
                {
                    return $"esperado lista de ids, veio {Describe(value.ValueKind)}";
                }

                return value.GetArrayLength() == 0 ? "lista vazia" : null;

            case DataFieldKind.Integer:
                if (value.ValueKind != JsonValueKind.Number)
                {
                    return $"esperado número inteiro, veio {Describe(value.ValueKind)}";
                }

                if (!value.TryGetInt32(out number))
                {
                    return $"esperado número inteiro, veio {value.GetRawText()}";
                }

                if (field.MinValue is { } min && number < min)
                {
                    return $"{number} é menor que o mínimo {min}";
                }

                return null;

            case DataFieldKind.ObjectList:
                if (value.ValueKind != JsonValueKind.Array)
                {
                    return $"esperado lista de objetos, veio {Describe(value.ValueKind)}";
                }

                if (value.GetArrayLength() == 0)
                {
                    return "lista vazia";
                }

                var position = 0;
                foreach (var element in value.EnumerateArray())
                {
                    if (element.ValueKind != JsonValueKind.Object)
                    {
                        return $"esperado lista de objetos, veio {Describe(element.ValueKind)} em [{position}]";
                    }

                    position++;
                }

                return null;

            default:
                if (value.ValueKind != JsonValueKind.String)
                {
                    return $"esperado texto, veio {Describe(value.ValueKind)}";
                }

                var text = value.GetString()!;
                if (string.IsNullOrWhiteSpace(text))
                {
                    return "texto vazio";
                }

                if (field.Kind == DataFieldKind.Choice && IndexOf(field.AllowedValues!, text) < 0)
                {
                    return $"valor '{text}' não é {JoinWithNem(field.AllowedValues!)}";
                }

                return null;
        }
    }

    private static int IndexOf(IReadOnlyList<string> values, string value)
    {
        for (var i = 0; i < values.Count; i++)
        {
            if (string.Equals(values[i], value, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>"a", "a nem b", "a, b nem c".</summary>
    private static string JoinWithNem(IReadOnlyList<string> values) =>
        values.Count == 1
            ? values[0]
            : string.Join(", ", values.Take(values.Count - 1)) + " nem " + values[values.Count - 1];

    private static string Describe(JsonValueKind kind) => kind switch
    {
        JsonValueKind.Object => "objeto",
        JsonValueKind.Array => "lista",
        JsonValueKind.String => "texto",
        JsonValueKind.Number => "número",
        JsonValueKind.True or JsonValueKind.False => "booleano",
        JsonValueKind.Null => "null",
        _ => "valor indefinido",
    };

    private sealed record PendingReference(string File, string Item, string Field, string TargetCollection, string Value);

    private sealed record ParsedItem(string Id, IReadOnlyDictionary<string, JsonElement> Values)
    {
        public string Text(string field) => Values[field].GetString()!;

        public int Integer(string field) => Values[field].GetInt32();
    }
}
