using Valdren.Server.Persistence;
using Valdren.Shared.ActionBar;
using Valdren.Shared.Items;
using Valdren.Shared.Quests;

namespace Valdren.Server.Characters;

/// <summary>Missões salvas de um personagem, como estão no banco.</summary>
/// <param name="Active">Ativas com o progresso, em ordem ordinal de id.</param>
/// <param name="Completed">Ids das concluídas, em ordem ordinal.</param>
public sealed record SavedQuests(IReadOnlyList<QuestProgressEntry> Active, IReadOnlyList<string> Completed)
{
    /// <summary>Nenhuma missão.</summary>
    public static SavedQuests None { get; } = new([], []);
}

/// <summary>
/// Acesso aos personagens no banco. Nunca chamado na thread do ciclo.
/// </summary>
public interface ICharacterRepository
{
    /// <summary>Personagens da conta, na ordem de criação (id crescente).</summary>
    Task<IReadOnlyList<Character>> ListByAccountAsync(long accountId, CancellationToken cancellationToken);

    /// <summary>Quantidade de personagens da conta.</summary>
    Task<int> CountByAccountAsync(long accountId, CancellationToken cancellationToken);

    /// <summary>
    /// Grava o personagem novo, o equipamento inicial, as missões ativas
    /// iniciais e as skills aprendidas iniciais numa única transação e
    /// preenche o <see cref="Character.Id"/>. Qualquer erro desfaz tudo.
    /// </summary>
    /// <param name="character">Personagem novo.</param>
    /// <param name="equipment">Equipamento inicial (espaços ocupados); vazio é nenhum.</param>
    /// <param name="activeQuests">Missões ativas iniciais, com o progresso; vazia é nenhuma.</param>
    /// <param name="learnedSkills">
    /// Ids das skills aprendidas iniciais (a skill inicial da classe); vazia é nenhuma.
    /// </param>
    /// <param name="cancellationToken">Cancelamento.</param>
    /// <returns><c>false</c> se o nome normalizado já existe (índice único); nada é gravado.</returns>
    Task<bool> TryAddAsync(
        Character character,
        IReadOnlyList<EquipmentEntry> equipment,
        IReadOnlyList<QuestProgressEntry> activeQuests,
        IReadOnlyList<string> learnedSkills,
        CancellationToken cancellationToken);

    /// <summary>Acha o personagem da conta pelo nome normalizado.</summary>
    /// <returns><c>null</c> se não existe ou é de outra conta.</returns>
    Task<Character?> FindByAccountAndNormalizedNameAsync(
        long accountId, string normalizedName, CancellationToken cancellationToken);

    /// <summary>
    /// Grava a cópia numa única transação: zona, tile, nível, experiência,
    /// vida e mana atuais e último acesso (<see cref="CharacterSnapshot.TakenAt"/>),
    /// pelo id, e troca o inventário, o equipamento, as skills aprendidas, as missões (ativas e concluídas) e a barra de ação inteiros pelos da cópia.
    /// Qualquer erro desfaz tudo (nada fica gravado pela metade) e sobe para quem chamou.
    /// </summary>
    /// <returns><c>false</c> se o personagem não existe (nada é gravado).</returns>
    Task<bool> SaveSnapshotAsync(CharacterSnapshot snapshot, CancellationToken cancellationToken);

    /// <summary>
    /// Gravação conjunta (troca entre jogadores): grava todas as cópias numa
    /// única transação, em ordem crescente de <see cref="CharacterSnapshot.CharacterId"/>,
    /// com as mesmas tabelas de <see cref="SaveSnapshotAsync"/>. Qualquer erro
    /// desfaz tudo e sobe para quem chamou.
    /// </summary>
    /// <returns><c>false</c> se algum personagem não existe (nada é gravado de nenhum).</returns>
    Task<bool> SaveSnapshotsAsync(IReadOnlyList<CharacterSnapshot> snapshots, CancellationToken cancellationToken);

    /// <summary>Ids das skills aprendidas do personagem, em ordem ordinal.</summary>
    Task<IReadOnlyList<string>> LoadSkillsAsync(long characterId, CancellationToken cancellationToken);

    /// <summary>
    /// Missões do personagem: as ativas com o progresso e os ids das
    /// concluídas, cada lista em ordem ordinal de id.
    /// </summary>
    Task<SavedQuests> LoadQuestsAsync(long characterId, CancellationToken cancellationToken);

    /// <summary>
    /// Linhas salvas da barra de ação do personagem, em ordem de espaço, como
    /// estão no banco (sem saneamento); vazia sem nenhuma linha.
    /// </summary>
    Task<IReadOnlyList<ActionBarEntry>> LoadActionBarAsync(long characterId, CancellationToken cancellationToken);

    /// <summary>Espaços ocupados do inventário do personagem, em ordem de espaço.</summary>
    Task<IReadOnlyList<InventoryEntry>> LoadInventoryAsync(long characterId, CancellationToken cancellationToken);

    /// <summary>Espaços ocupados do equipamento do personagem, em ordem de espaço.</summary>
    Task<IReadOnlyList<EquipmentEntry>> LoadEquipmentAsync(long characterId, CancellationToken cancellationToken);

    /// <summary>
    /// Equipamento salvo de todos os personagens da conta, numa única
    /// consulta: a chave é o id do personagem, e personagem sem nada equipado
    /// não aparece. Cada lista vem em ordem de espaço.
    /// </summary>
    Task<IReadOnlyDictionary<long, IReadOnlyList<EquipmentEntry>>> LoadEquipmentByAccountAsync(
        long accountId, CancellationToken cancellationToken);

    /// <summary>Marca o último acesso do personagem.</summary>
    Task MarkLastSeenAsync(long characterId, DateTimeOffset at, CancellationToken cancellationToken);

    /// <summary>
    /// Apaga o personagem pelo id. Inventário, equipamento, skills, missões
    /// (ativas e concluídas) e a barra de ação saem junto, pela cascata do banco.
    /// </summary>
    /// <returns><c>false</c> se o personagem não existia.</returns>
    Task<bool> DeleteAsync(long characterId, CancellationToken cancellationToken);
}
