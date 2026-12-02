using System.Diagnostics.CodeAnalysis;
using Valdren.Server.Parties;
using Valdren.Shared;
using Valdren.Shared.Messages;
using Valdren.Shared.Parties;

namespace Valdren.Tests;

/// <summary>
/// Grupos e convites sem rede nem mundo (ver <c>docs/tecnico/grupo.md</c>):
/// <see cref="PartyManager"/> com <see cref="FakeClock"/>, rede num
/// <see cref="RecordingSessionControl"/> e um diretório falso de jogadores.
/// A sessão N tem a entidade 100 + N.
/// </summary>
public class PartyManagerTests
{
    private const string Field = "campo";
    private const string Town = "vila";

    private readonly FakeClock _clock = new();
    private readonly RecordingSessionControl _sessions = new();
    private readonly FakeDirectory _directory = new();
    private readonly PartyManager _parties;

    public PartyManagerTests()
    {
        _parties = new PartyManager(_clock, _sessions, _directory);
        _directory.Add(1, "Ana", Field);
        _directory.Add(2, "Bia", Field);
        _directory.Add(3, "Cael", Field);
        _directory.Add(4, "Dora", Field);
        _directory.Add(5, "Eli", Field);
        _directory.Add(6, "Fen", Field);
        _directory.Add(7, "Gil", Town);
    }

    private static int Entity(long sessionId) => 100 + (int)sessionId;

    /// <summary>Mensagens de grupo enviadas à sessão, sem as de chat (ver <see cref="SystemTo"/>).</summary>
    private IServerMessage[] SentTo(long sessionId) =>
        _sessions.SentTo(sessionId).Where(m => m is not ChatMessageReceived).ToArray();

    /// <summary>Textos das mensagens de sistema do grupo no chat enviadas à sessão, em ordem.</summary>
    private string[] SystemTo(long sessionId) =>
        _sessions.SentTo(sessionId)
            .OfType<ChatMessageReceived>()
            .Select(m =>
            {
                Assert.Equal(new ChatMessageReceived(ChatChannel.Party, true, 0, string.Empty, m.Text), m);
                return m.Text;
            })
            .ToArray();

    private PartyState ExpectedState(long leader, params long[] members) =>
        new(Entity(leader), members.Select(m => _directory.StateOf(m)).ToArray());

    /// <summary>Monta o grupo com o primeiro de líder e os outros, na ordem, convidados e aceitos.</summary>
    private void Form(params long[] members)
    {
        foreach (var member in members.Skip(1))
        {
            Assert.True(_parties.Invite(members[0], Entity(member), null));
            Assert.True(_parties.Respond(member, accept: true));
        }

        _sessions.Sends.Clear();
    }

    // Convidar

    [Fact]
    public void Invite_ByEntity_SendsTheInviteOnlyToTheTarget()
    {
        Assert.True(_parties.Invite(1, Entity(2), null));

        Assert.Equal([new PartyInviteReceived(Entity(1), "Ana", 30)], SentTo(2));
        Assert.Empty(SentTo(1));
        Assert.True(_parties.HasPendingInvite(2));
        Assert.Equal(0, _parties.PartyCount);
    }

    [Fact]
    public void Invite_ByName_IgnoresCaseAndWorksInAnyZone()
    {
        Assert.True(_parties.Invite(1, 0, "gIL"));

        Assert.Equal([new PartyInviteReceived(Entity(1), "Ana", 30)], SentTo(7));
    }

    [Theory]
    [InlineData(107, null)] // Gil está em outra zona: por entidade não vale.
    [InlineData(999, null)] // Ninguém com essa entidade.
    [InlineData(0, "Ninguem")]
    [InlineData(0, null)]
    [InlineData(0, "")]
    public void Invite_TargetNotFound(int entityId, string? name)
    {
        Assert.False(_parties.Invite(1, entityId, name));

        Assert.Equal([new PartyRejected(PartyRejectReason.TargetNotFound)], SentTo(1));
        Assert.Empty(SentTo(7));
        Assert.Equal(0, _parties.PendingInviteCount);
    }

    [Fact]
    public void Invite_Self_IsRejected()
    {
        Assert.False(_parties.Invite(1, Entity(1), null));
        Assert.False(_parties.Invite(1, 0, "ana"));

        Assert.Equal(
            [new PartyRejected(PartyRejectReason.CannotInviteSelf), new PartyRejected(PartyRejectReason.CannotInviteSelf)],
            SentTo(1));
        Assert.Equal(0, _parties.PendingInviteCount);
    }

