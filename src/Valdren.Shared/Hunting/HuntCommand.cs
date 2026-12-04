using Valdren.Shared.Messages;

namespace Valdren.Shared.Hunting;

/// <summary>Tipo de pedido que o macro de caça pede ao cliente para mandar.</summary>
public enum HuntCommandKind
{
    /// <summary><c>MoveIntent(Direction)</c>.</summary>
    Move,

    /// <summary><c>SelectTarget(EntityId)</c>.</summary>
    SelectTarget,

    /// <summary><c>ClearTarget</c>.</summary>
    ClearTarget,

    /// <summary><c>UseSkill(SkillId, EntityId)</c>.</summary>
    UseSkill,

    /// <summary><c>UseSkillAtPoint(SkillId, X, Y)</c>.</summary>
    UseSkillAtPoint,

    /// <summary><c>UseItem(ItemId)</c>.</summary>
    UseItem,
}

/// <summary>
/// Um pedido do macro de caça, feito pelo cliente com as mesmas mensagens
/// das teclas e cliques: o servidor valida cada um como ação normal.
/// </summary>
/// <param name="Kind">Tipo.</param>
/// <param name="Direction">Direção (<see cref="HuntCommandKind.Move"/>).</param>
/// <param name="EntityId">Alvo (<see cref="HuntCommandKind.SelectTarget"/> e <see cref="HuntCommandKind.UseSkill"/>).</param>
/// <param name="SkillId">Skill (<see cref="HuntCommandKind.UseSkill"/> e <see cref="HuntCommandKind.UseSkillAtPoint"/>).</param>
/// <param name="ItemId">Item (<see cref="HuntCommandKind.UseItem"/>).</param>
/// <param name="X">Coluna (<see cref="HuntCommandKind.UseSkillAtPoint"/>).</param>
/// <param name="Y">Linha (<see cref="HuntCommandKind.UseSkillAtPoint"/>).</param>
public readonly record struct HuntCommand(
    HuntCommandKind Kind,
    Direction Direction = Direction.None,
    int EntityId = 0,
    string? SkillId = null,
    string? ItemId = null,
    int X = 0,
    int Y = 0)
{
    /// <summary><c>MoveIntent</c> na direção.</summary>
    public static HuntCommand Move(Direction direction) => new(HuntCommandKind.Move, Direction: direction);

    /// <summary><c>SelectTarget</c> da entidade.</summary>
    public static HuntCommand Select(int entityId) => new(HuntCommandKind.SelectTarget, EntityId: entityId);

    /// <summary><c>ClearTarget</c>.</summary>
    public static HuntCommand Clear() => new(HuntCommandKind.ClearTarget);

    /// <summary><c>UseSkill</c> na entidade.</summary>
    public static HuntCommand Skill(string skillId, int entityId) =>
        new(HuntCommandKind.UseSkill, EntityId: entityId, SkillId: skillId);

    /// <summary><c>UseSkillAtPoint</c> no tile.</summary>
    public static HuntCommand SkillAt(string skillId, int x, int y) =>
        new(HuntCommandKind.UseSkillAtPoint, SkillId: skillId, X: x, Y: y);

    /// <summary><c>UseItem</c> do item.</summary>
    public static HuntCommand Item(string itemId) => new(HuntCommandKind.UseItem, ItemId: itemId);
}

/// <summary>Por que o macro de caça parou.</summary>
public enum HuntStopReason
{
    /// <summary>Pelo jogador: tecla de movimento, clique no chão, duplo clique de missão, <c>/cacar</c> ou o painel.</summary>
    Manual,

    /// <summary>O próprio jogador morreu.</summary>
    Died,

    /// <summary>O jogador trocou de zona.</summary>
    LeftZone,

    /// <summary>O jogador ficou fora da área de caça.</summary>
    OutOfArea,
}

/// <summary>Resultado de <see cref="HuntMacro.Start"/>.</summary>
public enum HuntStartResult
{
    /// <summary>Ligado.</summary>
    Started,

    /// <summary>Recusado: o jogador está morto.</summary>
    Dead,

    /// <summary>Recusado: a zona é segura.</summary>
    SafeZone,

    /// <summary>Recusado: sem zona ou grade carregada.</summary>
    NotReady,
}

/// <summary>O que mandar agora e, se o macro parou, o motivo.</summary>
/// <param name="Commands">Pedidos a mandar, na ordem.</param>
/// <param name="Stopped">Motivo da parada; <c>null</c> se ele segue ligado (ou já estava desligado).</param>
public sealed record HuntUpdate(IReadOnlyList<HuntCommand> Commands, HuntStopReason? Stopped)
{
    /// <summary>Nada a mandar, sem parada.</summary>
    public static HuntUpdate Nothing { get; } = new([], null);
}
