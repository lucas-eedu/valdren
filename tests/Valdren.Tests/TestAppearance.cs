using Valdren.Shared.Appearance;
using Valdren.Shared.Items;
using Valdren.Shared.Messages;

namespace Valdren.Tests;

/// <summary>Atalhos do <see cref="EntityAppearance"/> nos testes que conferem a sequência de mensagens.</summary>
public static class TestAppearance
{
    /// <summary>Aparência de um jogador sem nada equipado, com a aparência padrão.</summary>
    public static EntityAppearance Empty(int entityId) =>
        new(entityId, Equipment.EmptyAppearance(), CharacterLookDefaults.Look);

    /// <summary>Uma aparência válida diferente da padrão em todas as opções.</summary>
    public static CharacterLook Other { get; } =
        new("feminino", "pele-escura", "penteado-cacheado", "cabelo-ruivo");
}