    [Fact]
    public void Invite_ByMemberWhoIsNotTheLeader_IsRejected()
    {
        Form(1, 2);

        Assert.False(_parties.Invite(2, Entity(3), null));

        Assert.Equal([new PartyRejected(PartyRejectReason.NotLeader)], SentTo(2));
        Assert.Empty(SentTo(3));
    }

    [Fact]
    public void Invite_TargetAlreadyInAParty_IsRejected()
    {
        Form(1, 2);

        Assert.False(_parties.Invite(3, Entity(2), null));

        Assert.Equal([new PartyRejected(PartyRejectReason.TargetInParty)], SentTo(3));
        Assert.Empty(SentTo(2));
    }

    [Fact]
    public void Invite_TargetWithPendingInvite_IsRejected()
    {
        Assert.True(_parties.Invite(1, Entity(3), null));
        _sessions.Sends.Clear();

        Assert.False(_parties.Invite(2, Entity(3), null));

        Assert.Equal([new PartyRejected(PartyRejectReason.TargetHasInvite)], SentTo(2));
        Assert.Empty(SentTo(3));
        Assert.Equal(1, _parties.PendingInviteCount);
    }

    [Fact]
    public void Invite_FullParty_IsRejected()
    {
        Form(1, 2, 3, 4, 5);

        Assert.False(_parties.Invite(1, Entity(6), null));

        Assert.Equal([new PartyRejected(PartyRejectReason.PartyFull)], SentTo(1));
        Assert.Empty(SentTo(6));
    }

    [Fact]
    public void Invite_RejectionOrder_NotFoundBeforeSelfBeforeNotLeader()
    {
        Form(1, 2);

        // Bia (membro comum) se convida: CannotInviteSelf vem antes de NotLeader.
        Assert.False(_parties.Invite(2, Entity(2), null));

        // Bia convida Ana, do próprio grupo: NotLeader vem antes de TargetInParty.
        Assert.False(_parties.Invite(2, Entity(1), null));

        Assert.Equal(
            [new PartyRejected(PartyRejectReason.CannotInviteSelf), new PartyRejected(PartyRejectReason.NotLeader)],
            SentTo(2));
    }

    [Fact]
    public void Invite_ByPlayerOutOfTheGame_IsIgnored()
    {
        Assert.False(_parties.Invite(99, Entity(1), null));

        Assert.Empty(_sessions.Sends);
    }

    // Responder

    [Fact]
    public void Accept_CreatesThePartyWithTheInviterAsLeader()
    {
        _parties.Invite(1, Entity(2), null);
        _sessions.Sends.Clear();

        Assert.True(_parties.Respond(2, accept: true));

        var state = ExpectedState(1, 1, 2);
        Assert.Equal([state], SentTo(1));
        Assert.Equal([state], SentTo(2));
        Assert.Equal([1L, 2L], _parties.MembersOf(2));
        Assert.Equal(1L, _parties.LeaderOf(2));
        Assert.False(_parties.HasPendingInvite(2));
    }

    [Fact]
    public void Accept_PutsTheNewMemberAtTheEnd()
    {
        Form(1, 2);
        _parties.Invite(1, 0, "Cael");
        _sessions.Sends.Clear();

        Assert.True(_parties.Respond(3, accept: true));

        var state = ExpectedState(1, 1, 2, 3);
        Assert.Equal([state], SentTo(1));
        Assert.Equal([state], SentTo(2));
        Assert.Equal([state], SentTo(3));
        Assert.Equal([1L, 2L, 3L], _parties.MembersOf(1));
    }

    [Fact]
    public void Decline_RemovesTheInviteAndTellsTheInviter()
    {
        _parties.Invite(1, Entity(2), null);
        _sessions.Sends.Clear();

        Assert.False(_parties.Respond(2, accept: false));

        Assert.Equal([new PartyInviteAnswered("Bia", PartyInviteOutcome.Declined)], SentTo(1));
        Assert.Empty(SentTo(2));
        Assert.Equal(0, _parties.PartyCount);
        Assert.Equal(0, _parties.PendingInviteCount);
    }

    [Fact]
    public void Respond_WithoutInvite_IsNoInvite()
    {
        Assert.False(_parties.Respond(2, accept: true));
        Assert.False(_parties.Respond(2, accept: false));

        Assert.Equal(
            [new PartyRejected(PartyRejectReason.NoInvite), new PartyRejected(PartyRejectReason.NoInvite)],
            SentTo(2));
    }

