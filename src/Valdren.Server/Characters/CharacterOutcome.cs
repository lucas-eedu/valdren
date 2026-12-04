using Valdren.Shared.ActionBar;
using Valdren.Shared.Items;
using Valdren.Shared.Messages;
using Valdren.Shared.Quests;

namespace Valdren.Server.Characters;

/// <summary>Tipo de um pedido de personagem.</summary>
public enum CharacterRequestKind
{
    /// <summary>Listar os personagens da conta.</summary>
    List,

    /// <summary>Criar um personagem.</summary>
    Create,

    /// <summary>Entrar no mundo com um personagem.</summary>
    Enter,

    /// <summary>Apagar um personagem.</summary>
    Delete,
}

/// <summary>
/// Personagem carregado do banco para entrar no mundo.
/// </summary>
/// <param name="Id">Id do personagem.</param>
/// <param name="Name">Nome, como foi criado.</param>
/// <param name="ClassId">Id da classe.</param>
/// <param name="Level">Nível.</param>
/// <param name="Experience">Experiência.</param>
/// <param name="ZoneId">Zona salva.</param>
/// <param name="X">Coluna do tile salvo.</param>
/// <param name="Y">Fileira do tile salvo.</param>
/// <param name="CurrentHp">Vida salva; nulo (personagem anterior à coluna) entra cheio.</param>
/// <param name="CurrentMp">Mana salva; nulo (personagem anterior à coluna) entra cheio.</param>
/// <param name="Inventory">Espaços ocupados do inventário, já conferidos contra os dados; nulo = vazio.</param>
/// <param name="Equipment">Espaços ocupados do equipamento, já conferidos contra os dados; nulo = nada equipado.</param>
/// <param name="LearnedSkills">
/// Ids das skills aprendidas, em ordem ordinal, já sem os ids inexistentes em
/// <c>data/skills.json</c> ou de outra classe; nulo = nenhuma.
/// </param>
/// <param name="ActiveQuests">
/// Missões ativas com o progresso, já sem as inexistentes em
/// <c>data/quests.json</c> e com o progresso normalizado; nulo = nenhuma.
/// </param>
/// <param name="CompletedQuests">Ids das missões concluídas, já sem as inexistentes; nulo = nenhuma.</param>
/// <param name="Look">
/// Aparência, já com os ids inexistentes em <c>data/appearance.json</c>
/// trocados pelo padrão; nulo = a aparência padrão.
/// </param>
/// <param name="ActionBar">
/// Espaços ocupados da barra de ação, em ordem de espaço, já saneados (ou a
/// barra padrão, sem nenhuma linha salva); nulo sem
/// <paramref name="HasSavedActionBar"/> = a barra padrão montada na entrada.
/// </param>
/// <param name="HasSavedActionBar">Se havia alguma linha da barra salva no banco.</param>
/// <param name="Karma">Karma salvo (ver <c>docs/tecnico/pvp.md</c>); 0 é sem karma.</param>
public sealed record LoadedCharacter(
    long Id,
    string Name,
    string ClassId,
    int Level,
    long Experience,
    string ZoneId,
    int X,
    int Y,
    int? CurrentHp = null,
    int? CurrentMp = null,
    IReadOnlyList<InventoryEntry>? Inventory = null,
    IReadOnlyList<EquipmentEntry>? Equipment = null,
    IReadOnlyList<string>? LearnedSkills = null,
    IReadOnlyList<QuestProgressEntry>? ActiveQuests = null,
    IReadOnlyList<string>? CompletedQuests = null,
    CharacterLook? Look = null,
    IReadOnlyList<ActionBarEntry>? ActionBar = null,
    bool HasSavedActionBar = false,
    int Karma = 0);

/// <summary>
/// Resultado de um pedido de personagem, levado do serviço ao ciclo pela fila
/// de comandos.
/// </summary>
/// <param name="Kind">Pedido respondido.</param>
/// <param name="Success">Se deu certo.</param>
/// <param name="Reason">Motivo da falha; <see cref="RejectReason.Unknown"/> no sucesso ou em erro interno.</param>
/// <param name="Characters">Resumos dos personagens da conta, na listagem e no apagar com sucesso.</param>
/// <param name="Character">Personagem carregado, na entrada com sucesso.</param>
public sealed record CharacterOutcome(
    CharacterRequestKind Kind,
    bool Success,
    RejectReason Reason,
    IReadOnlyList<CharacterSummary>? Characters = null,
    LoadedCharacter? Character = null)
{
    /// <summary>Listagem com os resumos.</summary>
    public static CharacterOutcome Listed(IReadOnlyList<CharacterSummary> characters)
    {
        ArgumentNullException.ThrowIfNull(characters);
        return new(CharacterRequestKind.List, true, RejectReason.Unknown, Characters: characters);
    }

    /// <summary>Personagem criado.</summary>
    public static CharacterOutcome Created() => new(CharacterRequestKind.Create, true, RejectReason.Unknown);

    /// <summary>Personagem carregado para entrar no mundo.</summary>
    public static CharacterOutcome Entered(LoadedCharacter character)
    {
        ArgumentNullException.ThrowIfNull(character);
        return new(CharacterRequestKind.Enter, true, RejectReason.Unknown, Character: character);
    }

    /// <summary>Personagem apagado, com a lista atualizada da conta.</summary>
    public static CharacterOutcome Deleted(IReadOnlyList<CharacterSummary> characters)
    {
        ArgumentNullException.ThrowIfNull(characters);
        return new(CharacterRequestKind.Delete, true, RejectReason.Unknown, Characters: characters);
    }

    /// <summary>Falha com o motivo.</summary>
    public static CharacterOutcome Failed(CharacterRequestKind kind, RejectReason reason) => new(kind, false, reason);
}
