using Valdren.Server.Chat;
using Valdren.Server.Parties;
using Valdren.Shared.Chat;
using Valdren.Shared.Messages;

namespace Valdren.Tests;

/// <summary>
/// Chat sem rede nem mundo (ver <c>docs/tecnico/chat.md</c>):
/// <see cref="ChatManager"/> com <see cref="FakeClock"/>, rede num
/// <see cref="RecordingSessionControl"/>, diretório e grupos falsos. A
/// sessão N tem a entidade 100 + N.
/// </summary>
public class ChatManagerTests
{
    private readonly FakeClock _clock = new();
    private readonly RecordingSessionControl _sessions = new();
    private readonly FakeDirectory _directory = new();
    private readonly FakeParties _parties = new();
    private readonly ChatManager _chat;

    public ChatManagerTests()
    {
        _chat = new ChatManager(_clock, _sessions, _directory, _parties);
        _directory.Add(1, "Ana");
        _directory.Add(2, "Bia");
        _directory.Add(3, "Cael");
        _directory.Add(4, "Dora");
    }

    private static int Entity(long sessionId) => 100 + (int)sessionId;

    private static ChatMessageReceived From(long sessionId, string name, ChatChannel channel, string text) =>
        new(channel, false, Entity(sessionId), name, text);

    /// <summary>Texto a partir de pontos de código, para escrever os invisíveis sem colá-los no fonte.</summary>
    private static string Chars(params int[] codes) => new(Array.ConvertAll(codes, c => (char)c));

    [Fact]
    public void Local_StampsNameAndEntityAndGoesToWhoIsNear()
    {
        _directory.Near[1] = [1, 2, 3];

        Assert.True(_chat.Send(1, ChatChannel.Local, "  Olá!\n "));

        var expected = From(1, "Ana", ChatChannel.Local, "Olá!");
        Assert.Equal([(1L, (IServerMessage)expected), (2L, expected), (3L, expected)], _sessions.Sends);
        Assert.Equal(ChatRules.LocalRangeTiles, _directory.LastRange);
    }

    [Fact]
    public void Local_Alone_StillReceivesTheOwnMessage()
    {
        _directory.Near[1] = [1];

        Assert.True(_chat.Send(1, ChatChannel.Local, "oi"));

        Assert.Equal([From(1, "Ana", ChatChannel.Local, "oi")], _sessions.SentTo(1));
        Assert.Single(_sessions.Sends);
    }

    [Fact]
    public void Party_GoesToEveryMemberInPartyOrder()
    {
        _parties.Members[2] = [3, 2, 4];

        Assert.True(_chat.Send(2, ChatChannel.Party, "vamos"));

        var expected = From(2, "Bia", ChatChannel.Party, "vamos");
        Assert.Equal([(3L, (IServerMessage)expected), (2L, expected), (4L, expected)], _sessions.Sends);
    }

