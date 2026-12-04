using Valdren.Shared.Data;
using Valdren.Shared.Messages;
using Valdren.Shared.World;

namespace Valdren.Server.World;

/// <summary>
/// Leitura do diálogo aberto de um jogador, para testes e ferramentas.
/// </summary>
/// <param name="NpcEntityId">Id da entidade do NPC.</param>
/// <param name="NodeId">Id do nó mostrado (de <c>data/dialogs.json</c>).</param>
/// <param name="VisibleChoices">Índice original de cada escolha visível, na ordem mostrada.</param>
public readonly record struct OpenDialogInfo(int NpcEntityId, string NodeId, IReadOnlyList<int> VisibleChoices);

/// <summary>
/// NPCs da zona e o diálogo com escolhas (ver
/// <c>docs/tecnico/npcs-e-dialogos.md</c>): surgimento a partir dos pontos
/// <c>npc</c> do mapa, <see cref="Interact"/>, <see cref="ChooseDialogOption"/>
/// e o fechamento por distância e por morte. O diálogo não é gravado: trocar
/// de zona ou desconectar o descarta, sem mensagem.
/// </summary>
public sealed partial class Zone
{
    private GameData? _npcData;
    private DialogActionRegistry _dialogActions = DialogActionRegistry.Default;

    /// <summary>Distância máxima (Chebyshev) para abrir e manter um diálogo com NPC.</summary>
    private readonly int _npcRange;

