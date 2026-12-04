using System.Globalization;
using Valdren.Shared.Data;
using Valdren.Shared.Items;

namespace Valdren.Shared.ActionBar;

/// <summary>
/// Textos curtos, em português, da barra de ação, do livro de skills, da
/// troca de teclas, das recusas de item e das dicas. PROVISÓRIOS (ver
/// <c>docs/design/2026-12-04-valores-provisorios-barra-de-acao.md</c>).
/// </summary>
public static class ActionBarTexts
{
    /// <summary>Título do livro de skills.</summary>
    public const string SkillBookTitle = "Livro de skills";

    /// <summary>Botão que abre a troca de teclas.</summary>
    public const string KeysButton = "Teclas";

    /// <summary>Botão que volta às teclas padrão.</summary>
    public const string RestoreDefaults = "Restaurar padrão";

    /// <summary>Aviso enquanto espera a tecla nova.</summary>
    public const string PressNewKey = "Aperte a nova tecla. Esc cancela.";

    /// <summary>Tecla reservada (ou não aceita) na troca.</summary>
    public const string ReservedKey = "Esta tecla já tem outra função.";

    /// <summary>Dica da skill ainda não aprendida no livro.</summary>
    public const string LearnFromMaster = "Aprenda com o mestre da classe.";

    /// <summary>Recusa local: consumível sem unidade no inventário.</summary>
    public const string NoItem = "Você não tem este item.";

    /// <summary>Botão de fechar das janelas.</summary>
    public const string Close = "Fechar";

    /// <summary>Dica do uso automático.</summary>
    public static string AutoUse(bool on) => on ? "Uso automático: ligado" : "Uso automático: desligado";

    /// <summary>Nível exigido de uma skill no livro.</summary>
    public static string SkillLevel(int level) => $"Nível {Number(level)}";

    /// <summary>Linha de um espaço na troca de teclas.</summary>
    public static string SlotKeyLine(int slot, string keyLabel) => $"Espaço {Number(slot + 1)}: {keyLabel}";

    /// <summary>
    /// Texto da recusa de usar um item. Em <see cref="ItemUseRejectReason.AlreadyFull"/>,
    /// o texto depende do que o item restaura (só vida, só mana ou as duas).
    /// </summary>
    /// <param name="reason">Motivo.</param>
    /// <param name="item">Item pedido, se o cliente o conhece.</param>
    public static string ItemUseRejected(ItemUseRejectReason reason, ItemData? item) => reason switch
    {
        ItemUseRejectReason.NotInInventory => NoItem,
        ItemUseRejectReason.OnCooldown => "Item em recarga.",
        ItemUseRejectReason.AlreadyFull => item?.Consumable switch
        {
            { RestoreHp: > 0, RestoreMp: <= 0 } => "Sua vida já está cheia.",
            { RestoreHp: <= 0, RestoreMp: > 0 } => "Sua mana já está cheia.",
            _ => "Vida e mana já estão cheias.",
        },
        _ => "Este item não pode ser usado.",
    };

    /// <summary>
    /// Tempo restante de um buff: segundos arredondados para cima
    /// (<c>"12s"</c>); a partir de 60 s, minutos arredondados para cima
    /// (<c>"2m"</c>).
    /// </summary>
    public static string BuffTime(long remainingMs)
    {
        var seconds = CooldownSweep.Seconds(remainingMs);
        return seconds >= 60 ? $"{Number((seconds + 59) / 60)}m" : $"{Number(seconds)}s";
    }

    /// <summary>Marca dos buffs que não cabem na fileira.</summary>
    public static string MoreBuffs(int hidden) => $"+{Number(hidden)}";

    /// <summary>Vida ou mana no formato "atual / máximo".</summary>
    public static string Resource(int current, int max) => $"{Number(current)} / {Number(max)}";

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
}
