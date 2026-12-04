namespace Valdren.Shared.Appearance;

/// <summary>
/// Posição de uma camada na pilha do boneco. Capa, arma e escudo têm parte de
/// trás e da frente; as demais peças têm uma posição só.
/// </summary>
public enum LayerSlot
{
    /// <summary>Parte de trás da capa.</summary>
    CapeBack,

    /// <summary>Parte de trás da arma.</summary>
    WeaponBack,

    /// <summary>Parte de trás do escudo.</summary>
    ShieldBack,

    /// <summary>Corpo.</summary>
    Body,

    /// <summary>Pernas (calça).</summary>
    Legs,

    /// <summary>Pés (botas), por cima da calça.</summary>
    Feet,

    /// <summary>Torso.</summary>
    Torso,

    /// <summary>Luvas.</summary>
    Gloves,

    /// <summary>Cabeça.</summary>
    Head,

    /// <summary>Cabelo.</summary>
    Hair,

    /// <summary>Elmo.</summary>
    Helmet,

    /// <summary>Parte da frente da capa.</summary>
    CapeFront,

    /// <summary>Parte da frente do escudo.</summary>
    ShieldFront,

    /// <summary>Parte da frente da arma.</summary>
    WeaponFront,
}

/// <summary>
/// Ordem de desenho das camadas, de trás para a frente, por direção. Hoje é a
/// mesma nas 4 direções (PROVISÓRIO): as folhas de trás e da frente do LPC já
/// resolvem o que fica atrás ou na frente do corpo em cada direção. A tabela
/// por direção fica para a arte final poder mudar a ordem numa direção só.
/// </summary>
public static class LayerOrder
{
    private static readonly IReadOnlyList<LayerSlot> Default =
    [
        LayerSlot.CapeBack,
        LayerSlot.WeaponBack,
        LayerSlot.ShieldBack,
        LayerSlot.Body,
        LayerSlot.Legs,
        LayerSlot.Feet,
        LayerSlot.Torso,
        LayerSlot.Gloves,
        LayerSlot.Head,
        LayerSlot.Hair,
        LayerSlot.Helmet,
        LayerSlot.CapeFront,
        LayerSlot.ShieldFront,
        LayerSlot.WeaponFront,
    ];

    /// <summary>As posições em ordem de desenho (de trás para a frente) na direção.</summary>
    public static IReadOnlyList<LayerSlot> For(SpriteFacing facing) => facing switch
    {
        SpriteFacing.Up or SpriteFacing.Left or SpriteFacing.Down or SpriteFacing.Right => Default,
        _ => throw new ArgumentOutOfRangeException(nameof(facing), facing, null),
    };

    /// <summary>Índice da posição na ordem de desenho da direção (menor = mais atrás).</summary>
    public static int IndexOf(SpriteFacing facing, LayerSlot slot)
    {
        var order = For(facing);
        for (var i = 0; i < order.Count; i++)
        {
            if (order[i] == slot)
            {
                return i;
            }
        }

        throw new ArgumentOutOfRangeException(nameof(slot), slot, null);
    }
}
