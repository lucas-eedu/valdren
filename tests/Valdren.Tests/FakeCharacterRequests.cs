using Valdren.Server.Characters;
using Valdren.Server.Network;
using Valdren.Shared;
using Valdren.Shared.Items;
using Valdren.Shared.Messages;
using Valdren.Shared.Quests;

namespace Valdren.Tests;

/// <summary>Pedido de personagem registrado pelo <see cref="FakeCharacterRequests"/>.</summary>
public sealed record CharacterRequestRecord(
    long SessionId, CharacterRequestKind Kind, long AccountId, string? Name = null, string? ClassId = null);

/// <summary>
/// Pedidos de personagem falsos. Sem fila, só registra os pedidos (o
/// resultado nunca chega sozinho). Com fila, responde na hora, escrevendo o
/// resultado na fila, como um serviço em memória: cria qualquer personagem
/// válido (nome único sem diferença de caixa), lista os da conta e entra com
/// eles na posição guardada (padrão: zona <see cref="DefaultZoneId"/> no tile
/// <see cref="DefaultX"/>, <see cref="DefaultY"/>).
/// </summary>
public sealed class FakeCharacterRequests : ICharacterRequests
{
    /// <summary>Zona de nascimento padrão.</summary>
    public const string DefaultZoneId = "zona-de-teste";

    /// <summary>Coluna de nascimento padrão.</summary>
    public const int DefaultX = 3;

    /// <summary>Fileira de nascimento padrão.</summary>
    public const int DefaultY = 3;

    private readonly CommandQueue? _autoComplete;
    private readonly List<(long AccountId, LoadedCharacter Character)> _characters = [];

    public FakeCharacterRequests(CommandQueue? autoComplete = null)
    {
        _autoComplete = autoComplete;
    }

    public List<CharacterRequestRecord> Requests { get; } = [];

    /// <summary>
    /// Cria o personagem direto, sem pedido; devolve o id. Padrão: DK nível 1,
    /// vida e mana nulas (cheias), inventário vazio, nada equipado, nenhuma skill aprendida e nenhuma missão.
    /// </summary>
    public long Seed(
        long accountId,
        string name,
        string zoneId = DefaultZoneId,
        int x = DefaultX,
        int y = DefaultY,
        int? currentHp = null,
        int? currentMp = null,
        string classId = "dk",
        int level = 1,
        IReadOnlyList<InventoryEntry>? inventory = null,
        IReadOnlyList<EquipmentEntry>? equipment = null,
        IReadOnlyList<string>? learnedSkills = null,
        IReadOnlyList<QuestProgressEntry>? activeQuests = null,
        IReadOnlyList<string>? completedQuests = null)
    {
        var id = _characters.Count + 1;
        _characters.Add((
            accountId,
            new LoadedCharacter(
                id,
                name,
                classId,
                level,
                0,
                zoneId,
                x,
                y,
                currentHp,
                currentMp,
                inventory,
                equipment,
                learnedSkills,
                activeQuests,
                completedQuests)));
        return id;
    }

    public void BeginList(long sessionId, long accountId)
    {
        Requests.Add(new CharacterRequestRecord(sessionId, CharacterRequestKind.List, accountId));
        Complete(sessionId, CharacterOutcome.Listed(_characters
            .Where(c => c.AccountId == accountId)
            .Select(c => new CharacterSummary(c.Character.Name, c.Character.ClassId, c.Character.Level, c.Character.ZoneId))
            .ToArray()));
    }

    public void BeginCreate(long sessionId, long accountId, string name, string classId)
    {
        Requests.Add(new CharacterRequestRecord(sessionId, CharacterRequestKind.Create, accountId, name, classId));
        if (_autoComplete is null)
        {
            return;
        }

        CharacterOutcome outcome;
        if (!CharacterNameRules.IsValid(name))
        {
            outcome = CharacterOutcome.Failed(CharacterRequestKind.Create, RejectReason.InvalidName);
        }
        else if (!TestGameData.Real.IsClass(classId))
        {
            outcome = CharacterOutcome.Failed(CharacterRequestKind.Create, RejectReason.InvalidClass);
        }
        else if (Find(name) is not null)
        {
            outcome = CharacterOutcome.Failed(CharacterRequestKind.Create, RejectReason.NameInUse);
        }
        else
        {
            Seed(accountId, name);
            outcome = CharacterOutcome.Created();
        }

        Complete(sessionId, outcome);
    }

    public void BeginEnter(long sessionId, long accountId, string name)
    {
        Requests.Add(new CharacterRequestRecord(sessionId, CharacterRequestKind.Enter, accountId, name));
        var found = Find(name);
        Complete(sessionId, found is { } f && f.AccountId == accountId
            ? CharacterOutcome.Entered(f.Character)
            : CharacterOutcome.Failed(CharacterRequestKind.Enter, RejectReason.CharacterNotFound));
    }

    private (long AccountId, LoadedCharacter Character)? Find(string? name)
    {
        foreach (var entry in _characters)
        {
            if (string.Equals(entry.Character.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                return entry;
            }
        }

        return null;
    }

    private void Complete(long sessionId, CharacterOutcome outcome)
    {
        _autoComplete?.TryWrite(IncomingCommand.CharacterCompleted(sessionId, outcome));
    }
}
