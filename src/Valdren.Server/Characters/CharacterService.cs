using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Valdren.Server.Persistence;
using Valdren.Shared;
using Valdren.Shared.ActionBar;
using Valdren.Shared.Appearance;
using Valdren.Shared.Data;
using Valdren.Shared.Items;
using Valdren.Shared.Messages;
using Valdren.Shared.Quests;
using Valdren.Shared.Stats;

namespace Valdren.Server.Characters;

/// <summary>
/// Regras dos personagens: listar, criar, apagar e carregar para entrar no mundo.
/// Assíncrono e nunca chamado na thread do ciclo.
/// </summary>
/// <remarks>
/// O limite por conta é conferido por contagem antes de inserir. Não há
/// corrida dentro da mesma conta: a conta só tem uma sessão por vez (o
/// <c>HandshakeGate</c> reserva a conta) e a sessão só tem um pedido de
/// personagem em curso. A corrida de nome entre contas diferentes é decidida
/// pelo índice único do banco. Falha do banco vira <see cref="RejectReason.Unknown"/>,
/// com log sem a string de conexão.
/// </remarks>
public sealed class CharacterService
{
    /// <summary>Nível de todo personagem novo.</summary>
    public const int StartLevel = 1;

    /// <summary>Experiência de todo personagem novo.</summary>
    public const long StartExperience = 0;

    private readonly ICharacterRepository _repository;
    private readonly CharacterSaver _saver;
    private readonly GameData _gameData;
    private readonly string _birthZoneId;
    private readonly int _birthX;
    private readonly int _birthY;
    private readonly TextWriter _log;
    private readonly Func<DateTimeOffset> _utcNow;
    private readonly CharacterReservations _reservations;
    private readonly string? _startingQuestId;

    /// <summary>Cria o serviço.</summary>
    /// <param name="repository">Repositório dos personagens.</param>
    /// <param name="saver">Gravador do ciclo: a entrada espera as gravações pendentes do personagem.</param>
    /// <param name="gameData">Dados do jogo: as classes aceitas vêm de <c>data/classes.json</c>.</param>
    /// <param name="birthZoneId">Zona em que o personagem novo nasce.</param>
    /// <param name="birthX">
    /// Coluna do tile de nascimento: o tile em frente ao NPC da missão 1 ou,
    /// sem ele, o ponto de entrada da zona inicial (ver <c>FirstAccessPoint</c>).
    /// </param>
    /// <param name="birthY">Fileira do tile de nascimento.</param>
    /// <param name="log">Onde registrar falhas do banco.</param>
    /// <param name="utcNow">Relógio de parede; padrão <see cref="DateTimeOffset.UtcNow"/>.</param>
    /// <param name="reservations">
    /// Reserva dos personagens no mundo, a mesma do <c>HandshakeGate</c>: apagar
    /// recusa personagem reservado. Nula cria uma nova.
    /// </param>
    /// <param name="startingQuestId">
    /// Missão que todo personagem novo já tem ativa, com o progresso inicial
    /// (a missão 1 da cadeia principal); <c>null</c> é nenhuma. Id que não
    /// existe em <c>data/quests.json</c> cria o personagem sem missão, com
    /// uma linha de log.
    /// </param>
    public CharacterService(
        ICharacterRepository repository,
        CharacterSaver saver,
        GameData gameData,
        string birthZoneId,
        int birthX,
        int birthY,
        TextWriter log,
        Func<DateTimeOffset>? utcNow = null,
        CharacterReservations? reservations = null,
        string? startingQuestId = null)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(saver);
        ArgumentNullException.ThrowIfNull(gameData);
        ArgumentException.ThrowIfNullOrEmpty(birthZoneId);
        ArgumentNullException.ThrowIfNull(log);

