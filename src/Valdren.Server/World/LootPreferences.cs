namespace Valdren.Server.World;

/// <summary>
/// Preferências de loot do personagem em jogo (ver
/// <c>docs/tecnico/2026-12-04-auto-loot.md</c>). A mesma instância acompanha
/// o personagem na troca de zona e no renascimento (como as missões e o
/// inventário); não vai ao banco: cada entrada no mundo cria uma nova.
/// </summary>
public sealed class LootPreferences
{
    /// <summary>
    /// Recolhimento automático do loot: ligado, o loot vai direto ao
    /// inventário; desligado, cai no chão como item do dono. Padrão ligado.
    /// PROVISÓRIO (docs/design/2026-12-04-valores-provisorios-auto-loot.md).
    /// </summary>
    public bool AutoLoot { get; set; } = true;
}