    [Fact]
    public void Accept_LateIntoAFullParty_IsPartyFull()
    {
        Form(1, 2, 3, 4);
        Assert.True(_parties.Invite(1, Entity(5), null));
        Assert.True(_parties.Invite(1, Entity(6), null));
        Assert.True(_parties.Respond(5, accept: true));
        _sessions.Sends.Clear();

        Assert.False(_parties.Respond(6, accept: true));

        Assert.Equal([new PartyRejected(PartyRejectReason.PartyFull)], SentTo(6));
        Assert.Empty(SentTo(1));
        Assert.Equal(PartyRules.MaxMembers, _parties.MembersOf(1).Count);
        Assert.Empty(_parties.MembersOf(6));
        Assert.False(_parties.HasPendingInvite(6));
    }

    [Fact]
    public void Accept_InviterBecameARegularMember_IsInviterUnavailable()
    {
        // Ana convida Cael; antes da resposta, Ana entra no grupo de Bia.
        _parties.Invite(1, Entity(3), null);
        _parties.Invite(2, Entity(1), null);
        _parties.Respond(1, accept: true);
        _sessions.Sends.Clear();

        Assert.False(_parties.Respond(3, accept: true));

        Assert.Equal([new PartyRejected(PartyRejectReason.InviterUnavailable)], SentTo(3));
        Assert.Equal([2L, 1L], _parties.MembersOf(1));
        Assert.Empty(_parties.MembersOf(3));
    }

    [Fact]
    public void Accept_InviterLeftTheGame_IsNoInvite()
    {
        _parties.Invite(1, Entity(2), null);
        _parties.Remove(1);
        _directory.Remove(1);
        _sessions.Sends.Clear();

        Assert.False(_parties.Respond(2, accept: true));

        Assert.Equal([new PartyRejected(PartyRejectReason.NoInvite)], SentTo(2));
    }

    [Fact]
    public void Accept_InviterOffTheDirectory_IsInviterUnavailable()
    {
        // Saída do jogo ainda não tratada pelo Remove (só o diretório sabe).
        _parties.Invite(1, Entity(2), null);
        _directory.Remove(1);
        _sessions.Sends.Clear();

        Assert.False(_parties.Respond(2, accept: true));

        Assert.Equal([new PartyRejected(PartyRejectReason.InviterUnavailable)], SentTo(2));
        Assert.Equal(0, _parties.PartyCount);
    }

    // Expirar

    [Fact]
    public void Expire_After30Seconds_TellsBothSides()
    {
        _parties.Invite(1, Entity(2), null);
        _sessions.Sends.Clear();

        _clock.Advance(TimeSpan.FromSeconds(30) - TimeSpan.FromMilliseconds(1));
        _parties.Expire();
        Assert.Empty(_sessions.Sends);
        Assert.True(_parties.HasPendingInvite(2));

        _clock.Advance(TimeSpan.FromMilliseconds(1));
        _parties.Expire();

        Assert.Equal([new PartyInviteAnswered("Bia", PartyInviteOutcome.Expired)], SentTo(1));
        Assert.Equal([new PartyInviteAnswered("Ana", PartyInviteOutcome.Expired)], SentTo(2));
        Assert.False(_parties.HasPendingInvite(2));

        _sessions.Sends.Clear();
        Assert.False(_parties.Respond(2, accept: true));
        Assert.Equal([new PartyRejected(PartyRejectReason.NoInvite)], SentTo(2));
    }

    // Sair

    [Fact]
    public void Leave_NotInParty_IsRejected()
    {
        Assert.False(_parties.Leave(1));

        Assert.Equal([new PartyRejected(PartyRejectReason.NotInParty)], SentTo(1));
    }

    [Fact]
    public void Leave_ByTheLeader_OldestRemainingBecomesLeader()
    {
        Form(1, 2, 3);

        Assert.True(_parties.Leave(1));

        Assert.Equal([new PartyLeft(PartyLeftReason.Left)], SentTo(1));
        var state = ExpectedState(2, 2, 3);
        Assert.Equal([state], SentTo(2));
        Assert.Equal([state], SentTo(3));
        Assert.Equal(2L, _parties.LeaderOf(3));
        Assert.Empty(_parties.MembersOf(1));
    }

    [Fact]
    public void Leave_ByAMember_KeepsTheLeader()
    {
        Form(1, 2, 3);

        Assert.True(_parties.Leave(2));

        Assert.Equal([new PartyLeft(PartyLeftReason.Left)], SentTo(2));
        Assert.Equal([ExpectedState(1, 1, 3)], SentTo(1));
        Assert.Equal(1L, _parties.LeaderOf(3));
    }