        _repository = repository;
        _saver = saver;
        _gameData = gameData;
        _birthZoneId = birthZoneId;
        _birthX = birthX;
        _birthY = birthY;
        _log = log;
        _utcNow = utcNow ?? (() => DateTimeOffset.UtcNow);
        _reservations = reservations ?? new CharacterReservations();
        _startingQuestId = startingQuestId;
    }

    /// <summary>
    /// Lista os personagens da conta (só dela), na ordem de criação, cada um
    /// com o equipamento visível (<see cref="VisibleEquipment.FromEntries"/>).
    /// O equipamento da conta inteira vem numa única consulta; equipamento
    /// salvo inválido não derruba a listagem (só a entrada no mundo o recusa).
    /// </summary>
    public async Task<CharacterOutcome> ListAsync(long accountId, CancellationToken cancellationToken = default)
    {
        try
        {
            return CharacterOutcome.Listed(await SummariesAsync(accountId, cancellationToken));
        }
        catch (Exception ex) when (IsDatabaseFailure(ex))
        {
            await LogFailureAsync("listar personagens", ex);
            return CharacterOutcome.Failed(CharacterRequestKind.List, RejectReason.Unknown);
        }
    }

    /// <summary>
    /// Apaga o personagem da conta, sem volta. Ordem das regras: nome fora de
    /// <see cref="CharacterNameRules"/> dá <see cref="RejectReason.CharacterNotFound"/>;
    /// confirmação diferente do nome (sem diferença de caixa; nula ou vazia
    /// também) dá <see cref="RejectReason.DeleteConfirmationMismatch"/>, sem
    /// consultar o banco; personagem inexistente ou de outra conta dá
    /// <see cref="RejectReason.CharacterNotFound"/>; personagem no mundo dá
    /// <see cref="RejectReason.CharacterInUse"/>. Antes de apagar, espera as
    /// gravações pendentes dele. Sucesso devolve a lista atualizada.
    /// </summary>
    public async Task<CharacterOutcome> DeleteAsync(
        long accountId, string? name, string? confirmName, CancellationToken cancellationToken = default)
    {
        const CharacterRequestKind kind = CharacterRequestKind.Delete;

        if (!CharacterNameRules.IsValid(name))
        {
            return CharacterOutcome.Failed(kind, RejectReason.CharacterNotFound);
        }

        var normalized = CharacterNameRules.Normalize(name!);
        if (string.IsNullOrEmpty(confirmName)
            || !string.Equals(CharacterNameRules.Normalize(confirmName), normalized, StringComparison.Ordinal))
        {
            return CharacterOutcome.Failed(kind, RejectReason.DeleteConfirmationMismatch);
        }

        try
        {
            var found = await _repository.FindByAccountAndNormalizedNameAsync(accountId, normalized, cancellationToken);
            if (found is null)
            {
                // Mesmo código para nome de outra conta: não revela que ele existe.
                return CharacterOutcome.Failed(kind, RejectReason.CharacterNotFound);
            }

            // Não há corrida entre esta conferência e o apagar: a conta só tem
            // uma sessão por vez, e essa sessão está com este pedido em curso,
            // então nenhum personagem da conta entra no mundo nesse meio-tempo.
            if (_reservations.IsReserved(found.Id))
            {
                return CharacterOutcome.Failed(kind, RejectReason.CharacterInUse);
            }

            // Uma gravação pendente da última saída não pode recriar dados
            // depois do apagar: espera ela terminar antes.
            await _saver.WaitForAsync(found.Id, cancellationToken);

            if (!await _repository.DeleteAsync(found.Id, cancellationToken))
            {
                return CharacterOutcome.Failed(kind, RejectReason.CharacterNotFound);
            }

            return CharacterOutcome.Deleted(await SummariesAsync(accountId, cancellationToken));
        }
        catch (Exception ex) when (IsDatabaseFailure(ex))
        {
            await LogFailureAsync("apagar personagem", ex);
            return CharacterOutcome.Failed(kind, RejectReason.Unknown);
        }
    }

    /// <summary>Resumos dos personagens da conta, com o equipamento visível e a aparência.</summary>
    private async Task<CharacterSummary[]> SummariesAsync(long accountId, CancellationToken cancellationToken)
    {
        var characters = await _repository.ListByAccountAsync(accountId, cancellationToken);
        var equipment = await _repository.LoadEquipmentByAccountAsync(accountId, cancellationToken);
        var summaries = new List<CharacterSummary>(characters.Count);
        foreach (var c in characters)
        {
            summaries.Add(new CharacterSummary(
                c.Name,
                c.ClassId,
                c.Level,
                c.ZoneId,
                VisibleEquipment.FromEntries(
                    equipment.TryGetValue(c.Id, out var entries) ? entries : [], _gameData),
                await LookOfAsync(c)));
        }

        return summaries.ToArray();
    }

    /// <summary>
    /// A aparência salva do personagem, com cada id que sumiu de
    /// <c>data/appearance.json</c> trocado pelo padrão da opção, com uma
    /// linha de log por troca. O banco não é reescrito.
    /// </summary>
    private async Task<CharacterLook> LookOfAsync(Character character)
    {
        var saved = new CharacterLook(character.GenderId, character.SkinToneId, character.HairstyleId, character.HairColorId);
        var look = CharacterLooks.Sanitize(saved, _gameData, out var replaced);
        foreach (var change in replaced)
        {
            await _log.WriteLineAsync(
                $"Aparência '{change.SavedId}' do personagem {character.Id} trocada pelo padrão: " +
                $"não existe em data/appearance.json na opção {GameDataLoader.AppearanceOptionNames[(int)change.Option]}; " +
                $"vale '{change.DefaultId}'.");
        }

        return look;
    }

    /// <summary>
    /// Cria o personagem na conta, com nível 1 e experiência 0, no ponto de
    /// nascimento, vestindo o equipamento inicial da classe (vida e mana
    /// cheias já com os bônus), com o inventário vazio, a aparência pedida,
    /// a missão inicial (se houver) já ativa com o progresso inicial e a skill
    /// inicial da classe (se houver) já aprendida, tudo numa única transação. Recusas, nesta ordem: <see cref="RejectReason.InvalidName"/>,
    /// <see cref="RejectReason.InvalidClass"/>,
    /// <see cref="RejectReason.InvalidAppearance"/> (sem consultar o banco),
    /// <see cref="RejectReason.CharacterLimitReached"/> e
    /// <see cref="RejectReason.NameInUse"/> (nome de qualquer conta, sem
    /// diferença de caixa).
    /// </summary>
    public async Task<CharacterOutcome> CreateAsync(
        long accountId,
        string? name,
        string? classId,
        CharacterLook? look,
        CancellationToken cancellationToken = default)
    {
        const CharacterRequestKind kind = CharacterRequestKind.Create;

        if (!CharacterNameRules.IsValid(name))
        {
            return CharacterOutcome.Failed(kind, RejectReason.InvalidName);
        }

        // Só ids de data/classes.json, com comparação exata: DK, vazio e nulo são inválidos.
        if (!_gameData.TryGetClass(classId, out var cls))
        {
            return CharacterOutcome.Failed(kind, RejectReason.InvalidClass);
        }

        // Cada id de data/appearance.json na opção certa, com comparação exata.
        if (!CharacterLooks.IsValid(look, _gameData))
        {
            return CharacterOutcome.Failed(kind, RejectReason.InvalidAppearance);
        }

        try
        {
            if (await _repository.CountByAccountAsync(accountId, cancellationToken) >= CharacterNameRules.MaxCharactersPerAccount)
            {
                return CharacterOutcome.Failed(kind, RejectReason.CharacterLimitReached);
            }

            // Equipamento inicial da classe, cada item no espaço do próprio slot.
            // data/classes.json já foi validado na carga; dados montados à mão
            // incoerentes recusam a criação com log, sem gravar nada.
            if (!TryStartingEquipment(cls, out var startingEquipment, out var problem))
            {
                await _log.WriteLineAsync($"Criação recusada: equipamento inicial da classe '{cls.Id}' inválido: {problem}.");
                return CharacterOutcome.Failed(kind, RejectReason.Unknown);
            }

            // Nasce cheio: vida e mana máximas do nível 1 da classe, já com os
            // bônus do equipamento inicial, gravadas explicitamente.
            var stats = StatCalculator.Compute(cls, StartLevel, [startingEquipment.TotalBonuses()]);

            var now = _utcNow();
            var character = new Character
            {
                AccountId = accountId,
                Name = name!,
                NormalizedName = CharacterNameRules.Normalize(name!),
                ClassId = classId!,
                Level = StartLevel,
                Experience = StartExperience,
                ZoneId = _birthZoneId,
                X = _birthX,
                Y = _birthY,
                CurrentHp = stats.MaxHp,
                CurrentMp = stats.MaxMp,
                GenderId = look.GenderId,
                SkinToneId = look.SkinToneId,
                HairstyleId = look.HairstyleId,
                HairColorId = look.HairColorId,
                CreatedAt = now,
                LastSeenAt = now,
            };

            var startingQuests = await StartingQuestsAsync();

            // Skill inicial da classe (data/classes.json, startingSkill): já
            // aprendida, para ir ao espaço 1 da barra; sem ela, nenhuma.
            IReadOnlyList<string> startingSkills = _gameData.StartingSkillOf(cls.Id) is { } startingSkill
                ? [startingSkill.Id]
                : [];

            return await _repository.TryAddAsync(
                    character, startingEquipment.ToEntries(), startingQuests, startingSkills, cancellationToken)
                ? CharacterOutcome.Created()
                : CharacterOutcome.Failed(kind, RejectReason.NameInUse);
        }
        catch (Exception ex) when (IsDatabaseFailure(ex))
        {
            await LogFailureAsync("criar personagem", ex);
            return CharacterOutcome.Failed(kind, RejectReason.Unknown);
        }
    }

    /// <summary>
    /// Carrega o personagem da conta para entrar no mundo. Antes de ler a
    /// posição e o inventário, espera as gravações pendentes dele (sair e
    /// entrar logo em seguida nunca lê estado velho) e marca o último acesso.
    /// Nome fora das regras, inexistente ou de outra conta:
    /// <see cref="RejectReason.CharacterNotFound"/>. Classe, nível,
    /// inventário ou equipamento salvo inválidos: <see cref="RejectReason.Unknown"/>, com log.
    /// Item do inventário ou do equipamento que não existe em
    /// <c>data/items.json</c> é descartado com uma linha de log, sem recusar a
    /// entrada; o resto é validado como antes, e a próxima gravação troca as
    /// linhas (nada é apagado do banco na entrada). Skill aprendida inexistente em <c>data/skills.json</c> ou de outra classe
    /// é descartada com uma linha de log, sem recusar a entrada. Sem a skill
    /// inicial da classe (<see cref="ClassData.StartingSkill"/>) entre as
    /// aprendidas, ela é acrescentada à lista devolvida, sem log e sem gravar
    /// no banco na entrada: a próxima cópia de salvamento a grava. Missões
    /// inexistentes em <c>data/quests.json</c> também (ver <c>docs/tecnico/missoes.md</c>).
    /// A barra de ação é lida e saneada depois das skills (ver
    /// <see cref="LoadActionBarAsync"/>); sem nenhuma linha salva, vem a barra padrão.
    /// </summary>
    public async Task<CharacterOutcome> EnterAsync(long accountId, string? name, CancellationToken cancellationToken = default)
    {
        const CharacterRequestKind kind = CharacterRequestKind.Enter;

        if (!CharacterNameRules.IsValid(name))
        {
            return CharacterOutcome.Failed(kind, RejectReason.CharacterNotFound);
        }

        var normalized = CharacterNameRules.Normalize(name!);
        try
        {
            var found = await _repository.FindByAccountAndNormalizedNameAsync(accountId, normalized, cancellationToken);
            if (found is null)
            {
                return CharacterOutcome.Failed(kind, RejectReason.CharacterNotFound);
            }

            await _saver.WaitForAsync(found.Id, cancellationToken);

            var fresh = await _repository.FindByAccountAndNormalizedNameAsync(accountId, normalized, cancellationToken);
            if (fresh is null)
            {
                return CharacterOutcome.Failed(kind, RejectReason.CharacterNotFound);
            }

            // Sem a classe em data/ ou com nível fora da base, os atributos não
            // têm como ser calculados: recusa sem motivo novo, com log.
            if (!_gameData.IsClass(fresh.ClassId) || !StatCalculator.IsValidLevel(fresh.Level))
            {
                await _log.WriteLineAsync(
                    $"Entrada recusada do personagem {fresh.Id}: classe '{fresh.ClassId}' ou nível {fresh.Level} inválidos.");
                return CharacterOutcome.Failed(kind, RejectReason.Unknown);
            }

            // Inventário lido depois das gravações pendentes, como a posição.
            // Item que não existe mais em data/items.json é descartado com uma
            // linha de log, sem recusar a entrada (tirar um item de data/ não
            // pode trancar o personagem); a próxima gravação troca as linhas.
            // Qualquer outra entrada inválida recusa a entrada: descartá-la em
            // silêncio faria a próxima gravação apagar o item do banco.
            var inventory = new List<InventoryEntry>();
            foreach (var entry in await _repository.LoadInventoryAsync(fresh.Id, cancellationToken))
            {
                if (entry is not null && !_gameData.TryGetItem(entry.ItemId, out _))
                {
                    await _log.WriteLineAsync(
                        $"Item '{entry.ItemId}' do espaço {entry.Slot} do inventário do personagem {fresh.Id} descartado: não existe em data/items.json.");
                    continue;
                }

                inventory.Add(entry!);
            }

            if (!Inventory.TryFromEntries(inventory, _gameData, out var loadedInventory, out var problem))
            {
                await _log.WriteLineAsync($"Entrada recusada do personagem {fresh.Id}: inventário inválido: {problem}.");
                return CharacterOutcome.Failed(kind, RejectReason.Unknown);
            }

            // Equipamento com a mesma regra do inventário.
            var equipment = new List<EquipmentEntry>();
            foreach (var entry in await _repository.LoadEquipmentAsync(fresh.Id, cancellationToken))
            {
                if (entry is not null && !_gameData.TryGetItem(entry.ItemId, out _))
                {
                    await _log.WriteLineAsync(
                        $"Item '{entry.ItemId}' do espaço {EquipmentSlotName(entry.Slot)} do equipamento do personagem {fresh.Id} descartado: não existe em data/items.json.");
                    continue;
                }

                equipment.Add(entry!);
            }

            if (!Equipment.TryFromEntries(equipment, _gameData, out _, out var equipmentProblem))
            {
                await _log.WriteLineAsync(
                    $"Entrada recusada do personagem {fresh.Id}: equipamento inválido: {equipmentProblem}.");
                return CharacterOutcome.Failed(kind, RejectReason.Unknown);
            }

            // Skills aprendidas: id que sumiu de data/skills.json ou de outra
            // classe é descartado com log, sem recusar a entrada (mudar data/
            // não pode trancar o personagem). A próxima gravação o apaga.
            var learned = new List<string>();
            foreach (var skillId in await _repository.LoadSkillsAsync(fresh.Id, cancellationToken))
            {
                if (_gameData.TryGetSkill(skillId, out var skill)
                    && string.Equals(skill.ClassId, fresh.ClassId, StringComparison.Ordinal))
                {
                    learned.Add(skillId);
                }
                else
                {
                    await _log.WriteLineAsync(
                        $"Skill '{skillId}' do personagem {fresh.Id} descartada: não existe em data/skills.json ou é de outra classe.");
                }
            }

            // Personagem criado antes da skill inicial (ou sem ela no banco):
            // ganha a skill inicial da classe na entrada, sem log e sem gravar
            // agora; a próxima cópia de salvamento a grava.
            if (_gameData.StartingSkillOf(fresh.ClassId) is { } startingSkill
                && string.Equals(startingSkill.ClassId, fresh.ClassId, StringComparison.Ordinal)
                && !learned.Contains(startingSkill.Id, StringComparer.Ordinal))
            {
                learned.Add(startingSkill.Id);
            }

            var actionBar = await LoadActionBarAsync(fresh.Id, fresh.ClassId, learned, cancellationToken);

            var (activeQuests, completedQuests) = await LoadQuestsAsync(fresh.Id, loadedInventory, cancellationToken);

            // Aparência: id que sumiu de data/appearance.json vira o padrão da
            // opção, com log, sem recusar a entrada.
            var look = await LookOfAsync(fresh);

            await _repository.MarkLastSeenAsync(fresh.Id, _utcNow(), cancellationToken);

            return CharacterOutcome.Entered(new LoadedCharacter(
                fresh.Id,
                fresh.Name,
                fresh.ClassId,
                fresh.Level,
                fresh.Experience,
                fresh.ZoneId,
                fresh.X,
                fresh.Y,
                fresh.CurrentHp,
                fresh.CurrentMp,
                inventory.ToArray(),
                equipment.ToArray(),
                learned.Order(StringComparer.Ordinal).ToArray(),
                activeQuests,
                completedQuests,
                look,
                actionBar.Entries,
                actionBar.HasSaved,
                fresh.Karma));
        }
        catch (Exception ex) when (IsDatabaseFailure(ex))
        {
            await LogFailureAsync("carregar personagem", ex);
            return CharacterOutcome.Failed(kind, RejectReason.Unknown);
        }
    }

    /// <summary>
    /// Carrega a barra de ação do personagem (ver <c>docs/tecnico/barra-de-acao.md</c>):
    /// entrada salva com espaço fora de 0 a 23, tipo inválido, skill
    /// inexistente, de outra classe ou não aprendida, item inexistente ou que
    /// não é consumível, ou referência repetida (fica a do menor espaço) é
    /// descartada com uma linha de log por entrada, sem recusar a entrada e
    /// sem apagar nada do banco. Sem nenhuma linha salva (personagem novo ou
    /// anterior à barra), monta a barra padrão: as aprendidas em
    /// <see cref="GameData.InBarOrder"/> a partir do espaço 0.
    /// </summary>
    private async Task<(ActionBarEntry[] Entries, bool HasSaved)> LoadActionBarAsync(
        long characterId, string classId, IReadOnlyCollection<string> learned, CancellationToken cancellationToken)
    {
        var saved = await _repository.LoadActionBarAsync(characterId, cancellationToken);
        if (saved.Count == 0)
        {
            return (ActionBar.DefaultFor(_gameData, classId, learned).ToEntries(), false);
        }

        var known = new HashSet<string>(learned, StringComparer.Ordinal);
        var bar = ActionBar.FromEntries(saved, _gameData, classId, known.Contains, out var discarded);
        foreach (var drop in discarded)
        {
            await _log.WriteLineAsync(
                $"Espaço {drop.Entry.Slot} da barra de ação do personagem {characterId} ('{drop.Entry.RefId}', tipo {(int)drop.Entry.Kind}) descartado: {DiscardText(drop.Reason)}.");
        }

        return (bar.ToEntries(), true);
    }

    /// <summary>Texto do motivo de um descarte da barra, para o log.</summary>
    private static string DiscardText(ActionBarDiscardReason reason) => reason switch
    {
        ActionBarDiscardReason.SlotOutOfRange => "espaço fora de 0 a 23",
        ActionBarDiscardReason.InvalidKind => "tipo inválido",
        ActionBarDiscardReason.UnknownSkill => "skill não existe em data/skills.json",
        ActionBarDiscardReason.WrongClass => "skill de outra classe",
        ActionBarDiscardReason.NotLearned => "skill não aprendida",
        ActionBarDiscardReason.UnknownItem => "item não existe em data/items.json",
        ActionBarDiscardReason.NotConsumable => "item não é consumível",
        ActionBarDiscardReason.DuplicateRef => "skill ou item repetido na barra",
        _ => "espaço repetido",
    };

    /// <summary>
    /// Carrega as missões do personagem: missão (ativa ou concluída) que não
    /// existe em <c>data/quests.json</c> é descartada com uma linha de log,
    /// sem recusar a entrada; ativa com tamanho de progresso diferente do
    /// número de objetivos volta a zero, com log; os valores ficam entre 0 e
    /// a quantidade pedida e o <c>coletar</c> é recalculado pelo inventário.
    /// </summary>
    private async Task<(QuestProgressEntry[] Active, string[] Completed)> LoadQuestsAsync(
        long characterId, Inventory inventory, CancellationToken cancellationToken)
    {
        var saved = await _repository.LoadQuestsAsync(characterId, cancellationToken);
        var active = new List<QuestProgressEntry>();
        foreach (var entry in saved.Active)
        {
            if (!_gameData.TryGetQuest(entry.QuestId, out var quest))
            {
                await _log.WriteLineAsync(
                    $"Missão ativa '{entry.QuestId}' do personagem {characterId} descartada: não existe em data/quests.json.");
                continue;
            }

            var progress = QuestRules.Normalize(quest, entry.Progress ?? [], inventory.CountOf, out var reset);
            if (reset)
            {
                await _log.WriteLineAsync(
                    $"Progresso da missão '{quest.Id}' do personagem {characterId} voltou a zero: " +
                    $"{(entry.Progress ?? []).Count} valores para {quest.Objectives.Count} objetivos.");
            }

            active.Add(new QuestProgressEntry(quest.Id, progress));
        }

        var completed = new List<string>();
        foreach (var questId in saved.Completed)
        {
            if (_gameData.TryGetQuest(questId, out _))
            {
                completed.Add(questId);
            }
            else
            {
                await _log.WriteLineAsync(
                    $"Missão concluída '{questId}' do personagem {characterId} descartada: não existe em data/quests.json.");
            }
        }

        return (
            active.OrderBy(q => q.QuestId, StringComparer.Ordinal).ToArray(),
            completed.Order(StringComparer.Ordinal).ToArray());
    }

    /// <summary>
    /// Missões ativas do personagem novo: a missão inicial com o progresso
    /// inicial (inventário vazio, então zero em cada objetivo); vazia sem
    /// missão inicial ou com id que não existe em <c>data/quests.json</c>
    /// (com uma linha de log).
    /// </summary>
    private async Task<IReadOnlyList<QuestProgressEntry>> StartingQuestsAsync()
    {
        if (_startingQuestId is null)
        {
            return [];
        }

        if (!_gameData.TryGetQuest(_startingQuestId, out var quest))
        {
            await _log.WriteLineAsync(
                $"Missão inicial '{_startingQuestId}' não existe em data/quests.json; o personagem é criado sem missão ativa.");
            return [];
        }

        return [new QuestProgressEntry(quest.Id, QuestRules.InitialProgress(quest, _ => 0))];
    }

    /// <summary>Monta o equipamento inicial da classe (<see cref="ClassData.StartingEquipment"/>).</summary>
    private bool TryStartingEquipment(
        ClassData cls,
        [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out Equipment? equipment,
        [System.Diagnostics.CodeAnalysis.NotNullWhen(false)] out string? problem)
    {
        var entries = new List<EquipmentEntry>();
        foreach (var itemId in cls.StartingEquipment ?? [])
        {
            if (!_gameData.TryGetItem(itemId, out var item) || item.Equipment is null)
            {
                equipment = null;
                problem = $"item '{itemId}' não existe ou não é equipamento";
                return false;
            }

            entries.Add(new EquipmentEntry(item.Equipment.Slot, item.Id));
        }

        return Equipment.TryFromEntries(entries, _gameData, out equipment, out problem);
    }

    /// <summary>
    /// Nome do espaço de equipamento como nas mensagens de <see cref="Equipment"/>
    /// (por exemplo <c>torso</c>); fora do intervalo, o número.
    /// </summary>
    private static string EquipmentSlotName(EquipmentSlot slot) =>
        (int)slot >= 0 && (int)slot < GameDataLoader.EquipmentSlotNames.Count
            ? GameDataLoader.EquipmentSlotNames[(int)slot]
            : ((int)slot).ToString(System.Globalization.CultureInfo.InvariantCulture);

    private static bool IsDatabaseFailure(Exception ex) =>
        ex is DbException or DbUpdateException or InvalidOperationException or TimeoutException;

    private Task LogFailureAsync(string action, Exception ex) =>
        // Tipo e mensagem do erro: as do Npgsql e do EF Core não trazem a senha da conexão.
        _log.WriteLineAsync($"Falha no banco ao {action}: {ex.GetType().Name}: {ex.Message}");
}
