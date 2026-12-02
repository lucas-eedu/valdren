using System.Buffers;
using System.Buffers.Binary;
using MemoryPack;

namespace Valdren.Shared.Messages;

/// <summary>
/// Codifica e decodifica mensagens em quadros para TCP: 4 bytes com o tamanho
/// do conteúdo (inteiro sem sinal, little-endian) seguidos do conteúdo
/// serializado com MemoryPack.
/// </summary>
public static class MessageCodec
{
    /// <summary>Tamanho do prefixo de cada quadro, em bytes.</summary>
    public const int HeaderLength = 4;

    /// <summary>
    /// Serializa a mensagem e devolve o quadro completo (prefixo + conteúdo).
    /// </summary>
    /// <exception cref="ArgumentNullException">Mensagem nula.</exception>
    /// <exception cref="InvalidDataException">
    /// Conteúdo maior que <see cref="Protocol.MaxFrameLength"/>.
    /// </exception>
    public static byte[] Encode(IMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);

        var payload = MemoryPackSerializer.Serialize(message);
        if (payload.Length > Protocol.MaxFrameLength)
        {
            throw new InvalidDataException(
                $"Mensagem com {payload.Length} bytes passa do limite de {Protocol.MaxFrameLength} bytes por quadro.");
        }

        var frame = new byte[HeaderLength + payload.Length];
        BinaryPrimitives.WriteUInt32LittleEndian(frame, (uint)payload.Length);
        payload.CopyTo(frame.AsSpan(HeaderLength));
        return frame;
    }

    /// <summary>
    /// Tenta ler um quadro do início do buffer. Com quadro completo, devolve a
    /// mensagem e avança o buffer só até o fim desse quadro. Com quadro
    /// incompleto, devolve <c>false</c> e não consome nada.
    /// </summary>
    /// <exception cref="InvalidDataException">
    /// Tamanho declarado maior que <see cref="Protocol.MaxFrameLength"/>,
    /// conteúdo que não forma uma mensagem válida (qualquer falha da
    /// desserialização, exceto falta de memória, com a exceção original em
    /// <see cref="Exception.InnerException"/>) ou conteúdo nulo. Quando lança,
    /// o buffer não é avançado.
    /// </exception>
    public static bool TryDecode(ref ReadOnlySequence<byte> buffer, out IMessage? message)
    {
        message = null;
        if (buffer.Length < HeaderLength)
        {
            return false;
        }

        Span<byte> header = stackalloc byte[HeaderLength];
        buffer.Slice(0, HeaderLength).CopyTo(header);
        var length = BinaryPrimitives.ReadUInt32LittleEndian(header);
        if (length > Protocol.MaxFrameLength)
        {
            throw new InvalidDataException(
                $"Quadro declara {length} bytes e passa do limite de {Protocol.MaxFrameLength} bytes.");
        }

        var frameLength = HeaderLength + (long)length;
        if (buffer.Length < frameLength)
        {
            return false;
        }

        var payload = buffer.Slice(HeaderLength, length);
        IMessage? decoded;
        try
        {
            decoded = MemoryPackSerializer.Deserialize<IMessage>(payload);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Bytes malformados podem fazer a desserialização lançar vários tipos
            // de exceção (MemoryPackSerializationException, ArgumentOutOfRangeException,
            // IndexOutOfRangeException, OverflowException...). Todos viram
            // InvalidDataException, para quem lê a rede tratar um único tipo.
            // Falta de memória não é dado malformado e segue adiante.
            throw new InvalidDataException("Conteúdo do quadro não é uma mensagem válida do protocolo.", ex);
        }

        message = decoded ?? throw new InvalidDataException("Quadro sem mensagem (conteúdo nulo).");
        buffer = buffer.Slice(frameLength);
        return true;
    }
}
