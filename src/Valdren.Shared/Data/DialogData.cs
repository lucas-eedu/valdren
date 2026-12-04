using Valdren.Shared.Quests;

namespace Valdren.Shared.Data;

/// <summary>
/// Uma escolha de um nó de diálogo, lida de <c>choices</c> em
/// <c>data/dialogs.json</c> (ver <c>docs/tecnico/formato-de-dados.md</c>).
/// Tem exatamente um de <see cref="NextNodeId"/> (vai a outro nó) ou
/// <see cref="ActionId"/> (dispara uma ação do registro em código; ids em
/// <see cref="DialogActionIds"/>). As condições são opcionais.
/// </summary>
/// <param name="Text">Texto da escolha.</param>
/// <param name="NextNodeId">Id do nó seguinte em <c>data/dialogs.json</c>, ou <c>null</c>.</param>
/// <param name="ActionId">Id da ação, ou <c>null</c>.</param>
/// <param name="MinLevel">Nível mínimo para a escolha aparecer, ou <c>null</c> (sem condição).</param>
/// <param name="ClassId">Classe exigida (id de <c>data/classes.json</c>), ou <c>null</c> (sem condição).</param>
/// <param name="SkillId">
/// Skill ensinada (id de <c>data/skills.json</c>), só com a ação
/// <see cref="DialogActionIds.TeachSkill"/>; <c>null</c> nas outras escolhas.
/// </param>
/// <param name="QuestId">
/// Missão aceita ou entregue (id de <c>data/quests.json</c>), só com as ações
/// <see cref="DialogActionIds.AcceptQuest"/> e <see cref="DialogActionIds.DeliverQuest"/>;
/// <c>null</c> nas outras escolhas. Escolha com missão é condicional: só
/// aparece quando a missão cabe (ver <see cref="DialogRules.VisibleChoices"/>).
/// </param>
public sealed record DialogChoiceData(
    string Text,
    string? NextNodeId = null,
    string? ActionId = null,
    int? MinLevel = null,
    string? ClassId = null,
    string? SkillId = null,
    string? QuestId = null)
{
    /// <summary>
    /// Se a escolha tem alguma condição (<see cref="MinLevel"/>,
    /// <see cref="ClassId"/> ou <see cref="QuestId"/>).
    /// </summary>
    public bool HasCondition => MinLevel is not null || ClassId is not null || QuestId is not null;

    /// <summary>
    /// Diz se a escolha aparece para o personagem pelas condições de nível e
    /// classe: <see cref="MinLevel"/> até o nível e <see cref="ClassId"/>
    /// igual à classe (comparação exata), quando presentes. Não olha a missão
    /// (ver <see cref="DialogRules.VisibleChoices"/>).
    /// </summary>
    /// <param name="level">Nível do personagem.</param>
    /// <param name="classId">Classe do personagem.</param>
    public bool IsVisibleTo(int level, string? classId) =>
        (MinLevel is not { } min || min <= level)
        && (ClassId is null || string.Equals(ClassId, classId, StringComparison.Ordinal));
}

/// <summary>
/// Um nó de diálogo, lido de <c>data/dialogs.json</c>: o texto que o NPC diz
/// e as escolhas do jogador. Ciclos entre nós são permitidos.
/// </summary>
/// <param name="Id">Id fixo do nó.</param>
/// <param name="Text">Fala do NPC.</param>
/// <param name="Choices">Escolhas, na ordem do arquivo; pelo menos uma sem condição.</param>
public sealed record DialogNodeData(string Id, string Text, IReadOnlyList<DialogChoiceData> Choices);

/// <summary>Uma escolha visível, com o índice original dela no nó.</summary>
/// <param name="OriginalIndex">Posição da escolha em <see cref="DialogNodeData.Choices"/>.</param>
/// <param name="Choice">A escolha.</param>
public readonly record struct VisibleDialogChoice(int OriginalIndex, DialogChoiceData Choice);

/// <summary>
/// O que a visibilidade das escolhas de missão precisa: os dados (as
/// missões), as missões do personagem e o NPC do diálogo.
/// </summary>
/// <param name="Data">Dados do jogo.</param>
/// <param name="Log">Missões do personagem.</param>
/// <param name="NpcId">Id do NPC (de <c>data/npcs.json</c>) do diálogo.</param>
public sealed record QuestChoiceContext(GameData Data, QuestLog Log, string NpcId);

/// <summary>Regras puras do diálogo, iguais no servidor e no cliente.</summary>
public static class DialogRules
{
    /// <summary>
    /// Escolhas visíveis de um nó para o personagem (ver
    /// <see cref="DialogChoiceData.IsVisibleTo"/>), na ordem do arquivo, com
    /// o índice original de cada uma. O índice na lista devolvida é o que o
    /// cliente manda em <c>ChooseDialogOption</c>. Escolha com
    /// <see cref="DialogChoiceData.QuestId"/> só aparece com o contexto das
    /// missões: <c>aceitar_missao</c> quando <see cref="QuestRules.CanOfferAccept"/>
    /// e <c>entregar_missao</c> quando <see cref="QuestRules.CanOfferDeliver"/>
    /// (as condições de nível e classe valem juntas).
    /// </summary>
    /// <param name="node">O nó.</param>
    /// <param name="level">Nível do personagem.</param>
    /// <param name="classId">Classe do personagem.</param>
    /// <param name="quests">Contexto das missões; sem ele, escolha com missão não aparece.</param>
    public static IReadOnlyList<VisibleDialogChoice> VisibleChoices(
        DialogNodeData node, int level, string? classId, QuestChoiceContext? quests = null)
    {
        ArgumentNullException.ThrowIfNull(node);
        var visible = new List<VisibleDialogChoice>(node.Choices.Count);
        for (var i = 0; i < node.Choices.Count; i++)
        {
            var choice = node.Choices[i];
            if (choice.IsVisibleTo(level, classId) && QuestAllows(choice, level, quests))
            {
                visible.Add(new VisibleDialogChoice(i, choice));
            }
        }

        return visible;
    }

    private static bool QuestAllows(DialogChoiceData choice, int level, QuestChoiceContext? quests)
    {
        if (choice.QuestId is not { } questId)
        {
            return true;
        }

        if (quests is null)
        {
            return false;
        }

        quests.Data.TryGetQuest(questId, out var quest);
        return choice.ActionId switch
        {
            DialogActionIds.AcceptQuest => QuestRules.CanOfferAccept(quest, quests.NpcId, level, quests.Log),
            DialogActionIds.DeliverQuest => QuestRules.CanOfferDeliver(quest, quests.NpcId, quests.Log),
            _ => false,
        };
    }
}
