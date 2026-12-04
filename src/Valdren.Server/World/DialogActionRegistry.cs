using System.Diagnostics.CodeAnalysis;
using Valdren.Shared.Data;

namespace Valdren.Server.World;

/// <summary>Contexto de uma ação de diálogo: a zona, o jogador, o NPC e a escolha feita.</summary>
/// <param name="Zone">Zona do jogador.</param>
/// <param name="SessionId">Sessão do jogador que escolheu.</param>
/// <param name="NpcEntityId">Id da entidade do NPC.</param>
/// <param name="Choice">A escolha (com os campos extras da ação, como o <c>skillId</c>).</param>
public sealed record DialogActionContext(Zone Zone, long SessionId, int NpcEntityId, DialogChoiceData Choice);

/// <summary>
/// Executa uma ação de diálogo. Devolve <c>true</c> quando o diálogo fecha
/// depois dela (a zona envia o <c>DialogClosed</c>).
/// </summary>
/// <param name="context">Contexto da ação.</param>
public delegate bool DialogAction(DialogActionContext context);

/// <summary>
/// Registro das ações de diálogo: id (campo <c>action</c> de
/// <c>data/dialogs.json</c>) → comportamento em código (decisão 9 do plano
/// técnico: conteúdo em <c>data/</c>, comportamento em código ligado pelo id).
/// <see cref="Default"/> cobre exatamente <see cref="DialogActionIds.All"/>;
/// cada tarefa que cria uma ação acrescenta o id lá e o manipulador aqui (ver
/// <c>docs/tecnico/npcs-e-dialogos.md</c>).
/// </summary>
public sealed class DialogActionRegistry
{
    private readonly Dictionary<string, DialogAction> _actions;

    /// <summary>Monta o registro com as ações dadas.</summary>
    /// <param name="actions">Id → ação.</param>
    public DialogActionRegistry(IReadOnlyDictionary<string, DialogAction> actions)
    {
        ArgumentNullException.ThrowIfNull(actions);
        _actions = new Dictionary<string, DialogAction>(actions, StringComparer.Ordinal);
    }

    /// <summary>
    /// O registro do jogo: <c>fechar</c> (<see cref="DialogActionIds.Close"/>)
    /// só fecha o diálogo; <c>ensinar-skill</c>
    /// (<see cref="DialogActionIds.TeachSkill"/>) ensina a skill do
    /// <c>skillId</c> da escolha (<see cref="Zone.TeachSkill"/>) e fecha só
    /// quando o jogador aprende; na recusa o diálogo continua no mesmo nó.
    /// <c>aceitar_missao</c> (<see cref="DialogActionIds.AcceptQuest"/>) e
    /// <c>entregar_missao</c> (<see cref="DialogActionIds.DeliverQuest"/>)
    /// aceitam e entregam a missão do <c>questId</c> da escolha
    /// (<see cref="Zone.AcceptQuest"/> e <see cref="Zone.DeliverQuest"/>),
    /// com a mesma regra de fechar. <c>curar</c>
    /// (<see cref="DialogActionIds.Heal"/>) deixa vida e mana cheias
    /// (<see cref="Zone.HealAtNpc"/>) e fecha; em combate é recusada e o
    /// diálogo continua no mesmo nó.
    /// </summary>
    public static DialogActionRegistry Default { get; } = new(
        new Dictionary<string, DialogAction>(StringComparer.Ordinal)
        {
            [DialogActionIds.Close] = _ => true,
            [DialogActionIds.TeachSkill] = c => c.Zone.TeachSkill(c.SessionId, c.NpcEntityId, c.Choice.SkillId),
            [DialogActionIds.AcceptQuest] = c => c.Zone.AcceptQuest(c.SessionId, c.NpcEntityId, c.Choice.QuestId),
            [DialogActionIds.DeliverQuest] = c => c.Zone.DeliverQuest(c.SessionId, c.NpcEntityId, c.Choice.QuestId),
            [DialogActionIds.Heal] = c => c.Zone.HealAtNpc(c.SessionId),
        });

    /// <summary>Ids registrados, em ordem ordinal.</summary>
    public IReadOnlyList<string> Ids => _actions.Keys.Order(StringComparer.Ordinal).ToArray();

    /// <summary>Ação pelo id, com comparação exata; <c>false</c> para id desconhecido ou nulo.</summary>
    public bool TryGet(string? id, [NotNullWhen(true)] out DialogAction? action)
    {
        if (id is not null && _actions.TryGetValue(id, out var found))
        {
            action = found;
            return true;
        }

        action = null;
        return false;
    }
}
