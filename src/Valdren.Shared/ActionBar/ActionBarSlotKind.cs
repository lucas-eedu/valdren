namespace Valdren.Shared.ActionBar;

/// <summary>Tipo do conteúdo de um espaço da barra de ação.</summary>
public enum ActionBarSlotKind : byte
{
    /// <summary>Espaço vazio.</summary>
    Empty = 0,

    /// <summary>Uma skill aprendida (id de <c>data/skills.json</c>).</summary>
    Skill = 1,

    /// <summary>Um consumível (id de <c>data/items.json</c>, tipo <c>consumivel</c>).</summary>
    Item = 2,
}
