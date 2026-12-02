using System.Buffers;

namespace Valdren.Shared.Messages;

/// <summary>
/// Monta mensagens a partir dos bytes recebidos de um socket: acumula o que
/// chega com <see cref="Append"/> e devolve cada quadro completo com
/// <see cref="TryRead"/>, guardando o resto de um quadro incompleto para a
/// próxima leitura. Usa <see cref="MessageCodec.TryDecode"/> e um buffer
/// próprio, sem <c>System.IO.Pipelines</c>. Não é seguro entre threads: deve
/// ser usado por uma só thread (a de leitura da rede).
/// </summary>
public sealed class FrameReader
{
    private byte[] _buffer;
    private int _start;
    private int _count;

    /// <summary>Cria o leitor com a capacidade inicial indicada, em bytes.</summary>
    public FrameReader(int initialCapacity = 4096)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(initialCapacity, 1);
        _buffer = new byte[initialCapacity];
    }

    /// <summary>Quantidade de bytes guardados que ainda não formaram mensagem.</summary>
    public int BufferedLength => _count;

    /// <summary>Acrescenta bytes recebidos ao fim do buffer.</summary>
    public void Append(ReadOnlySpan<byte> data)
    {
        if (data.IsEmpty)
        {
            return;
        }

        EnsureSpace(data.Length);
        data.CopyTo(_buffer.AsSpan(_start + _count));
        _count += data.Length;
    }

    /// <summary>
    /// Tenta tirar do buffer a próxima mensagem completa.
    /// </summary>
    /// <returns><c>false</c> quando ainda não há um quadro completo.</returns>
    /// <exception cref="InvalidDataException">
    /// Quadro inválido (repassada de <see cref="MessageCodec.TryDecode"/>).
    /// </exception>
    public bool TryRead(out IMessage? message)
    {
        var sequence = new ReadOnlySequence<byte>(_buffer, _start, _count);
        if (!MessageCodec.TryDecode(ref sequence, out message))
        {
            return false;
        }

        var consumed = _count - (int)sequence.Length;
        _start += consumed;
        _count -= consumed;
        if (_count == 0)
        {
            _start = 0;
        }

        return true;
    }

    private void EnsureSpace(int extra)
    {
        if (_start + _count + extra <= _buffer.Length)
        {
            return;
        }

        var needed = _count + extra;
        if (needed <= _buffer.Length)
        {
            // Cabe se os bytes pendentes forem para o começo do buffer.
            Buffer.BlockCopy(_buffer, _start, _buffer, 0, _count);
            _start = 0;
            return;
        }

        var newSize = _buffer.Length;
        while (newSize < needed)
        {
            newSize = checked(newSize * 2);
        }

        var bigger = new byte[newSize];
        Buffer.BlockCopy(_buffer, _start, bigger, 0, _count);
        _buffer = bigger;
        _start = 0;
    }
}
