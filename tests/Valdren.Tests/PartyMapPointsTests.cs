using Valdren.Shared.Messages;
using Valdren.Shared.Parties;

namespace Valdren.Tests;

/// <summary>
/// Membros do grupo no minimapa (<see cref="PartyMapPoints"/>): só os outros
/// membros na zona atual, na ordem do grupo.
/// </summary>
public class PartyMapPointsTests
{
    private static ClientPartyState StateWith(params PartyMemberState[] members)
    {
        var state = new ClientPartyState();
        state.Apply(new PartyState(members[0].EntityId, members));
        return state;
    }

    private static PartyMemberState Member(int id, string zone, int x, int y) =>
        new(id, $"M{id}", "guerreiro", 5, 1000, 1000, zone, x, y);

    [Fact]
    public void OnlyOtherMembersInTheCurrentZone_InTheGroupOrder()
    {
        var state = StateWith(
            Member(1, "vila-de-tharn", 1, 1),
            Member(4, "vila-de-tharn", 4, 4),
            Member(2, "pastos-do-moinho", 2, 2),
            Member(3, "vila-de-tharn", 3, 3));

        var shown = PartyMapPoints.MembersToShow(state, "vila-de-tharn", 1);

        Assert.Equal([new PartyMapPoint(4, 4, 4), new PartyMapPoint(3, 3, 3)], shown);
    }

    [Fact]
    public void ZoneComparison_IsOrdinal()
    {
        var state = StateWith(Member(1, "vila-de-tharn", 1, 1), Member(2, "Vila-de-Tharn", 2, 2));

        Assert.Empty(PartyMapPoints.MembersToShow(state, "vila-de-tharn", 1));
    }

    [Fact]
    public void NullZone_OrNoParty_ReturnsNothing()
    {
        var state = StateWith(Member(1, "vila-de-tharn", 1, 1), Member(2, "vila-de-tharn", 2, 2));

        Assert.Empty(PartyMapPoints.MembersToShow(state, null, 1));
        Assert.Empty(PartyMapPoints.MembersToShow(new ClientPartyState(), "vila-de-tharn", 1));
    }

    [Fact]
    public void WithoutSelfId_EveryMemberInTheZoneIsShown()
    {
        var state = StateWith(Member(1, "vila-de-tharn", 1, 1), Member(2, "vila-de-tharn", 2, 2));

        Assert.Equal(2, PartyMapPoints.MembersToShow(state, "vila-de-tharn", null).Count);
    }
}
