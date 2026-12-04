using System.Globalization;
using Valdren.Shared.Data;

namespace Valdren.Shared.Interface;

/// <summary>Um atributo do painel da classe: rótulo e valor já formatado.</summary>
/// <param name="Label">Rótulo do atributo.</param>
/// <param name="Value">Valor formatado.</param>
public sealed record ClassStatLine(string Label, string Value);

/// <summary>Uma skill inicial no painel da classe.</summary>
/// <param name="Name">Nome da skill.</param>
/// <param name="Description">Descrição da skill.</param>
public sealed record ClassSkillLine(string Name, string Description);

/// <summary>O que o painel da classe da tela de criação mostra.</summary>
/// <param name="Name">Nome da classe.</param>
/// <param name="Role">Papel no grupo.</param>
/// <param name="Description">Texto curto da classe; vazio se não houver.</param>
/// <param name="Weapon">Arma da classe.</param>
/// <param name="Stats">Atributos do nível 1, na ordem do painel.</param>
/// <param name="StartingSkills">Skills da classe com nível exigido 1, na ordem do arquivo.</param>
public sealed record ClassOverviewData(
    string Name,
    string Role,
    string Description,
    string Weapon,
    IReadOnlyList<ClassStatLine> Stats,
    IReadOnlyList<ClassSkillLine> StartingSkills);

/// <summary>
/// Painel da classe na tela de criação de personagem: papel, texto curto,
/// atributos do nível 1, arma e skills iniciais, montados a partir de
/// <c>data/classes.json</c> e <c>data/skills.json</c>. Função pura, sem rede
/// nem Godot. PROVISÓRIO: rótulos e formatos (ver
/// <c>docs/design/2026-12-03-valores-provisorios-criacao-de-personagem.md</c>).
/// </summary>
public static class ClassOverview
{
    /// <summary>PROVISÓRIO: rótulo da vida.</summary>
    public const string HpLabel = "Vida";

    /// <summary>PROVISÓRIO: rótulo da mana.</summary>
    public const string MpLabel = "Mana";

    /// <summary>PROVISÓRIO: rótulo do ataque físico.</summary>
    public const string PhysicalAttackLabel = "Ataque físico";

    /// <summary>PROVISÓRIO: rótulo do ataque mágico.</summary>
    public const string MagicAttackLabel = "Ataque mágico";

    /// <summary>PROVISÓRIO: rótulo da defesa física.</summary>
    public const string PhysicalDefenseLabel = "Defesa física";

    /// <summary>PROVISÓRIO: rótulo da defesa mágica.</summary>
    public const string MagicDefenseLabel = "Defesa mágica";

    /// <summary>PROVISÓRIO: rótulo do alcance do ataque básico.</summary>
    public const string AttackRangeLabel = "Alcance do ataque";

    /// <summary>PROVISÓRIO: rótulo do intervalo do ataque básico.</summary>
    public const string AttackIntervalLabel = "Ataque a cada";

    /// <summary>Nível das skills iniciais.</summary>
    public const int StartingLevel = 1;

    /// <summary>Monta o painel da classe.</summary>
    /// <param name="classData">Classe escolhida.</param>
    /// <param name="data">Dados do jogo (para as skills).</param>
    public static ClassOverviewData For(ClassData classData, GameData data)
    {
        ArgumentNullException.ThrowIfNull(classData);
        ArgumentNullException.ThrowIfNull(data);

        var level1 = classData.Level1;
        ClassStatLine[] stats =
        [
            new(HpLabel, level1.MaxHp.ToString(CultureInfo.InvariantCulture)),
            new(MpLabel, level1.MaxMp.ToString(CultureInfo.InvariantCulture)),
            new(PhysicalAttackLabel, level1.PhysicalAttack.ToString(CultureInfo.InvariantCulture)),
            new(MagicAttackLabel, level1.MagicAttack.ToString(CultureInfo.InvariantCulture)),
            new(PhysicalDefenseLabel, level1.PhysicalDefense.ToString(CultureInfo.InvariantCulture)),
            new(MagicDefenseLabel, level1.MagicDefense.ToString(CultureInfo.InvariantCulture)),
            new(AttackRangeLabel, RangeText(level1.AttackRangeTiles)),
            new(AttackIntervalLabel, IntervalText(level1.AttackIntervalMs)),
        ];

        // UnlockedSkills devolve as skills com nível exigido ATÉ o nível dado; o painel
        // quer só as DO nível inicial. Hoje o carregador já exige requiredLevel >= 1
        // (StatCalculator.MinLevel), então o filtro é redundante, mas garante o
        // significado "skills iniciais" mesmo se o nível inicial ou o mínimo mudarem.
        var skills = data.UnlockedSkills(classData.Id, StartingLevel)
            .Where(s => s.RequiredLevel == StartingLevel)
            .Select(s => new ClassSkillLine(s.Name, s.Description))
            .ToArray();

        return new ClassOverviewData(
            classData.Name,
            classData.Role,
            classData.Description ?? string.Empty,
            classData.Weapon,
            stats,
            skills);
    }

    /// <summary>PROVISÓRIO: alcance em tiles ("1 tile", "6 tiles").</summary>
    public static string RangeText(int tiles) =>
        tiles == 1
            ? "1 tile"
            : tiles.ToString(CultureInfo.InvariantCulture) + " tiles";

    /// <summary>PROVISÓRIO: intervalo em segundos, com vírgula decimal ("1,5 s", "1,25 s", "2 s"), sem depender da cultura da máquina.</summary>
    public static string IntervalText(int milliseconds) =>
        (milliseconds / 1000m).ToString("0.###", CultureInfo.InvariantCulture).Replace('.', ',') + " s";
}