    /// <summary>
    /// Registro das ações de diálogo usado pela zona; padrão
    /// <see cref="DialogActionRegistry.Default"/>. Troca só para testes.
    /// </summary>
    public DialogActionRegistry DialogActions
    {
        get => _dialogActions;
        set => _dialogActions = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <summary>Ids das entidades de NPC da zona, na ordem das entidades.</summary>
    public IReadOnlyList<int> NpcEntityIds => _entities.Where(e => e.Npc is not null).Select(e => e.Id).ToArray();

    /// <summary>Lê o id do NPC (de <c>data/npcs.json</c>) de uma entidade de NPC.</summary>
    /// <returns><c>false</c> se não há entidade com esse id ou ela não é um NPC de ponto.</returns>
    public bool TryGetNpcId(int entityId, out string npcId)
    {
        if (_byId.TryGetValue(entityId, out var entity) && entity.Npc is { } npc)
        {
            npcId = npc.Id;
            return true;
        }

        npcId = string.Empty;
        return false;
    }

    /// <summary>Lê o diálogo aberto da sessão.</summary>
    /// <returns><c>false</c> se a sessão não está na zona ou não tem diálogo aberto.</returns>
    public bool TryGetOpenDialog(long sessionId, out OpenDialogInfo info)
    {
        if (_bySession.TryGetValue(sessionId, out var entity) && entity.Dialog is { } dialog)
        {
            info = new OpenDialogInfo(dialog.NpcEntityId, dialog.Node.Id, dialog.VisibleChoices.ToArray());
            return true;
        }

        info = default;
        return false;
    }

    /// <summary>
    /// Pedido de conversa com uma entidade. Sessão fora da zona ou jogador
    /// morto: ignorado sem resposta. Item no chão visível: pedido de pegar o
    /// loot (só o dono; ver <c>docs/tecnico/2026-12-04-auto-loot.md</c>).
    /// Item de coleta visível: pedido de pegar o
    /// item (ver <c>docs/tecnico/missoes.md</c>), sem abrir nem fechar
    /// diálogo. Entidade inexistente, fora da área de interesse, o próprio
    /// jogador ou que não é NPC, item no chão nem item de coleta:
    /// <see cref="DialogRejected"/> com <see cref="DialogRejectReason.InvalidTarget"/>.
    /// NPC a mais de <see cref="ZoneOptions.NpcInteractRangeTiles"/>
    /// (Chebyshev, sem linha de visão): <see cref="DialogRejectReason.OutOfRange"/>.
    /// Jogador com karma: <see cref="DialogRejectReason.Karma"/>, sem abrir o
    /// diálogo (item de coleta e item no chão continuam liberados; ver
    /// <c>docs/tecnico/pvp.md</c>). Aceito: avança os objetivos <c>falar</c> do NPC, abre o diálogo no nó
    /// inicial do NPC (substituindo o que estava aberto) e envia
    /// <see cref="DialogShown"/> só ao jogador, com as escolhas de missão que
    /// cabem. Vale em zona segura e fora dela.
    /// </summary>
    /// <param name="sessionId">Sessão que pede.</param>
    /// <param name="entityId">Id da entidade.</param>
    public void Interact(long sessionId, int entityId)
    {
        if (!_bySession.TryGetValue(sessionId, out var player) || IsDeadPlayer(player))
        {
            return;
        }

        if (entityId != player.Id
            && _byId.TryGetValue(entityId, out var dropped)
            && dropped.Loot is { } loot
            && Sees(player, dropped.X, dropped.Y))
        {
            PickUpLoot(player, dropped, loot);
            return;
        }

        if (entityId != player.Id
            && _byId.TryGetValue(entityId, out var gatherable)
            && gatherable.Gather is { } point
            && Sees(player, gatherable.X, gatherable.Y))
        {
            Gather(player, gatherable, point);
            return;
        }

        if (entityId == player.Id
            || !_byId.TryGetValue(entityId, out var npcEntity)
            || npcEntity.Npc is not { } npc
            || !Sees(player, npcEntity.X, npcEntity.Y)
            || _npcData is null
            || !_npcData.TryGetDialog(npc.DialogId, out var node))
        {
            Send(player, new DialogRejected(DialogRejectReason.InvalidTarget));
            return;
        }

        if (!IsInNpcRange(player, npcEntity))
        {
            Send(player, new DialogRejected(DialogRejectReason.OutOfRange));
            return;
        }

        // Com karma, os NPCs não atendem (docs/tecnico/pvp.md).
        if (player.Pvp.Karma > 0)
        {
            Send(player, new DialogRejected(DialogRejectReason.Karma));
            return;
        }

        // Objetivo falar: antes das escolhas, para a entrega já aparecer nesta conversa.
        OnTalk(player, npc);
        ShowNode(player, npcEntity, npc, node);
    }

    /// <summary>
    /// Escolha no diálogo aberto, pelo índice na lista visível do último
    /// <see cref="DialogShown"/>. Sessão fora da zona ou jogador morto:
    /// ignorado. Sem diálogo aberto: <see cref="DialogRejectReason.NoDialogOpen"/>.
    /// NPC a mais do alcance (ou fora da zona): fecha com
    /// <see cref="DialogClosed"/>, sem olhar o índice. Índice fora da lista:
    /// <see cref="DialogRejectReason.InvalidChoice"/>, e o diálogo continua.
    /// Escolha com <c>next</c>: mostra o nó seguinte, com as escolhas visíveis
    /// recalculadas. Escolha com <c>action</c>: executa a ação do
    /// <see cref="DialogActions"/> (com a escolha no contexto); se ela pede,
    /// fecha com <see cref="DialogClosed"/>. A ação <c>ensinar-skill</c> fecha
    /// só quando o jogador aprende (ver <see cref="TeachSkill"/>).
    /// </summary>
    /// <param name="sessionId">Sessão que escolhe.</param>
    /// <param name="choiceIndex">Índice na lista de escolhas visíveis.</param>
    public void ChooseDialogOption(long sessionId, int choiceIndex)
    {
        if (!_bySession.TryGetValue(sessionId, out var player) || IsDeadPlayer(player))
        {
            return;
        }

        if (player.Dialog is not { } dialog)
        {
            Send(player, new DialogRejected(DialogRejectReason.NoDialogOpen));
            return;
        }

        if (!_byId.TryGetValue(dialog.NpcEntityId, out var npcEntity)
            || npcEntity.Npc is not { } npc
            || !IsInNpcRange(player, npcEntity))
        {
            CloseDialog(player);
            return;
        }

        if (choiceIndex < 0 || choiceIndex >= dialog.VisibleChoices.Length)
        {
            Send(player, new DialogRejected(DialogRejectReason.InvalidChoice));
            return;
        }

        var choice = dialog.Node.Choices[dialog.VisibleChoices[choiceIndex]];
        if (choice.NextNodeId is { } nextId)
        {
            if (_npcData is not null && _npcData.TryGetDialog(nextId, out var next))
            {
                ShowNode(player, npcEntity, npc, next);
            }
            else
            {
                // Não acontece: o carregador confere cada next.
                CloseDialog(player);
            }

            return;
        }

        var closes = !_dialogActions.TryGet(choice.ActionId, out var action)
            || action(new DialogActionContext(this, sessionId, npcEntity.Id, choice));
        if (closes && player.Dialog is not null)
        {
            CloseDialog(player);
        }
    }

    /// <summary>
    /// Resolve os pontos <c>npc</c> do mapa contra os dados do jogo, sem criar
    /// nada: confere dados presentes, id existente em <c>data/npcs.json</c> e
    /// tile livre fora de saída.
    /// </summary>
    /// <exception cref="ArgumentException">Algum ponto inválido; a mensagem cita a zona, o tile e o id.</exception>
    private static List<(int X, int Y, NpcData Npc)> ResolveNpcPoints(string zoneId, ZoneMap map, GameData? gameData)
    {
        var resolved = new List<(int X, int Y, NpcData Npc)>();
        foreach (var point in map.Points)
        {
            if (point.Type != ZonePointType.Npc)
            {
                continue;
            }

            var where = $"O ponto de NPC '{point.Id}' no tile ({point.X}, {point.Y}) da zona '{zoneId}'";
            if (gameData is null)
            {
                throw new ArgumentException(
                    $"{where} precisa dos dados do jogo (data/npcs.json), que não foram passados.", nameof(gameData));
            }

            if (!gameData.TryGetNpc(point.Id, out var npc))
            {
                throw new ArgumentException($"{where} usa um id que não existe em data/npcs.json.", nameof(map));
            }

            if (map.Grid.IsBlocked(point.X, point.Y))
            {
                throw new ArgumentException($"{where} está num tile bloqueado.", nameof(map));
            }

            if (map.Exits.Any(e => IsInside(e, point.X, point.Y)))
            {
                throw new ArgumentException($"{where} está dentro de uma saída; NPCs não ficam em saída.", nameof(map));
            }

            resolved.Add((point.X, point.Y, npc));
        }

        return resolved;
    }

    /// <summary>
    /// Põe na zona o NPC de um ponto: parado, sem IA, sem combate (sem perfil),
    /// nível 1; quem vê o tile recebe o <see cref="EntitySpawned"/>.
    /// </summary>
    private void AddNpc(int x, int y, NpcData npc)
    {
        var entity = new Entity(_ids.Next(), sessionId: 0, hasSession: false, npc.Name, EntityKind.Npc, 1, x, y)
        {
            Npc = npc,
        };
        Register(entity);
        AnnounceArrival(entity);
    }

    private bool IsInNpcRange(Entity player, Entity npc) =>
        TileDistance.Chebyshev(player.X, player.Y, npc.X, npc.Y) <= _npcRange;

    /// <summary>
    /// Mostra o nó ao jogador: guarda o diálogo aberto com as escolhas
    /// visíveis congeladas agora e envia o <see cref="DialogShown"/>.
    /// </summary>
    private void ShowNode(Entity player, Entity npcEntity, NpcData npc, DialogNodeData node)
    {
        var visible = DialogRules.VisibleChoices(node, player.Level, player.ClassId, QuestContextOf(player, npc));
        player.Dialog = new OpenDialog(npcEntity.Id, node, visible.Select(v => v.OriginalIndex).ToArray());
        Send(player, new DialogShown(npcEntity.Id, npc.Name, node.Text, visible.Select(v => v.Choice.Text).ToArray()));
    }

    /// <summary>Fecha o diálogo aberto do jogador e envia o <see cref="DialogClosed"/>.</summary>
    private void CloseDialog(Entity player)
    {
        if (player.Dialog is not { } dialog)
        {
            return;
        }

        player.Dialog = null;
        Send(player, new DialogClosed(dialog.NpcEntityId));
    }

    /// <summary>
    /// Depois do movimento do passo: quem tem diálogo aberto com NPC a mais do
    /// alcance (ou que saiu da zona) recebe o <see cref="DialogClosed"/>.
    /// </summary>
    private void CloseDistantDialogs()
    {
        foreach (var entity in _entities)
        {
            if (entity.Dialog is { } dialog
                && (!_byId.TryGetValue(dialog.NpcEntityId, out var npc) || !IsInNpcRange(entity, npc)))
            {
                CloseDialog(entity);
            }
        }
    }

    /// <summary>Diálogo aberto de um jogador: o NPC, o nó e o mapa índice visível → índice original.</summary>
    private sealed record OpenDialog(int NpcEntityId, DialogNodeData Node, int[] VisibleChoices);
}
