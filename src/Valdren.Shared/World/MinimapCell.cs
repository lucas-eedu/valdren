namespace Valdren.Shared.World;

/// <summary>Classe de um tile da zona no minimapa.</summary>
public enum MinimapCell : byte
{
    /// <summary>Tile livre (passável).</summary>
    Free = 0,

    /// <summary>Tile bloqueado pela camada <c>colisao</c>.</summary>
    Blocked = 1,

    /// <summary>Tile dentro do retângulo de alguma saída (vence o bloqueio).</summary>
    Exit = 2,
}