    [Fact]
    public void Leave_FromAPartyOfTwo_Disbands()
    {
        Form(1, 2);

        Assert.True(_parties.Leave(2));

        Assert.Equal([new PartyLeft(PartyLeftReason.Left)], SentTo(2));
        Assert.Equal([new PartyLeft(PartyLeftReason.Disbanded)], SentTo(1));
        Assert.Equal(0, _parties.PartyCount);
        Assert.Empty(_parties.MembersOf(1));
    }

    // Expulsar e passar a liderança

    [Fact]
    public void Kick_ByTheLeader_RemovesTheMember()
    {
        Form(1, 2, 3);

        Assert.True(_parties.Kick(1, Entity(2)));

        Assert.Equal([new PartyLeft(PartyLeftReason.Kicked)], SentTo(2));
        var state = ExpectedState(1, 1, 3);
        Assert.Equal([state], SentTo(1));
        Assert.Equal([state], SentTo(3));
        Assert.Equal([1L, 3L], _parties.MembersOf(1));
    }

    [Fact]
    public void Kick_FromAPartyOfTwo_Disbands()
    {
        Form(1, 2);

        Assert.True(_parties.Kick(1, Entity(2)));

        Assert.Equal([new PartyLeft(PartyLeftReason.Kicked)], SentTo(2));
        Assert.Equal([new PartyLeft(PartyLeftReason.Disbanded)], SentTo(1));
        Assert.Equal(0, _parties.PartyCount);
    }

    [Fact]
    public void Kick_Rejections()
    {
        Assert.False(_parties.Kick(4, Entity(1)));
        Assert.Equal([new PartyRejected(PartyRejectReason.NotInParty)], SentTo(4));
        Form(1, 2, 3);

        Assert.False(_parties.Kick(2, Entity(3)));
        Assert.False(_parties.Kick(1, Entity(4)));
        Assert.False(_parties.Kick(1, Entity(1)));

        Assert.Equal([new PartyRejected(PartyRejectReason.NotLeader)], SentTo(2));
        Assert.Equal(
            [new PartyRejected(PartyRejectReason.NotMember), new PartyRejected(PartyRejectReason.NotMember)],
            SentTo(1));
        Assert.Empty(SentTo(3));
        Assert.Equal([1L, 2L, 3L], _parties.MembersOf(1));
    }

    [Fact]
    public void Promote_ByTheLeader_KeepsTheOrder()
    {
        Form(1, 2, 3);

        Assert.True(_parties.Promote(1, Entity(3)));

        var state = ExpectedState(3, 1, 2, 3);
        Assert.Equal([state], SentTo(1));
        Assert.Equal([state], SentTo(2));
        Assert.Equal([state], SentTo(3));
        Assert.Equal(3L, _parties.LeaderOf(1));
        Assert.Equal([1L, 2L, 3L], _parties.MembersOf(1));

        // O antigo líder não manda mais; o novo convida.
        _sessions.Sends.Clear();
        Assert.False(_parties.Kick(1, Entity(2)));
        Assert.Equal([new PartyRejected(PartyRejectReason.NotLeader)], SentTo(1));
        Assert.True(_parties.Invite(3, Entity(4), null));
    }

    [Fact]
    public void Promote_Rejections()
    {
        Assert.False(_parties.Promote(1, Entity(2)));
        Assert.Equal([new PartyRejected(PartyRejectReason.NotInParty)], SentTo(1));
        Form(1, 2);

        Assert.False(_parties.Promote(2, Entity(1)));
        Assert.False(_parties.Promote(1, Entity(5)));

        Assert.Equal([new PartyRejected(PartyRejectReason.NotMember)], SentTo(1));
        Assert.Equal([new PartyRejected(PartyRejectReason.NotLeader)], SentTo(2));
        Assert.Equal(1L, _parties.LeaderOf(2));
    }

    // Desconexão

