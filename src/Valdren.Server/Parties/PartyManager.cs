using Valdren.Server.Network;
using Valdren.Shared.Chat;
using Valdren.Shared.Messages;
using Valdren.Shared.Parties;

namespace Valdren.Server.Parties;

/// <summary>
/// Grupos e convites do servidor (ver <c>docs/tecnico/grupo.md</c>): convidar
/// por entidade ou por nome, responder, expirar, sair, expulsar, passar a
/// liderança e tirar quem desconectou. O grupo vive só na memória (não é
/// salvo) e vale entre zonas.
/// </summary>
/// <remarks>
/// Uso exclusivo da thread do ciclo, sem trava, chaveado por sessão. As
/// respostas saem pelo <see cref="ISessionControl"/>; toda mudança de membros
/// ou de líder manda um <see cref="PartyState"/> na hora a todos os membros
/// que ficam e, depois dele, a mensagem de sistema no chat de grupo
/// (<see cref="ChatMessageReceived"/>, ver <c>docs/tecnico/chat.md</c>).
/// Testável sem rede, com relógio e diretório falsos.
/// </remarks>
public sealed class PartyManager : IPartyLookup
{
    private readonly IClock _clock;
    private readonly ISessionControl _sessions;
    private readonly IPartyDirectory _directory;
    private readonly Dictionary<long, Party> _partyOf = new();
    private readonly List<Party> _parties = [];

    // Lista para a ordem estável da expiração (ordem de criação).
    private readonly List<PendingInvite> _invites = [];

    /// <summary>Cria o gerenciador de grupos.</summary>
    /// <param name="clock">Relógio do ciclo (expiração dos convites).</param>
    /// <param name="sessions">Rede: envio das mensagens de grupo.</param>
    /// <param name="directory">Jogadores em jogo: nomes, entidades e estado.</param>
    public PartyManager(IClock clock, ISessionControl sessions, IPartyDirectory directory)
    {
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(sessions);
        ArgumentNullException.ThrowIfNull(directory);

        _clock = clock;
        _sessions = sessions;
        _directory = directory;
    }

    /// <summary>Quantidade de grupos existentes.</summary>
    public int PartyCount => _parties.Count;

    /// <summary>Quantidade de convites pendentes.</summary>
    public int PendingInviteCount => _invites.Count;

    /// <inheritdoc />
    public IReadOnlyList<long> MembersOf(long sessionId) =>
        _partyOf.TryGetValue(sessionId, out var party) ? party.Members.ToArray() : [];

    /// <summary>Sessão do líder do grupo da sessão; <c>null</c> fora de grupo.</summary>
    public long? LeaderOf(long sessionId) =>
        _partyOf.TryGetValue(sessionId, out var party) ? party.Leader : null;

    /// <summary>Diz se a sessão tem um convite pendente recebido.</summary>
    public bool HasPendingInvite(long sessionId) => FindInviteFor(sessionId) is not null;

    /// <summary>
    /// Pedido de convite. Com <paramref name="entityId"/> maior que 0, o
    /// convidado é o jogador com esse id na mesma zona de quem convida; senão,
    /// o personagem em jogo com o <paramref name="name"/> (normalizado). As
    /// recusas, nesta ordem, vão só a quem convidou com
    /// <see cref="PartyRejected"/>: <see cref="PartyRejectReason.TargetNotFound"/>,
    /// <see cref="PartyRejectReason.CannotInviteSelf"/>,
    /// <see cref="PartyRejectReason.NotLeader"/>,
    /// <see cref="PartyRejectReason.TargetInParty"/>,
    /// <see cref="PartyRejectReason.TargetHasInvite"/> e
    /// <see cref="PartyRejectReason.PartyFull"/>. Aceito: o convite fica
    /// pendente por <see cref="PartyRules.InviteTimeout"/> e o convidado recebe
    /// o <see cref="PartyInviteReceived"/>. Quem convida fora do jogo: ignorado.
    /// </summary>
    /// <returns><c>true</c> se o convite ficou pendente.</returns>
    public bool Invite(long inviterSession, int entityId, string? name)
    {
        if (!_directory.TryGetPlayer(inviterSession, out var inviterName, out var inviterEntityId))
        {
            return false;
        }

        long targetSession = 0;
        var found = entityId > 0
            ? _directory.TryFindByEntity(inviterSession, entityId, out targetSession)
            : !string.IsNullOrEmpty(name) && _directory.TryFindByName(name, out targetSession);
        if (!found || !_directory.TryGetPlayer(targetSession, out var targetName, out _))
        {
            return Reject(inviterSession, PartyRejectReason.TargetNotFound);
        }

        if (targetSession == inviterSession)
        {
            return Reject(inviterSession, PartyRejectReason.CannotInviteSelf);
        }

        _partyOf.TryGetValue(inviterSession, out var party);
        if (party is not null && party.Leader != inviterSession)
        {
            return Reject(inviterSession, PartyRejectReason.NotLeader);
        }

        if (_partyOf.ContainsKey(targetSession))
        {
            return Reject(inviterSession, PartyRejectReason.TargetInParty);
        }

        if (FindInviteFor(targetSession) is not null)
        {
            return Reject(inviterSession, PartyRejectReason.TargetHasInvite);
        }

        if (party is not null && party.Members.Count >= PartyRules.MaxMembers)
        {
            return Reject(inviterSession, PartyRejectReason.PartyFull);
        }

        _invites.Add(new PendingInvite(
            inviterSession, inviterName, targetSession, targetName, _clock.Elapsed + PartyRules.InviteTimeout));
        _sessions.TrySend(
            targetSession,
            new PartyInviteReceived(inviterEntityId, inviterName, (int)PartyRules.InviteTimeout.TotalSeconds));
        return true;
    }

