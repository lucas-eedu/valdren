using System.Buffers.Binary;
using Valdren.Shared;
using Valdren.Shared.Messages;

namespace Valdren.Tests;

public class FrameReaderTests
{
    [Fact]
    public void WholeFrame_ReturnsMessage()
    {
        var original = new EntitySpawned(7, "Aldric", 3, 4);
        var reader = new FrameReader();

        reader.Append(MessageCodec.Encode(original));

        Assert.True(reader.TryRead(out var message));
        Assert.Equal(original, message);
        Assert.False(reader.TryRead(out _));
        Assert.Equal(0, reader.BufferedLength);
    }

    [Fact]
    public void FrameSplitIntoSingleBytes_ReturnsMessageOnlyAtTheEnd()
    {
        var original = new ClientHello(Protocol.Version, "Aldric");
        var frame = MessageCodec.Encode(original);
        var reader = new FrameReader(initialCapacity: 2);

        for (var i = 0; i < frame.Length - 1; i++)
        {
            reader.Append(frame.AsSpan(i, 1));
            Assert.False(reader.TryRead(out _));
        }

        reader.Append(frame.AsSpan(frame.Length - 1, 1));

        Assert.True(reader.TryRead(out var message));
        Assert.Equal(original, message);
    }

    [Fact]
    public void TwoFramesInOneAppend_ReturnsBothInOrder()
    {
        var first = new EntityMoved(1, 4, 3, 250);
        var second = new EntityDespawned(2);
        var bytes = MessageCodec.Encode(first).Concat(MessageCodec.Encode(second)).ToArray();
        var reader = new FrameReader();

        reader.Append(bytes);

        Assert.True(reader.TryRead(out var a));
        Assert.True(reader.TryRead(out var b));
        Assert.False(reader.TryRead(out _));
        Assert.Equal(first, a);
        Assert.Equal(second, b);
    }

    [Fact]
    public void IncompleteFrame_ReturnsNothingAndKeepsBytes()
    {
        var frame = MessageCodec.Encode(new ServerWelcome(1, "vila-de-tharn"));
        var reader = new FrameReader();

        reader.Append(frame.AsSpan(0, frame.Length - 1));

        Assert.False(reader.TryRead(out var message));
        Assert.Null(message);
        Assert.Equal(frame.Length - 1, reader.BufferedLength);
    }

    [Fact]
    public void FrameAfterPartialRead_KeepsRemainder()
    {
        var first = new ServerWelcome(1, "vila-de-tharn");
        var second = new EntitySpawned(1, "Aldric", 3, 3);
        var secondFrame = MessageCodec.Encode(second);
        var reader = new FrameReader(initialCapacity: 8);

        reader.Append(MessageCodec.Encode(first).Concat(secondFrame.Take(3)).ToArray());
        Assert.True(reader.TryRead(out var a));
        Assert.False(reader.TryRead(out _));

        reader.Append(secondFrame.AsSpan(3));
        Assert.True(reader.TryRead(out var b));
        Assert.Equal(first, a);
        Assert.Equal(second, b);
    }

    [Fact]
    public void InvalidPayload_ThrowsInvalidDataException()
    {
        // Conteúdo de 1 byte com uma tag de união que não existe.
        byte[] frame = [1, 0, 0, 0, 250];
        var reader = new FrameReader();

        reader.Append(frame);

        Assert.Throws<InvalidDataException>(() => reader.TryRead(out _));
    }

    [Fact]
    public void OversizedLength_ThrowsInvalidDataException()
    {
        var header = new byte[MessageCodec.HeaderLength];
        BinaryPrimitives.WriteUInt32LittleEndian(header, (uint)Protocol.MaxFrameLength + 1);
        var reader = new FrameReader();

        reader.Append(header);

        Assert.Throws<InvalidDataException>(() => reader.TryRead(out _));
    }
}