    [Fact]
    public void Remove_LeavesSilentlyAndDropsTheInvites()
    {
        Form(1, 2, 3);
        Assert.True(_parties.Invite(1, Entity(4), null));
        Assert.True(_parties.Invite(6, Entity(5), null));
        _sessions.Sends.Clear();

        // Ana (líder) cai: Bia vira líder, o convite de Ana para Dora some.
        _parties.Remove(1);

        Assert.Empty(SentTo(1));
        var state = ExpectedState(2, 2, 3);
        Assert.Equal([state], SentTo(2));
        Assert.Equal([state], SentTo(3));
        Assert.Empty(SentTo(4));
        Assert.False(_parties.HasPendingInvite(4));
        Assert.True(_parties.HasPendingInvite(5));

        Assert.False(_parties.Respond(4, accept: true));
        Assert.Equal([new PartyRejected(PartyRejectReason.NoInvite)], SentTo(4));
    }

    [Fact]
    public void Remove_FromAPartyOfTwo_Disbands()
    {
        Form(1, 2);

        _parties.Remove(2);

        Assert.Equal([new PartyLeft(PartyLeftReason.Disbanded)], SentTo(1));
        Assert.Empty(SentTo(2));
        Assert.Equal(0, _parties.PartyCount);
    }

    [Fact]
    public void Remove_ReceivedInviteVanishesWithoutTellingTheInviter()
    {
        _parties.Invite(1, Entity(2), null);
        _sessions.Sends.Clear();

        _parties.Remove(2);
        _clock.Advance(TimeSpan.FromMinutes(1));
        _parties.Expire();

        Assert.Empty(_sessions.Sends);
        Assert.Equal(0, _parties.PendingInviteCount);
    }

    // Mensagens de sistema no chat de grupo

    [Fact]
    public void System_Accept_TellsEveryMemberAfterTheState()
    {
        Form(1, 2);
        _parties.Invite(1, Entity(3), null);
        _sessions.Sends.Clear();

        Assert.True(_parties.Respond(3, accept: true));

        foreach (var member in new long[] { 1, 2, 3 })
        {
            Assert.Equal(["Cael entrou no grupo."], SystemTo(member));
            var sent = _sessions.SentTo(member);
            Assert.IsType<PartyState>(sent[0]);
            Assert.IsType<ChatMessageReceived>(sent[1]);
        }
    }

    [Fact]
    public void System_FirstAccept_TellsBoth()
    {
        _parties.Invite(1, Entity(2), null);
        _sessions.Sends.Clear();

        _parties.Respond(2, accept: true);

        Assert.Equal(["Bia entrou no grupo."], SystemTo(1));
        Assert.Equal(["Bia entrou no grupo."], SystemTo(2));
    }

    [Fact]
    public void System_Decline_SendsNothing()
    {
        _parties.Invite(1, Entity(2), null);
        _parties.Respond(2, accept: false);

        Assert.Empty(SystemTo(1));
        Assert.Empty(SystemTo(2));
    }

    [Fact]
    public void System_LeaveByAMember_TellsWhoStaysButNotWhoLeft()
    {
        Form(1, 2, 3);

        _parties.Leave(2);

        Assert.Equal(["Bia saiu do grupo."], SystemTo(1));
        Assert.Equal(["Bia saiu do grupo."], SystemTo(3));
        Assert.Empty(SystemTo(2));
    }

    [Fact]
    public void System_LeaveByTheLeader_ThenTheNewLeader()
    {
        Form(1, 2, 3);

        _parties.Leave(1);

        Assert.Equal(["Ana saiu do grupo.", "Bia agora lidera o grupo."], SystemTo(2));
        Assert.Equal(["Ana saiu do grupo.", "Bia agora lidera o grupo."], SystemTo(3));
        Assert.Empty(SystemTo(1));
    }

    [Fact]
    public void System_Disband_TellsTheLastOneAfterPartyLeftWithoutNewLeader()
    {
        Form(1, 2);

        _parties.Leave(1);

        Assert.Equal(["Ana saiu do grupo."], SystemTo(2));
        Assert.Equal(
            [new PartyLeft(PartyLeftReason.Disbanded), new ChatMessageReceived(ChatChannel.Party, true, 0, string.Empty, "Ana saiu do grupo.")],
            _sessions.SentTo(2));
        Assert.Empty(SystemTo(1));
    }

    [Fact]
    public void System_Kick_TellsWhoStaysButNotTheKicked()
    {
        Form(1, 2, 3);

        _parties.Kick(1, Entity(2));

        Assert.Equal(["Bia foi expulso do grupo."], SystemTo(1));
        Assert.Equal(["Bia foi expulso do grupo."], SystemTo(3));
        Assert.Equal([new PartyLeft(PartyLeftReason.Kicked)], _sessions.SentTo(2));
    }

