using Valdren.Shared.Messages;
using Valdren.Shared.Parties;

namespace Valdren.Tests;

/// <summary>
/// Espelho do grupo no cliente (<see cref="ClientPartyState"/>): o último
/// <see cref="PartyState"/> vale inteiro, <see cref="PartyLeft"/> limpa e o
/// convite pendente é o último recebido.
/// </summary>
public class ClientPartyStateTests
{
    private static PartyMemberState Member(int id, string name, string zone = "vila-de-tharn", int x = 1, int y = 2) =>
        new(id, name, "guerreiro", 5, 1000, 800, zone, x, y);

    [Fact]
    public void Starts_Empty()
    {
        var state = new ClientPartyState();

        Assert.False(state.InParty);
        Assert.Empty(state.Members);
        Assert.Equal(0, state.LeaderEntityId);
        Assert.Null(state.PendingInvite);
    }

    [Fact]
    public void PartyState_ReplacesEverything_InTheReceivedOrder()
    {
        var state = new ClientPartyState();
        state.Apply(new PartyState(1, [Member(1, "Aria"), Member(2, "Bran")]));
        state.Apply(new PartyState(2, [Member(3, "Cora"), Member(2, "Bran"), Member(1, "Aria")]));

        Assert.True(state.InParty);
        Assert.Equal(2, state.LeaderEntityId);
        Assert.Equal([3, 2, 1], state.Members.Select(member => member.EntityId));
    }

    [Fact]
    public void PartyState_WithoutMembers_IsNotAParty()
    {
        var state = new ClientPartyState();
        state.Apply(new PartyState(1, []));

        Assert.False(state.InParty);
        Assert.Equal(0, state.LeaderEntityId);
    }

    [Fact]
    public void PartyLeft_Clears()
    {
        var state = new ClientPartyState();
        state.Apply(new PartyState(1, [Member(1, "Aria"), Member(2, "Bran")]));

        state.Apply(new PartyLeft(PartyLeftReason.Kicked));

        Assert.False(state.InParty);
        Assert.Empty(state.Members);
        Assert.Equal(0, state.LeaderEntityId);
    }

    [Fact]
    public void IsLeader_FollowsTheLastState()
    {
        var state = new ClientPartyState();
        Assert.False(state.IsLeader(1));

        state.Apply(new PartyState(1, [Member(1, "Aria"), Member(2, "Bran")]));
        Assert.True(state.IsLeader(1));
        Assert.False(state.IsLeader(2));
        Assert.False(state.IsLeader(null));

        state.Apply(new PartyState(2, [Member(1, "Aria"), Member(2, "Bran")]));
        Assert.False(state.IsLeader(1));
        Assert.True(state.IsLeader(2));
    }

    [Fact]
    public void TryGetMember_FindsByEntityId()
    {
        var state = new ClientPartyState();
        state.Apply(new PartyState(1, [Member(1, "Aria"), Member(2, "Bran")]));

        Assert.True(state.TryGetMember(2, out var member));
        Assert.Equal("Bran", member.Name);
        Assert.True(state.IsMember(1));
        Assert.False(state.TryGetMember(9, out _));
        Assert.False(state.IsMember(9));
    }

    [Fact]
    public void Invite_IsKept_Replaced_AndCleared()
    {
        var state = new ClientPartyState();
        state.Apply(new PartyInviteReceived(4, "Dara", 30));
        Assert.Equal(new PendingPartyInvite(4, "Dara", 30), state.PendingInvite);

        state.Apply(new PartyInviteReceived(5, "Edo", 25));
        Assert.Equal(new PendingPartyInvite(5, "Edo", 25), state.PendingInvite);

        state.ClearInvite();
        Assert.Null(state.PendingInvite);
    }

    [Fact]
    public void Clear_RemovesPartyAndInvite()
    {
        var state = new ClientPartyState();
        state.Apply(new PartyState(1, [Member(1, "Aria"), Member(2, "Bran")]));
        state.Apply(new PartyInviteReceived(4, "Dara", 30));

        state.Clear();

        Assert.False(state.InParty);
        Assert.Null(state.PendingInvite);
    }
}
