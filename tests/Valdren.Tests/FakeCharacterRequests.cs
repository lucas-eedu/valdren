using Valdren.Server.Characters;
using Valdren.Server.Network;
using Valdren.Shared;
using Valdren.Shared.ActionBar;
using Valdren.Shared.Appearance;
using Valdren.Shared.Items;
using Valdren.Shared.Messages;
using Valdren.Shared.Quests;

namespace Valdren.Tests;

/// <summary>Pedido de personagem registrado pelo <see cref="FakeCharacterRequests"/>.</summary>
public sealed record CharacterRequestRecord(
    long SessionId,
    CharacterRequestKind Kind,
    long AccountId,
    string? Name = null,
    string? ClassId = null,
    CharacterLook? Look = null);

/// <summary>
/// Pedidos de personagem falsos. Sem fila, só registra os pedidos (o
/// resultado nunca chega sozinho). Com fila, responde na hora, escrevendo o
/// resultado na fila, como um serviço em memória: cria qualquer personagem
/// válido (nome único sem diferença de caixa), lista os da conta (com o
/// equipamento visível), apaga com as regras do serviço e entra com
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
    private long _lastId;

    public FakeCharacterRequests(CommandQueue? autoComplete = null)
    {
        _autoComplete = autoComplete;
    }

    public List<CharacterRequestRecord> Requests { get; } = [];

    /// <summary>
    /// Cria o personagem direto, sem pedido; devolve o id. Padrão: DK nível 1,
    /// vida e mana nulas (cheias), inventário vazio, nada equipado, nenhuma skill aprendida e nenhuma missão.
    /// Barra de ação nula = sem nenhuma linha salva (a entrada monta a padrão).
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
        IReadOnlyList<string>? completedQuests = null,
        CharacterLook? look = null,
        IReadOnlyList<ActionBarEntry>? actionBar = null)
    {
        // Contador próprio: depois de apagar, a contagem repetiria um id.
        var id = ++_lastId;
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
                completedQuests,
                look ?? CharacterLookDefaults.Look,
                actionBar,
                HasSavedActionBar: actionBar is not null)));
        return id;
    }

    public void BeginList(long sessionId, long accountId)
    {
        Requests.Add(new CharacterRequestRecord(sessionId, CharacterRequestKind.List, accountId));
        Complete(sessionId, CharacterOutcome.Listed(Summaries(accountId)));
    }

    /// <summary>
    /// Apaga da própria lista com as regras do serviço: nome válido, confirmação
    /// igual sem diferença de caixa, personagem da conta. A reserva de
    /// personagem no mundo não se aplica aqui.
    /// </summary>
    public void BeginDelete(long sessionId, long accountId, string name, string confirmName)
    {
        Requests.Add(new CharacterRequestRecord(sessionId, CharacterRequestKind.Delete, accountId, name));
        CharacterOutcome outcome;
        if (!CharacterNameRules.IsValid(name))
        {
            outcome = CharacterOutcome.Failed(CharacterRequestKind.Delete, RejectReason.CharacterNotFound);
        }
        else if (string.IsNullOrEmpty(confirmName)
                 || !string.Equals(
                     CharacterNameRules.Normalize(confirmName), CharacterNameRules.Normalize(name), StringComparison.Ordinal))
        {
            outcome = CharacterOutcome.Failed(CharacterRequestKind.Delete, RejectReason.DeleteConfirmationMismatch);
        }
        else if (Find(name) is not { } found || found.AccountId != accountId)
        {
            outcome = CharacterOutcome.Failed(CharacterRequestKind.Delete, RejectReason.CharacterNotFound);
        }
        else
        {
            _characters.Remove(found);
            outcome = CharacterOutcome.Deleted(Summaries(accountId));
        }

        Complete(sessionId, outcome);
    }

    private CharacterSummary[] Summaries(long accountId) =>
        _characters
            .Where(c => c.AccountId == accountId)
            .Select(c => new CharacterSummary(
                c.Character.Name,
                c.Character.ClassId,
                c.Character.Level,
                c.Character.ZoneId,
                VisibleEquipment.FromEntries(c.Character.Equipment ?? [], TestGameData.Real),
                CharacterLooks.Sanitize(c.Character.Look, TestGameData.Real, out _)))
            .ToArray();

    public void BeginCreate(long sessionId, long accountId, string name, string classId, CharacterLook? look)
    {
        Requests.Add(new CharacterRequestRecord(sessionId, CharacterRequestKind.Create, accountId, name, classId, look));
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
        else if (!CharacterLooks.IsValid(look, TestGameData.Real))
        {
            outcome = CharacterOutcome.Failed(CharacterRequestKind.Create, RejectReason.InvalidAppearance);
        }
        else if (Find(name) is not null)
        {
            outcome = CharacterOutcome.Failed(CharacterRequestKind.Create, RejectReason.NameInUse);
        }
        else
        {
            Seed(accountId, name, look: look);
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
