using MemoryPack;

namespace Valdren.Shared.ActionBar;

/// <summary>
/// Um espaço da barra de ação: o número, o tipo, o id da skill ou do item e
/// a marca de uso automático. Vai no <c>ActionBarState</c> e na cópia de
/// salvamento. Não é uma mensagem: não entra na união.
/// </summary>
/// <param name="Slot">Espaço (0 a 23).</param>
/// <param name="Kind">Tipo do conteúdo.</param>
/// <param name="RefId">Id da skill ou do item; <c>""</c> no espaço vazio.</param>
/// <param name="AutoUse">Marca de uso automático (o uso de fato é da #232).</param>
[MemoryPackable]
public sealed partial record ActionBarEntry(int Slot, ActionBarSlotKind Kind, string RefId, bool AutoUse)
{
    /// <summary>Se o espaço está vazio.</summary>
    [MemoryPackIgnore]
    public bool IsEmpty => Kind == ActionBarSlotKind.Empty;

    /// <summary>Espaço vazio com o número dado.</summary>
    public static ActionBarEntry EmptyAt(int slot) => new(slot, ActionBarSlotKind.Empty, string.Empty, false);
}
