using Valdren.Shared.Items;
using Valdren.Shared.Messages;

namespace Valdren.Tests;

/// <summary>Atalhos do <see cref="EntityAppearance"/> nos testes que conferem a sequência de mensagens.</summary>
public static class TestAppearance
{
    /// <summary>Aparência de um jogador sem nada equipado.</summary>
    public static EntityAppearance Empty(int entityId) => new(entityId, Equipment.EmptyAppearance());
}
