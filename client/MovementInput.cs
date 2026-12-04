using Godot;
using Valdren.Shared.Messages;
using Valdren.Shared.World;

namespace Valdren.Client;

/// <summary>
/// Lê W, A, S e D pelas teclas físicas (mesma posição em qualquer layout) e
/// converte em <see cref="Direction"/>. Teclas opostas se anulam; duas
/// adjacentes dão diagonal. Guarda a última direção enviada para dizer quando
/// ela mudou.
/// </summary>
public sealed class MovementInput
{
    /// <summary>Última direção informada como enviada.</summary>
    public Direction LastSent { get; private set; } = Direction.None;

    /// <summary>Lê a direção atual das teclas.</summary>
    public static Direction ReadCurrent()
    {
        var x = 0;
        var y = 0;
        if (Input.IsPhysicalKeyPressed(Key.W))
        {
            y -= 1;
        }

        if (Input.IsPhysicalKeyPressed(Key.S))
        {
            y += 1;
        }

        if (Input.IsPhysicalKeyPressed(Key.A))
        {
            x -= 1;
        }

        if (Input.IsPhysicalKeyPressed(Key.D))
        {
            x += 1;
        }

        return DirectionInput.FromAxes(x, y);
    }

    /// <summary>
    /// Lê as teclas e diz se a direção mudou em relação à última enviada; se
    /// mudou, passa a considerá-la enviada. Com <paramref name="blocked"/>
    /// (por exemplo, enquanto o jogador digita no chat), a direção tratada é
    /// <see cref="Direction.None"/>: quem andava para uma vez e as teclas não
    /// movem; ao desbloquear, a direção segurada volta a ser enviada.
    /// </summary>
    public bool TryGetChange(bool blocked, out Direction direction)
    {
        direction = blocked ? Direction.None : ReadCurrent();
        if (direction == LastSent)
        {
            return false;
        }

        LastSent = direction;
        return true;
    }

    /// <summary>Volta ao estado parado, sem enviar nada (nova conexão).</summary>
    public void Reset() => LastSent = Direction.None;
}
