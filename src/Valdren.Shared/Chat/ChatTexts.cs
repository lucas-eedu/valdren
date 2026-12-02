namespace Valdren.Shared.Chat;

/// <summary>
/// Textos das mensagens de sistema do grupo no chat (ver
/// <c>docs/tecnico/chat.md</c>). PROVISÓRIO: ver
/// <c>docs/design/2026-12-02-valores-provisorios-chat.md</c>.
/// </summary>
public static class ChatTexts
{
    /// <summary>Alguém entrou no grupo. PROVISÓRIO.</summary>
    public static string PartyJoined(string name) => $"{name} entrou no grupo.";

    /// <summary>Alguém saiu do grupo (por pedido ou desconexão). PROVISÓRIO.</summary>
    public static string PartyLeft(string name) => $"{name} saiu do grupo.";

    /// <summary>Alguém foi expulso do grupo. PROVISÓRIO.</summary>
    public static string PartyKicked(string name) => $"{name} foi expulso do grupo.";

    /// <summary>Alguém passou a liderar o grupo. PROVISÓRIO.</summary>
    public static string PartyNewLeader(string name) => $"{name} agora lidera o grupo.";
}