    /// <summary>
    /// Resposta ao convite pendente da sessão. Sem convite:
    /// <see cref="PartyRejectReason.NoInvite"/>. Recusa: o convite some e quem
    /// convidou recebe <see cref="PartyInviteAnswered"/> com
    /// <see cref="PartyInviteOutcome.Declined"/>. Aceite: o convite some e tudo
    /// é conferido de novo; quem convidou saiu do jogo ou entrou num grupo
    /// como membro comum (<see cref="PartyRejectReason.InviterUnavailable"/>),
    /// o convidado entrou num grupo nesse meio tempo
    /// (<see cref="PartyRejectReason.TargetInParty"/>) ou o grupo encheu
    /// (<see cref="PartyRejectReason.PartyFull"/>) recusam ao convidado. Senão,
    /// nasce o grupo [quem convidou, convidado] com quem convidou de líder, ou
    /// o convidado entra no fim do grupo, e todos recebem o <see cref="PartyState"/>.
    /// </summary>
    /// <returns><c>true</c> se o convidado entrou num grupo.</returns>
    public bool Respond(long targetSession, bool accept)
    {
        if (!_directory.TryGetPlayer(targetSession, out _, out _))
        {
            return false;
        }

        if (FindInviteFor(targetSession) is not { } invite)
        {
            return Reject(targetSession, PartyRejectReason.NoInvite);
        }

        _invites.Remove(invite);
        if (!accept)
        {
            _sessions.TrySend(invite.Inviter, new PartyInviteAnswered(invite.TargetName, PartyInviteOutcome.Declined));
            return false;
        }

        _partyOf.TryGetValue(invite.Inviter, out var party);
        if (!_directory.TryGetPlayer(invite.Inviter, out _, out _) || (party is not null && party.Leader != invite.Inviter))
        {
            return Reject(targetSession, PartyRejectReason.InviterUnavailable);
        }

        if (_partyOf.ContainsKey(targetSession))
        {
            return Reject(targetSession, PartyRejectReason.TargetInParty);
        }

        if (party is not null && party.Members.Count >= PartyRules.MaxMembers)
        {
            return Reject(targetSession, PartyRejectReason.PartyFull);
        }

        if (party is null)
        {
            party = new Party(invite.Inviter, invite.InviterName);
            _parties.Add(party);
            _partyOf.Add(invite.Inviter, party);
        }

        party.Members.Add(targetSession);
        party.Names[targetSession] = invite.TargetName;
        _partyOf.Add(targetSession, party);
        SendState(party);
        SendSystem(party.Members, ChatTexts.PartyJoined(invite.TargetName));
        return true;
    }

    /// <summary>
    /// Expira os convites vencidos (agora ≥ prazo), na ordem de criação: o
    /// convite some e os dois lados recebem <see cref="PartyInviteAnswered"/>
    /// com <see cref="PartyInviteOutcome.Expired"/> e o nome do outro (quem
    /// convidou primeiro). Chamado a cada passo.
    /// </summary>
    public void Expire()
    {
        if (_invites.Count == 0)
        {
            return;
        }

        var now = _clock.Elapsed;
        foreach (var invite in _invites.Where(i => now >= i.ExpiresAt).ToArray())
        {
            _invites.Remove(invite);
            _sessions.TrySend(invite.Inviter, new PartyInviteAnswered(invite.TargetName, PartyInviteOutcome.Expired));
            _sessions.TrySend(invite.Target, new PartyInviteAnswered(invite.InviterName, PartyInviteOutcome.Expired));
        }
    }