    [Fact]
    public void Party_WithoutParty_IsNotInPartyAndDoesNotCount()
    {
        _directory.Near[1] = [1, 2];

        for (var i = 0; i < 10; i++)
        {
            Assert.False(_chat.Send(1, ChatChannel.Party, "oi"));
        }

        Assert.All(_sessions.Sends, s => Assert.Equal((1L, (IServerMessage)new ChatRejected(ChatRejectReason.NotInParty)), s));
        Assert.Equal(10, _sessions.Sends.Count);

        // Não gastou o limite: 5 locais passam.
        _sessions.Sends.Clear();
        for (var i = 0; i < 5; i++)
        {
            Assert.True(_chat.Send(1, ChatChannel.Local, "oi"));
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\r\n\t")]
    public void Empty_IsIgnoredWithoutAnswerAndDoesNotCount(string? text)
    {
        AssertIgnoredWithoutAnswerAndDoesNotCount(text);
    }

    [Theory]
    [InlineData(0x200B, 0x202E, 0xFEFF)]
    [InlineData(0x20, 0x2066, 0x20, 0x2028, 0x20, 0x200D, 0x20)]
    public void OnlyInvisible_IsIgnoredLikeEmpty(params int[] codes)
    {
        AssertIgnoredWithoutAnswerAndDoesNotCount(Chars(codes));
    }

    private void AssertIgnoredWithoutAnswerAndDoesNotCount(string? text)
    {
        _directory.Near[1] = [1];

        for (var i = 0; i < 10; i++)
        {
            Assert.False(_chat.Send(1, ChatChannel.Local, text));
            Assert.False(_chat.Send(1, ChatChannel.Party, text));
            Assert.False(_chat.Send(1, ChatChannel.Unknown, text));
        }

        Assert.Empty(_sessions.Sends);
        for (var i = 0; i < 5; i++)
        {
            Assert.True(_chat.Send(1, ChatChannel.Local, "oi"));
        }
    }

    [Theory]
    [InlineData(ChatChannel.Unknown)]
    [InlineData((ChatChannel)9)]
    public void InvalidChannel_IsRejectedOnlyToTheSender(ChatChannel channel)
    {
        _directory.Near[1] = [1, 2];

        Assert.False(_chat.Send(1, channel, "oi"));

        Assert.Equal([(1L, (IServerMessage)new ChatRejected(ChatRejectReason.InvalidChannel))], _sessions.Sends);
    }

    [Fact]
    public void TooLong_IsRejectedOnlyToTheSender_200Passes()
    {
        _directory.Near[1] = [1, 2];

        Assert.False(_chat.Send(1, ChatChannel.Local, new string('a', 201)));
        Assert.Equal([(1L, (IServerMessage)new ChatRejected(ChatRejectReason.TooLong))], _sessions.Sends);

        _sessions.Sends.Clear();
        Assert.True(_chat.Send(1, ChatChannel.Local, new string('a', 200)));
        Assert.Equal(2, _sessions.Sends.Count);
    }

    [Fact]
    public void TooLong_CountsAfterCleaning()
    {
        _directory.Near[1] = [1];

        // 200 letras com controles e espaços nas pontas: depois da limpeza, 200.
        Assert.True(_chat.Send(1, ChatChannel.Local, "  " + new string('a', 100) + "\n" + new string('a', 100) + "  "));
    }

    [Fact]
    public void TooLong_CountsAfterRemovingInvisible()
    {
        _directory.Near[1] = [1];

        // 200 letras com caracteres invisíveis e de direção no meio: depois da limpeza, 200.
        var text = Chars(0x200B) + new string('a', 100) + Chars(0x202E, 0x2066, 0xFEFF, 0x2028)
            + new string('a', 100) + Chars(0x2029);

        Assert.True(_chat.Send(1, ChatChannel.Local, text));
        Assert.Equal([From(1, "Ana", ChatChannel.Local, new string('a', 200))], _sessions.SentTo(1));
    }

    [Fact]
    public void Rejections_DoNotCountInTheLimit()
    {
        _directory.Near[1] = [1];

        for (var i = 0; i < 10; i++)
        {
            _chat.Send(1, ChatChannel.Unknown, "oi");
            _chat.Send(1, ChatChannel.Local, new string('a', 201));
            _chat.Send(1, ChatChannel.Party, "oi");
        }

        _sessions.Sends.Clear();
        for (var i = 0; i < 5; i++)
        {
            Assert.True(_chat.Send(1, ChatChannel.Local, "oi"));
        }

        Assert.Equal(5, _sessions.Sends.Count);
    }

    [Fact]
    public void RateLimit_SixthInFiveSecondsIsRejectedOnlyToTheSender()
    {
        _directory.Near[1] = [1, 2];
        for (var i = 0; i < 5; i++)
        {
            Assert.True(_chat.Send(1, ChatChannel.Local, $"m{i}"));
            _clock.Advance(TimeSpan.FromMilliseconds(500));
        }

        _sessions.Sends.Clear();

        Assert.False(_chat.Send(1, ChatChannel.Local, "spam"));

        Assert.Equal([(1L, (IServerMessage)new ChatRejected(ChatRejectReason.RateLimited))], _sessions.Sends);

        // Passados 5 s da mais antiga, volta a aceitar.
        _sessions.Sends.Clear();
        _clock.Advance(TimeSpan.FromMilliseconds(2500));
        Assert.True(_chat.Send(1, ChatChannel.Local, "de novo"));
        Assert.Equal(2, _sessions.Sends.Count);
    }

    [Fact]
    public void RateLimit_IsSharedBetweenChannels()
    {
        _directory.Near[1] = [1];
        _parties.Members[1] = [1, 2];
        for (var i = 0; i < 3; i++)
        {
            Assert.True(_chat.Send(1, ChatChannel.Local, "oi"));
        }

        Assert.True(_chat.Send(1, ChatChannel.Party, "oi"));
        Assert.True(_chat.Send(1, ChatChannel.Party, "oi"));
        _sessions.Sends.Clear();

        Assert.False(_chat.Send(1, ChatChannel.Party, "oi"));
        Assert.Equal([(1L, (IServerMessage)new ChatRejected(ChatRejectReason.RateLimited))], _sessions.Sends);
    }

    [Fact]
    public void RateLimit_IsPerSession()
    {
        _directory.Near[1] = [1];
        _directory.Near[2] = [2];
        for (var i = 0; i < 5; i++)
        {
            Assert.True(_chat.Send(1, ChatChannel.Local, "oi"));
        }

        Assert.False(_chat.Send(1, ChatChannel.Local, "oi"));
        Assert.True(_chat.Send(2, ChatChannel.Local, "oi"));
    }

    [Fact]
    public void SessionOutOfTheGame_IsIgnored()
    {
        _parties.Members[99] = [99, 1];

        Assert.False(_chat.Send(99, ChatChannel.Local, "oi"));
        Assert.False(_chat.Send(99, ChatChannel.Party, "oi"));
        Assert.False(_chat.Send(99, ChatChannel.Unknown, "oi"));
        Assert.False(_chat.Send(99, ChatChannel.Local, new string('a', 300)));

        Assert.Empty(_sessions.Sends);
        Assert.Equal(0, _chat.TrackedSessionCount);
    }

    [Fact]
    public void Remove_ForgetsTheLimit()
    {
        _directory.Near[1] = [1];
        for (var i = 0; i < 5; i++)
        {
            Assert.True(_chat.Send(1, ChatChannel.Local, "oi"));
        }

        Assert.Equal(1, _chat.TrackedSessionCount);

        _chat.Remove(1);

        Assert.Equal(0, _chat.TrackedSessionCount);
        Assert.True(_chat.Send(1, ChatChannel.Local, "oi"));
    }

    /// <summary>Diretório falso: nome por sessão, entidade 100 + sessão, vizinhos configurados.</summary>
    private sealed class FakeDirectory : IChatDirectory
    {
        private readonly Dictionary<long, string> _names = new();

        public Dictionary<long, long[]> Near { get; } = new();

        public int LastRange { get; private set; }

        public void Add(long sessionId, string name) => _names[sessionId] = name;

        public bool TryGetSpeaker(long sessionId, out string name, out int entityId)
        {
            if (_names.TryGetValue(sessionId, out var found))
            {
                name = found;
                entityId = Entity(sessionId);
                return true;
            }

            name = string.Empty;
            entityId = 0;
            return false;
        }

        public IReadOnlyList<long> PlayersNear(long sessionId, int rangeTiles)
        {
            LastRange = rangeTiles;
            return Near.TryGetValue(sessionId, out var near) ? near : [];
        }
    }

    /// <summary>Grupos falsos: membros configurados por sessão.</summary>
    private sealed class FakeParties : IPartyLookup
    {
        public Dictionary<long, long[]> Members { get; } = new();

        public IReadOnlyList<long> MembersOf(long sessionId) =>
            Members.TryGetValue(sessionId, out var members) ? members : [];
    }
}
