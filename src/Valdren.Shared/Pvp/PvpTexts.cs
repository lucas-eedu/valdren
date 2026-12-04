namespace Valdren.Shared.Pvp;

/// <summary>
/// Textos curtos, em português, do PvP no cliente. PROVISÓRIOS, decididos
/// por delegação, a revisar (ver
/// <c>docs/design/2026-12-04-valores-provisorios-pvp.md</c>).
/// </summary>
public static class PvpTexts
{
    /// <summary>Aviso ao entrar numa zona segura.</summary>
    public const string SafeZoneEntered = "Você entrou numa zona segura.";

    /// <summary>Aviso ao sair da zona segura.</summary>
    public const string SafeZoneLeft = "Você saiu da zona segura. Aqui outros jogadores podem atacar.";

    /// <summary>Karma zerado.</summary>
    public const string KarmaCleared = "Seu karma foi limpo.";

    /// <summary>Recusa do NPC a quem tem karma.</summary>
    public const string NpcRefusal = "Ninguém aqui fala com quem carrega sangue inocente.";

    /// <summary>Item "Atacar" do menu do botão direito sobre outro jogador.</summary>
    public const string AttackMenu = "Atacar";

    /// <summary>
    /// Aviso da troca de zona: entrar numa segura vinda de uma não segura, ou
    /// sair de uma segura para uma não segura.
    /// </summary>
    /// <param name="previousSafe">Se a zona anterior era segura; <c>null</c> na primeira entrada.</param>
    /// <param name="currentSafe">Se a zona nova é segura.</param>
    /// <returns>O aviso; <c>null</c> sem mudança e na primeira entrada.</returns>
    public static string? SafeZoneNotice(bool? previousSafe, bool currentSafe)
    {
        if (previousSafe is not { } previous || previous == currentSafe)
        {
            return null;
        }

        return currentSafe ? SafeZoneEntered : SafeZoneLeft;
    }

    /// <summary>Linha do karma: o valor novo, ou a limpeza em 0.</summary>
    /// <param name="karma">Karma atual.</param>
    public static string KarmaNow(int karma) => karma > 0 ? $"Seu karma agora é {karma}." : KarmaCleared;

    /// <summary>Linha do item derrubado na morte; o <c>x{q}</c> só entra com quantidade maior que 1.</summary>
    /// <param name="itemName">Nome do item.</param>
    /// <param name="quantity">Quantidade.</param>
    public static string ItemDropped(string itemName, int quantity) =>
        quantity > 1 ? $"Você derrubou {itemName} x{quantity} ao morrer." : $"Você derrubou {itemName} ao morrer.";
}