    /// <summary>
    /// Pedido de sair do grupo. Fora de grupo: <see cref="PartyRejectReason.NotInParty"/>.
    /// Aceito: quem sai recebe <see cref="PartyLeft"/> com
    /// <see cref="PartyLeftReason.Left"/>; se era o líder, o membro mais antigo
    /// que fica vira líder; grupo que fica com um só se desfaz
    /// (<see cref="PartyLeftReason.Disbanded"/> a ele); senão, quem fica
    /// recebe o <see cref="PartyState"/>.
    /// </summary>
    /// <returns><c>true</c> se saiu.</returns>
    public bool Leave(long sessionId)
    {
        if (!_directory.TryGetPlayer(sessionId, out _, out _))
        {
            return false;
        }

        if (!_partyOf.TryGetValue(sessionId, out var party))
        {
            return Reject(sessionId, PartyRejectReason.NotInParty);
        }

        _sessions.TrySend(sessionId, new PartyLeft(PartyLeftReason.Left));
        RemoveMember(party, sessionId, kicked: false);
        return true;
    }

    /// <summary>
    /// Pedido do líder para expulsar o membro com o id de entidade. Recusas,
    /// nesta ordem: <see cref="PartyRejectReason.NotInParty"/>,
    /// <see cref="PartyRejectReason.NotLeader"/> e
    /// <see cref="PartyRejectReason.NotMember"/> (alvo fora do grupo ou o
    /// próprio líder). Aceito: o expulso recebe <see cref="PartyLeft"/> com
    /// <see cref="PartyLeftReason.Kicked"/> e o resto segue como na saída.
    /// </summary>
    /// <returns><c>true</c> se expulsou.</returns>
    public bool Kick(long leaderSession, int memberEntityId)
    {
        if (!TryGetLeaderTarget(leaderSession, memberEntityId, out var party, out var target))
        {
            return false;
        }

        _sessions.TrySend(target, new PartyLeft(PartyLeftReason.Kicked));
        RemoveMember(party, target, kicked: true);
        return true;
    }

    /// <summary>
    /// Pedido do líder para passar a liderança ao membro com o id de entidade.
    /// Mesmas recusas de <see cref="Kick"/>. Aceito: o alvo vira líder (a
    /// ordem dos membros não muda) e todos recebem o <see cref="PartyState"/>.
    /// </summary>
    /// <returns><c>true</c> se passou a liderança.</returns>
    public bool Promote(long leaderSession, int memberEntityId)
    {
        if (!TryGetLeaderTarget(leaderSession, memberEntityId, out var party, out var target))
        {
            return false;
        }

        party.Leader = target;
        SendState(party);
        SendSystem(party.Members, ChatTexts.PartyNewLeader(party.NameOf(target)));
        return true;
    }

    /// <summary>
    /// Desconexão: a sessão sai do grupo na hora como na saída, sem mensagem
    /// para ela; os convites pendentes dela (enviados e recebidos) somem em
    /// silêncio. Sessão sem grupo nem convite: nada acontece.
    /// </summary>
    public void Remove(long sessionId)
    {
        _invites.RemoveAll(i => i.Inviter == sessionId || i.Target == sessionId);
        if (_partyOf.TryGetValue(sessionId, out var party))
        {
            RemoveMember(party, sessionId, kicked: false);
        }
    }

    /// <summary>Envia o <see cref="PartyState"/> de cada grupo a todos os membros dele (envio periódico).</summary>
    public void SendAllStates()
    {
        foreach (var party in _parties)
        {
            SendState(party);
        }
    }

    /// <summary>Monta o <see cref="PartyState"/> do grupo da sessão; <c>null</c> fora de grupo.</summary>
    public PartyState? StateOf(long sessionId) =>
        _partyOf.TryGetValue(sessionId, out var party) ? BuildState(party) : null;

