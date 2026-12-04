namespace Valdren.Shared.Parties;

/// <summary>Um membro do grupo a desenhar no minimapa, no tile do último estado.</summary>
/// <param name="EntityId">Id da entidade do membro.</param>
/// <param name="X">Coluna do tile.</param>
/// <param name="Y">Fileira do tile.</param>
public readonly record struct PartyMapPoint(int EntityId, int X, int Y);

/// <summary>
/// Escolha dos membros do grupo que aparecem no minimapa (ver
/// <c>docs/tecnico/interface-de-chat-e-grupo.md</c>): só os outros membros na
/// zona atual. Sem Godot.
/// </summary>
public static class PartyMapPoints
{
    /// <summary>
    /// Os outros membros (sem <paramref name="selfId"/>) cuja zona é igual a
    /// <paramref name="currentZoneId"/> (comparação ordinal), na ordem do
    /// grupo, com o tile do último estado. Zona nula ou sem grupo: vazio.
    /// </summary>
    public static IReadOnlyList<PartyMapPoint> MembersToShow(
        ClientPartyState state, string? currentZoneId, int? selfId)
    {
        ArgumentNullException.ThrowIfNull(state);

        if (currentZoneId is null || !state.InParty)
        {
            return [];
        }

        var points = new List<PartyMapPoint>();
        foreach (var member in state.Members)
        {
            if (member.EntityId == selfId || !string.Equals(member.ZoneId, currentZoneId, StringComparison.Ordinal))
            {
                continue;
            }

            points.Add(new PartyMapPoint(member.EntityId, member.X, member.Y));
        }

        return points;
    }
}
