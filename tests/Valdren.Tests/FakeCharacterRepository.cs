using Valdren.Server.Characters;
using Valdren.Server.Persistence;
using Valdren.Shared.ActionBar;
using Valdren.Shared.Items;
using Valdren.Shared.Quests;

namespace Valdren.Tests;

/// <summary>
/// Repositório de personagens em memória, para os testes sem banco. A
/// unicidade é pelo <see cref="Character.NormalizedName"/>, como o índice
/// único do banco. Guarda cópias, como o banco: mudar um objeto devolvido não
/// muda o que está gravado.
/// </summary>
public sealed class FakeCharacterRepository : ICharacterRepository
{
    private readonly Dictionary<long, Character> _byId = new();
    private readonly Dictionary<long, InventoryEntry[]> _inventories = new();
    private readonly Dictionary<long, EquipmentEntry[]> _equipment = new();
    private readonly Dictionary<long, string[]> _skills = new();
    private readonly Dictionary<long, SavedQuests> _quests = new();
    private readonly Dictionary<long, ActionBarEntry[]> _actionBars = new();
    private readonly object _lock = new();
    private long _nextId = 1;
    private int _savesRunning;

    /// <summary>Se definido, toda operação lança esta exceção (falha do banco).</summary>
    public Exception? FailWith { get; set; }

    /// <summary>
    /// Se definido, cada gravação de cópia espera esta tarefa antes de gravar
    /// (simula um banco lento).
    /// </summary>
    public Func<CharacterSnapshot, Task>? BeforeSave { get; set; }

    /// <summary>Cópias gravadas, em ordem.</summary>
    public List<CharacterSnapshot> Saved { get; } = [];

    /// <summary>Maior número de gravações rodando ao mesmo tempo.</summary>
    public int MaxConcurrentSaves { get; private set; }

    /// <summary>Personagens gravados (cópias).</summary>
    public IReadOnlyList<Character> Characters
    {
        get
        {
            lock (_lock)
            {
                return _byId.Values.Select(Copy).ToList();
            }
        }
    }