    [Fact]
    public void System_KickDisbanding_TellsOnlyTheLeader()
    {
        Form(1, 2);

        _parties.Kick(1, Entity(2));

        Assert.Equal(["Bia foi expulso do grupo."], SystemTo(1));
        Assert.Empty(SystemTo(2));
    }

    [Fact]
    public void System_Promote_TellsEveryMember()
    {
        Form(1, 2, 3);

        _parties.Promote(1, Entity(3));

        foreach (var member in new long[] { 1, 2, 3 })
        {
            Assert.Equal(["Cael agora lidera o grupo."], SystemTo(member));
        }
    }

    [Fact]
    public void System_Disconnect_UsesTheSavedNameEvenOffTheDirectory()
    {
        Form(1, 2, 3);

        // O diretório já não conhece Ana: o nome vem do grupo.
        _directory.Remove(1);
        _parties.Remove(1);

        Assert.Equal(["Ana saiu do grupo.", "Bia agora lidera o grupo."], SystemTo(2));
        Assert.Equal(["Ana saiu do grupo.", "Bia agora lidera o grupo."], SystemTo(3));
        Assert.Empty(SystemTo(1));
    }

    [Fact]
    public void System_PeriodicState_SendsNoChat()
    {
        Form(1, 2);

        _parties.SendAllStates();

        Assert.Empty(SystemTo(1));
        Assert.Empty(SystemTo(2));
    }

    // Estado

    [Fact]
    public void SendAllStates_GoesToEveryMemberOfEveryParty()
    {
        Form(1, 2);
        Form(3, 4);
        Assert.True(_parties.Invite(3, 0, "Gil"));
        Assert.True(_parties.Respond(7, accept: true));
        _sessions.Sends.Clear();

        _parties.SendAllStates();

        Assert.Equal([ExpectedState(1, 1, 2)], SentTo(1));
        Assert.Equal([ExpectedState(1, 1, 2)], SentTo(2));
        var other = ExpectedState(3, 3, 4, 7);
        Assert.Equal([other], SentTo(3));
        Assert.Equal([other], SentTo(4));
        Assert.Equal([other], SentTo(7));
        Assert.Empty(SentTo(5));
    }

    [Fact]
    public void PartyState_EqualsByContent()
    {
        var a = new PartyState(1, [new PartyMemberState(1, "Ana", "dk", 2, 500, 1000, Field, 3, 4)]);
        var b = new PartyState(1, [new PartyMemberState(1, "Ana", "dk", 2, 500, 1000, Field, 3, 4)]);

        Assert.Equal(a, b);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
        Assert.NotEqual(a, b with { LeaderEntityId = 2 });
        Assert.Contains("Ana", a.ToString(), StringComparison.Ordinal);
    }

    /// <summary>Diretório falso: jogadores com nome, zona e entidade 100 + sessão.</summary>
    private sealed class FakeDirectory : IPartyDirectory
    {
        private readonly Dictionary<long, (string Name, string Zone)> _players = new();

        public void Add(long sessionId, string name, string zone) => _players[sessionId] = (name, zone);

        public void Remove(long sessionId) => _players.Remove(sessionId);

        public PartyMemberState StateOf(long sessionId)
        {
            Assert.True(TryGetMemberState(sessionId, out var state));
            return state;
        }

        public bool TryGetPlayer(long sessionId, out string name, out int entityId)
        {
            if (_players.TryGetValue(sessionId, out var player))
            {
                name = player.Name;
                entityId = Entity(sessionId);
                return true;
            }

            name = string.Empty;
            entityId = 0;
            return false;
        }

        public bool TryFindByEntity(long askingSessionId, int entityId, out long sessionId)
        {
            sessionId = entityId - 100;
            return _players.TryGetValue(askingSessionId, out var asking)
                && _players.TryGetValue(sessionId, out var target)
                && asking.Zone == target.Zone;
        }

        public bool TryFindByName(string name, out long sessionId)
        {
            foreach (var (id, player) in _players)
            {
                if (CharacterNameRules.Normalize(player.Name) == CharacterNameRules.Normalize(name))
                {
                    sessionId = id;
                    return true;
                }
            }

            sessionId = 0;
            return false;
        }

        public bool TryGetMemberState(long sessionId, [NotNullWhen(true)] out PartyMemberState? state)
        {
            if (_players.TryGetValue(sessionId, out var player))
            {
                state = new PartyMemberState(
                    Entity(sessionId), player.Name, "dk", 1, 1000, 1000, player.Zone, (int)sessionId, 1);
                return true;
            }

            state = null;
            return false;
        }
    }
}
