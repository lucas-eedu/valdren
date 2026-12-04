namespace Valdren.Shared.Data;

/// <summary>
/// Ids das ações que uma escolha de diálogo pode disparar (campo
/// <c>action</c> em <c>data/dialogs.json</c>). Fica na biblioteca
/// compartilhada porque o cliente usa o mesmo carregador; o registro do
/// servidor cobre exatamente esta lista. Cada tarefa que cria uma ação
/// (ensinar skill, aceitar missão, curar) acrescenta o id aqui e o
/// manipulador no registro.
/// </summary>
public static class DialogActionIds
{
    /// <summary><c>fechar</c>: encerra o diálogo.</summary>
    public const string Close = "fechar";

    /// <summary>
    /// <c>ensinar-skill</c>: o mestre de classe ensina a skill do campo
    /// <c>skillId</c> da escolha (ver <c>docs/tecnico/mestres-e-barra-de-skills.md</c>).
    /// </summary>
    public const string TeachSkill = "ensinar-skill";

    /// <summary>
    /// <c>aceitar_missao</c>: o NPC dá a missão do campo <c>questId</c> da
    /// escolha (ver <c>docs/tecnico/missoes.md</c>). Id com sublinhado, como
    /// escrito na issue (PROVISÓRIO).
    /// </summary>
    public const string AcceptQuest = "aceitar_missao";

    /// <summary>
    /// <c>entregar_missao</c>: o NPC recebe a missão do campo <c>questId</c>
    /// da escolha (ver <c>docs/tecnico/missoes.md</c>).
    /// </summary>
    public const string DeliverQuest = "entregar_missao";

    /// <summary>
    /// <c>curar</c>: o curandeiro do templo deixa vida e mana cheias, só fora
    /// de combate (ver <c>docs/tecnico/npcs-e-dialogos.md</c>).
    /// </summary>
    public const string Heal = "curar";

    /// <summary>Todas as ações conhecidas.</summary>
    public static IReadOnlyList<string> All { get; } = [Close, TeachSkill, AcceptQuest, DeliverQuest, Heal];

    /// <summary>Diz se a ação usa o campo <c>questId</c> da escolha.</summary>
    public static bool UsesQuest(string? actionId) =>
        string.Equals(actionId, AcceptQuest, StringComparison.Ordinal)
        || string.Equals(actionId, DeliverQuest, StringComparison.Ordinal);
}