    public Task<IReadOnlyList<Character>> ListByAccountAsync(long accountId, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            ThrowIfFailing();
            IReadOnlyList<Character> list = _byId.Values
                .Where(c => c.AccountId == accountId)
                .OrderBy(c => c.Id)
                .Select(Copy)
                .ToList();
            return Task.FromResult(list);
        }
    }

    public Task<int> CountByAccountAsync(long accountId, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            ThrowIfFailing();
            return Task.FromResult(_byId.Values.Count(c => c.AccountId == accountId));
        }
    }

    /// <summary>Grava o personagem sem equipamento, missão nem skill (atalho dos testes).</summary>
    public Task<bool> TryAddAsync(Character character, CancellationToken cancellationToken) =>
        TryAddAsync(character, [], [], [], cancellationToken);

    public Task<bool> TryAddAsync(
        Character character,
        IReadOnlyList<EquipmentEntry> equipment,
        IReadOnlyList<QuestProgressEntry> activeQuests,
        IReadOnlyList<string> learnedSkills,
        CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            ThrowIfFailing();
            if (_byId.Values.Any(c => c.NormalizedName == character.NormalizedName))
            {
                return Task.FromResult(false);
            }

            character.Id = _nextId++;
            _byId.Add(character.Id, Copy(character));
            _equipment[character.Id] = equipment.ToArray();
            if (activeQuests.Count > 0)
            {
                _quests[character.Id] = new SavedQuests(
                    activeQuests.Select(q => new QuestProgressEntry(q.QuestId, q.Progress.ToArray())).ToArray(),
                    []);
            }

            if (learnedSkills.Count > 0)
            {
                _skills[character.Id] = learnedSkills.Distinct(StringComparer.Ordinal).ToArray();
            }

            return Task.FromResult(true);
        }
    }

    public Task<Character?> FindByAccountAndNormalizedNameAsync(
        long accountId, string normalizedName, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            ThrowIfFailing();
            var found = _byId.Values.SingleOrDefault(c => c.AccountId == accountId && c.NormalizedName == normalizedName);
            return Task.FromResult(found is null ? null : Copy(found));
        }
    }

    public async Task<bool> SaveSnapshotAsync(CharacterSnapshot snapshot, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            _savesRunning++;
            MaxConcurrentSaves = Math.Max(MaxConcurrentSaves, _savesRunning);
        }

        try
        {
            if (BeforeSave is { } wait)
            {
                await wait(snapshot);
            }

            lock (_lock)
            {
                ThrowIfFailing();
                Saved.Add(snapshot);
                if (!_byId.ContainsKey(snapshot.CharacterId))
                {
                    return false;
                }

                Apply(snapshot);
                return true;
            }
        }
        finally
        {
            lock (_lock)
            {
                _savesRunning--;
            }
        }
    }

    /// <summary>Grupos gravados pela gravação conjunta, em ordem (as cópias também entram em <see cref="Saved"/>).</summary>
    public List<IReadOnlyList<CharacterSnapshot>> SavedTogether { get; } = [];

    /// <summary>Quantas chamadas de gravação conjunta chegaram (inclusive as que falharam).</summary>
    public int SaveTogetherCalls { get; private set; }

    /// <summary>
    /// Gravação conjunta: uma gravação lógica. O <see cref="BeforeSave"/> é
    /// chamado uma vez por cópia do grupo, em ordem de id; a chamada conta uma
    /// vez em <see cref="MaxConcurrentSaves"/>; o <see cref="FailWith"/>
    /// derruba o grupo inteiro sem gravar nada; personagem inexistente devolve
    /// <c>false</c> sem gravar nenhum.
    /// </summary>
    public async Task<bool> SaveSnapshotsAsync(IReadOnlyList<CharacterSnapshot> snapshots, CancellationToken cancellationToken)
    {
        var ordered = snapshots.OrderBy(s => s.CharacterId).ToArray();
        lock (_lock)
        {
            SaveTogetherCalls++;
            _savesRunning++;
            MaxConcurrentSaves = Math.Max(MaxConcurrentSaves, _savesRunning);
        }

        try
        {
            if (BeforeSave is { } wait)
            {
                foreach (var snapshot in ordered)
                {
                    await wait(snapshot);
                }
            }

            lock (_lock)
            {
                ThrowIfFailing();
                if (ordered.Any(s => !_byId.ContainsKey(s.CharacterId)))
                {
                    return false;
                }

                foreach (var snapshot in ordered)
                {
                    Apply(snapshot);
                }

                Saved.AddRange(ordered);
                SavedTogether.Add(ordered);
                return true;
            }
        }
        finally
        {
            lock (_lock)
            {
                _savesRunning--;
            }
        }
    }

    /// <summary>Aplica a cópia às tabelas em memória. Chamar com a trava.</summary>
    private void Apply(CharacterSnapshot snapshot)
    {
        var character = _byId[snapshot.CharacterId];
        character.ZoneId = snapshot.ZoneId;
        character.X = snapshot.X;
        character.Y = snapshot.Y;
        character.Level = snapshot.Level;
        character.Experience = snapshot.Experience;
        character.CurrentHp = snapshot.CurrentHp;
        character.CurrentMp = snapshot.CurrentMp;
        character.LastSeenAt = snapshot.TakenAt;
        _inventories[snapshot.CharacterId] = snapshot.Inventory.ToArray();
        _equipment[snapshot.CharacterId] = snapshot.Equipment.ToArray();
        _skills[snapshot.CharacterId] = snapshot.LearnedSkillsOrEmpty.ToArray();
        _quests[snapshot.CharacterId] = new SavedQuests(
            snapshot.ActiveQuestsOrEmpty.Select(q => new QuestProgressEntry(q.QuestId, q.Progress.ToArray())).ToArray(),
            snapshot.CompletedQuestsOrEmpty.ToArray());
        _actionBars[snapshot.CharacterId] = snapshot.ActionBarOrEmpty.ToArray();
    }

    public Task<IReadOnlyList<InventoryEntry>> LoadInventoryAsync(long characterId, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            ThrowIfFailing();
            IReadOnlyList<InventoryEntry> entries = _inventories.TryGetValue(characterId, out var saved)
                ? saved.OrderBy(e => e.Slot).ToArray()
                : [];
            return Task.FromResult(entries);
        }
    }

    /// <summary>Troca o inventário gravado do personagem (cópia), sem passar pela gravação.</summary>
    public void SetInventory(long characterId, params InventoryEntry[] entries)
    {
        lock (_lock)
        {
            _inventories[characterId] = entries.ToArray();
        }
    }

    /// <summary>Inventário gravado do personagem (cópia); vazio se nunca gravado.</summary>
    public IReadOnlyList<InventoryEntry> InventoryOf(long characterId)
    {
        lock (_lock)
        {
            return _inventories.TryGetValue(characterId, out var saved) ? saved.ToArray() : [];
        }
    }

    public Task<IReadOnlyList<EquipmentEntry>> LoadEquipmentAsync(long characterId, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            ThrowIfFailing();
            EquipmentQueries++;
            IReadOnlyList<EquipmentEntry> entries = _equipment.TryGetValue(characterId, out var saved)
                ? saved.OrderBy(e => e.Slot).ToArray()
                : [];
            return Task.FromResult(entries);
        }
    }

    /// <summary>Troca o equipamento gravado do personagem (cópia), sem passar pela gravação.</summary>
    public void SetEquipment(long characterId, params EquipmentEntry[] entries)
    {
        lock (_lock)
        {
            _equipment[characterId] = entries.ToArray();
        }
    }

    /// <summary>Equipamento gravado do personagem (cópia); vazio se nunca gravado.</summary>
    public IReadOnlyList<EquipmentEntry> EquipmentOf(long characterId)
    {
        lock (_lock)
        {
            return _equipment.TryGetValue(characterId, out var saved) ? saved.ToArray() : [];
        }
    }

    public Task<IReadOnlyList<string>> LoadSkillsAsync(long characterId, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            ThrowIfFailing();
            IReadOnlyList<string> ids = _skills.TryGetValue(characterId, out var saved)
                ? saved.Order(StringComparer.Ordinal).ToArray()
                : [];
            return Task.FromResult(ids);
        }
    }

    /// <summary>Troca as skills aprendidas gravadas do personagem, sem passar pela gravação.</summary>
    public void SetSkills(long characterId, params string[] skillIds)
    {
        lock (_lock)
        {
            _skills[characterId] = skillIds.ToArray();
        }
    }

    /// <summary>Skills aprendidas gravadas do personagem (cópia); vazio se nunca gravado.</summary>
    public IReadOnlyList<string> SkillsOf(long characterId)
    {
        lock (_lock)
        {
            return _skills.TryGetValue(characterId, out var saved) ? saved.ToArray() : [];
        }
    }

    public Task<IReadOnlyList<ActionBarEntry>> LoadActionBarAsync(long characterId, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            ThrowIfFailing();
            IReadOnlyList<ActionBarEntry> entries = _actionBars.TryGetValue(characterId, out var saved)
                ? saved.OrderBy(e => e.Slot).ToArray()
                : [];
            return Task.FromResult(entries);
        }
    }

    /// <summary>Troca a barra de ação gravada do personagem (cópia), sem passar pela gravação.</summary>
    public void SetActionBar(long characterId, params ActionBarEntry[] entries)
    {
        lock (_lock)
        {
            _actionBars[characterId] = entries.ToArray();
        }
    }

    /// <summary>Barra de ação gravada do personagem (cópia); vazia se nunca gravada.</summary>
    public IReadOnlyList<ActionBarEntry> ActionBarOf(long characterId)
    {
        lock (_lock)
        {
            return _actionBars.TryGetValue(characterId, out var saved) ? saved.ToArray() : [];
        }
    }

    public Task<SavedQuests> LoadQuestsAsync(long characterId, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            ThrowIfFailing();
            if (!_quests.TryGetValue(characterId, out var saved))
            {
                return Task.FromResult(SavedQuests.None);
            }

            return Task.FromResult(new SavedQuests(
                saved.Active
                    .OrderBy(q => q.QuestId, StringComparer.Ordinal)
                    .Select(q => new QuestProgressEntry(q.QuestId, q.Progress.ToArray()))
                    .ToArray(),
                saved.Completed.Order(StringComparer.Ordinal).ToArray()));
        }
    }

    /// <summary>Troca as missões gravadas do personagem, sem passar pela gravação.</summary>
    public void SetQuests(long characterId, IEnumerable<QuestProgressEntry> active, params string[] completed)
    {
        lock (_lock)
        {
            _quests[characterId] = new SavedQuests(active.ToArray(), completed.ToArray());
        }
    }

    /// <summary>Missões gravadas do personagem (cópia); nenhuma se nunca gravado.</summary>
    public SavedQuests QuestsOf(long characterId)
    {
        lock (_lock)
        {
            return _quests.TryGetValue(characterId, out var saved) ? saved : SavedQuests.None;
        }
    }

    /// <summary>
    /// Troca a aparência gravada do personagem, sem passar pela criação (por
    /// exemplo, para simular um id que sumiu de <c>data/appearance.json</c>).
    /// </summary>
    public void SetLook(long characterId, string genderId, string skinToneId, string hairstyleId, string hairColorId)
    {
        lock (_lock)
        {
            var character = _byId[characterId];
            character.GenderId = genderId;
            character.SkinToneId = skinToneId;
            character.HairstyleId = hairstyleId;
            character.HairColorId = hairColorId;
        }
    }

    /// <summary>Quantas vezes o equipamento da conta inteira foi consultado.</summary>
    public int EquipmentByAccountQueries { get; private set; }

    /// <summary>Quantas vezes o equipamento de um só personagem foi consultado.</summary>
    public int EquipmentQueries { get; private set; }

    /// <summary>Ids dos personagens apagados, em ordem.</summary>
    public List<long> Deleted { get; } = [];

    public Task<IReadOnlyDictionary<long, IReadOnlyList<EquipmentEntry>>> LoadEquipmentByAccountAsync(
        long accountId, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            ThrowIfFailing();
            EquipmentByAccountQueries++;
            IReadOnlyDictionary<long, IReadOnlyList<EquipmentEntry>> result = _byId.Values
                .Where(c => c.AccountId == accountId
                    && _equipment.TryGetValue(c.Id, out var saved) && saved.Length > 0)
                .ToDictionary(
                    c => c.Id,
                    c => (IReadOnlyList<EquipmentEntry>)_equipment[c.Id].OrderBy(e => e.Slot).ToArray());
            return Task.FromResult(result);
        }
    }

    public Task<bool> DeleteAsync(long characterId, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            ThrowIfFailing();
            if (!_byId.Remove(characterId))
            {
                return Task.FromResult(false);
            }

            // Como a cascata do banco: as linhas filhas saem junto.
            _inventories.Remove(characterId);
            _equipment.Remove(characterId);
            _skills.Remove(characterId);
            _quests.Remove(characterId);
            _actionBars.Remove(characterId);
            Deleted.Add(characterId);
            return Task.FromResult(true);
        }
    }

    public Task MarkLastSeenAsync(long characterId, DateTimeOffset at, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            ThrowIfFailing();
            if (_byId.TryGetValue(characterId, out var character))
            {
                character.LastSeenAt = at;
            }

            return Task.CompletedTask;
        }
    }

    private void ThrowIfFailing()
    {
        if (FailWith is not null)
        {
            throw FailWith;
        }
    }

    private static Character Copy(Character c) => new()
    {
        Id = c.Id,
        AccountId = c.AccountId,
        Name = c.Name,
        NormalizedName = c.NormalizedName,
        ClassId = c.ClassId,
        Level = c.Level,
        Experience = c.Experience,
        ZoneId = c.ZoneId,
        X = c.X,
        Y = c.Y,
        CurrentHp = c.CurrentHp,
        CurrentMp = c.CurrentMp,
        GenderId = c.GenderId,
        SkinToneId = c.SkinToneId,
        HairstyleId = c.HairstyleId,
        HairColorId = c.HairColorId,
        CreatedAt = c.CreatedAt,
        LastSeenAt = c.LastSeenAt,
    };
}