    private bool TryGetLeaderTarget(long leaderSession, int memberEntityId, out Party party, out long target)
    {
        party = null!;
        target = 0;
        if (!_directory.TryGetPlayer(leaderSession, out _, out _))
        {
            return false;
        }

        if (!_partyOf.TryGetValue(leaderSession, out var found))
        {
            return Reject(leaderSession, PartyRejectReason.NotInParty);
        }

        if (found.Leader != leaderSession)
        {
            return Reject(leaderSession, PartyRejectReason.NotLeader);
        }

        foreach (var member in found.Members)
        {
            if (member != leaderSession
                && _directory.TryGetPlayer(member, out _, out var entityId)
                && entityId == memberEntityId)
            {
                party = found;
                target = member;
                return true;
            }
        }

        return Reject(leaderSession, PartyRejectReason.NotMember);
    }

    /// <summary>
    /// Tira o membro: se era o líder, o mais antigo que fica vira líder; com
    /// um só restante, o grupo se desfaz e ele recebe <see cref="PartyLeftReason.Disbanded"/>;
    /// senão, quem fica recebe o <see cref="PartyState"/>. Depois, quem fica
    /// recebe no chat de grupo a mensagem de sistema da saída (ou da expulsão)
    /// e, se o grupo continua com outro líder, a da nova liderança.
    /// </summary>
    private void RemoveMember(Party party, long sessionId, bool kicked)
    {
        var name = party.NameOf(sessionId);
        var text = kicked ? ChatTexts.PartyKicked(name) : ChatTexts.PartyLeft(name);
        party.Members.Remove(sessionId);
        party.Names.Remove(sessionId);
        _partyOf.Remove(sessionId);
        var leaderChanged = party.Leader == sessionId && party.Members.Count > 0;
        if (leaderChanged)
        {
            party.Leader = party.Members[0];
        }

        if (party.Members.Count <= 1)
        {
            var remaining = party.Members.ToArray();
            foreach (var last in remaining)
            {
                _partyOf.Remove(last);
                _sessions.TrySend(last, new PartyLeft(PartyLeftReason.Disbanded));
            }

            party.Members.Clear();
            party.Names.Clear();
            _parties.Remove(party);

            // Grupo desfeito: só o texto da saída, sem nova liderança.
            SendSystem(remaining, text);
            return;
        }

        SendState(party);
        SendSystem(party.Members, text);
        if (leaderChanged)
        {
            SendSystem(party.Members, ChatTexts.PartyNewLeader(party.NameOf(party.Leader)));
        }
    }

    /// <summary>
    /// Mensagem de sistema do grupo no chat (<see cref="ChatChannel.Party"/>,
    /// sem nome nem entidade) a cada sessão da lista.
    /// </summary>
    private void SendSystem(IEnumerable<long> recipients, string text)
    {
        var message = new ChatMessageReceived(ChatChannel.Party, true, 0, string.Empty, text);
        foreach (var recipient in recipients)
        {
            _sessions.TrySend(recipient, message);
        }
    }

    private void SendState(Party party)
    {
        var state = BuildState(party);
        foreach (var member in party.Members)
        {
            _sessions.TrySend(member, state);
        }
    }

    private PartyState BuildState(Party party)
    {
        var members = new List<PartyMemberState>(party.Members.Count);
        foreach (var member in party.Members)
        {
            if (_directory.TryGetMemberState(member, out var state))
            {
                members.Add(state);
            }
        }

        var leaderEntityId = _directory.TryGetPlayer(party.Leader, out _, out var id) ? id : 0;
        return new PartyState(leaderEntityId, members.ToArray());
    }

    private PendingInvite? FindInviteFor(long targetSession) =>
        _invites.Find(i => i.Target == targetSession);

    private bool Reject(long sessionId, PartyRejectReason reason)
    {
        _sessions.TrySend(sessionId, new PartyRejected(reason));
        return false;
    }

    /// <summary>
    /// Um grupo: membros em ordem de entrada, o líder e o nome de cada membro
    /// (guardado na entrada, para as mensagens de sistema mesmo depois da
    /// desconexão).
    /// </summary>
    private sealed class Party
    {
        public Party(long leader, string leaderName)
        {
            Members = [leader];
            Leader = leader;
            Names = new Dictionary<long, string> { [leader] = leaderName };
        }

        public List<long> Members { get; }

        public long Leader { get; set; }

        public Dictionary<long, string> Names { get; }

        public string NameOf(long sessionId) =>
            Names.TryGetValue(sessionId, out var name) ? name : string.Empty;
    }

    /// <summary>Convite pendente, com os nomes guardados para as mensagens.</summary>
    private sealed record PendingInvite(
        long Inviter, string InviterName, long Target, string TargetName, TimeSpan ExpiresAt);
}
