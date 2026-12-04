namespace Valdren.Shared.Dialogs;

/// <summary>O que a tecla F faz num momento.</summary>
public enum InteractKeyAction
{
    /// <summary>Nada.</summary>
    None,

    /// <summary>Escolhe a primeira opção visível do diálogo aberto (índice 0).</summary>
    ChooseFirst,

    /// <summary>Interage com a entidade (abre a conversa ou pega o item de coleta).</summary>
    Interact,
}

/// <summary>Resultado da tecla F.</summary>
/// <param name="Action">O que fazer.</param>
/// <param name="EntityId">Entidade da interação; 0 quando a ação não é <see cref="InteractKeyAction.Interact"/>.</param>
public readonly record struct InteractKeyResult(InteractKeyAction Action, int EntityId)
{
    /// <summary>Nada a fazer.</summary>
    public static InteractKeyResult None => new(InteractKeyAction.None, 0);
}

/// <summary>Estado do cliente que decide o que a tecla F faz.</summary>
/// <param name="InGame">Se o jogador está no mundo.</param>
/// <param name="Typing">Se o chat ou outro campo de texto está em foco.</param>
/// <param name="Loading">Se a tela de carregamento está aberta.</param>
/// <param name="Alive">Se o próprio jogador está vivo.</param>
/// <param name="DialogVisible">Se a janela de diálogo está aberta.</param>
/// <param name="VisibleChoices">Quantas escolhas a janela mostra.</param>
/// <param name="AwaitingReply">Se uma escolha já foi enviada e a resposta do servidor não chegou.</param>
/// <param name="TargetInRange">Alvo atual, quando é NPC ou item de coleta ao alcance; senão <c>null</c>.</param>
/// <param name="NearestNpc">NPC mais próximo ao alcance, ou <c>null</c>.</param>
public readonly record struct InteractKeyContext(
    bool InGame,
    bool Typing,
    bool Loading,
    bool Alive,
    bool DialogVisible,
    int VisibleChoices,
    bool AwaitingReply,
    int? TargetInRange,
    int? NearestNpc);

/// <summary>
/// Decisão da tecla F (#227). Sem diálogo, F conversa com o alvo (NPC ou item
/// de coleta ao alcance) ou, sem ele, com o NPC mais próximo ao alcance; sem
/// NPC por perto, não faz nada. Com o diálogo aberto, F escolhe a primeira
/// opção visível (decidido por delegação, 2026-12-03, a revisar) e nunca abre
/// outra conversa.
/// </summary>
public static class InteractKey
{
    /// <summary>O que a tecla F faz no contexto dado.</summary>
    public static InteractKeyResult Resolve(InteractKeyContext c)
    {
        if (!c.InGame || c.Typing || c.Loading || !c.Alive)
        {
            return InteractKeyResult.None;
        }

        if (c.DialogVisible)
        {
            return c.VisibleChoices > 0 && !c.AwaitingReply
                ? new InteractKeyResult(InteractKeyAction.ChooseFirst, 0)
                : InteractKeyResult.None;
        }

        if (c.TargetInRange is { } target)
        {
            return new InteractKeyResult(InteractKeyAction.Interact, target);
        }

        if (c.NearestNpc is { } npc)
        {
            return new InteractKeyResult(InteractKeyAction.Interact, npc);
        }

        return InteractKeyResult.None;
    }
}
