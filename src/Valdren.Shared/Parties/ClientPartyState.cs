using Valdren.Shared.Messages;

namespace Valdren.Shared.Parties;

/// <summary>Convite de grupo pendente do próprio jogador, como o servidor mandou.</summary>
/// <param name="InviterEntityId">Id da entidade de quem convidou.</param>
/// <param name="InviterName">Nome de quem convidou.</param>
/// <param name="ExpiresInSeconds">Segundos até expirar, contados da chegada.</param>
public sealed record PendingPartyInvite(int InviterEntityId, string InviterName, int ExpiresInSeconds);

/// <summary>
/// Espelho, no cliente, do grupo do próprio jogador e do convite pendente
/// (ver <c>docs/tecnico/interface-de-chat-e-grupo.md</c>), montado só com as
/// mensagens do servidor: <see cref="PartyState"/>, <see cref="PartyLeft"/> e
/// <see cref="PartyInviteReceived"/>. O cliente não deduz: líder, membros e
/// ordem são sempre os do último <see cref="PartyState"/>. Sem Godot.
/// </summary>
public sealed class ClientPartyState
{
    private PartyMemberState[] _members = [];

    /// <summary>Se o próprio jogador está num grupo (o último estado tinha membros).</summary>
    public bool InParty => _members.Length > 0;

    /// <summary>Id da entidade do líder; 0 fora de grupo.</summary>
    public int LeaderEntityId { get; private set; }

    /// <summary>Membros na ordem recebida (o próprio incluído); vazio fora de grupo.</summary>
    public IReadOnlyList<PartyMemberState> Members => _members;

    /// <summary>Convite pendente; nulo sem convite.</summary>
    public PendingPartyInvite? PendingInvite { get; private set; }

    /// <summary>Troca líder e membros pelos recebidos, na ordem recebida (membros nulos são ignorados).</summary>
    public void Apply(PartyState message)
    {
        ArgumentNullException.ThrowIfNull(message);

        _members = (message.Members ?? []).Where(member => member is not null).ToArray();
        LeaderEntityId = _members.Length > 0 ? message.LeaderEntityId : 0;
    }

    /// <summary>O próprio jogador deixou o grupo: limpa líder e membros.</summary>
    public void Apply(PartyLeft message)
    {
        ArgumentNullException.ThrowIfNull(message);
        ClearParty();
    }

    /// <summary>Guarda o convite recebido, no lugar do anterior.</summary>
    public void Apply(PartyInviteReceived message)
    {
        ArgumentNullException.ThrowIfNull(message);
        PendingInvite = new PendingPartyInvite(
            message.InviterEntityId, message.InviterName ?? string.Empty, message.ExpiresInSeconds);
    }

    /// <summary>Se o próprio jogador (<paramref name="selfId"/>) é o líder do grupo.</summary>
    public bool IsLeader(int? selfId) => InParty && selfId is { } id && id == LeaderEntityId;

    /// <summary>Se a entidade está entre os membros (o próprio inclusive).</summary>
    public bool IsMember(int entityId) => TryGetMember(entityId, out _);

    /// <summary>Lê o membro com o id de entidade dado.</summary>
    /// <returns><c>false</c> se não há membro com esse id.</returns>
    public bool TryGetMember(int entityId, out PartyMemberState member)
    {
        foreach (var candidate in _members)
        {
            if (candidate.EntityId == entityId)
            {
                member = candidate;
                return true;
            }
        }

        member = null!;
        return false;
    }

    /// <summary>Tira o convite pendente.</summary>
    public void ClearInvite() => PendingInvite = null;

    /// <summary>Limpa só o grupo (líder e membros), mantendo o convite.</summary>
    public void ClearParty()
    {
        _members = [];
        LeaderEntityId = 0;
    }

    /// <summary>Volta ao estado vazio: sem grupo e sem convite.</summary>
    public void Clear()
    {
        ClearParty();
        ClearInvite();
    }
}
