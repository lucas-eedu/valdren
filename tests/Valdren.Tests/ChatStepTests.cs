using Valdren.Server;
using Valdren.Server.Network;
using Valdren.Server.World;
using Valdren.Shared;
using Valdren.Shared.Chat;
using Valdren.Shared.Data;
using Valdren.Shared.Messages;
using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>
/// Chat na zona e no passo do ciclo, sem rede nem banco (ver
/// <c>docs/tecnico/chat.md</c>): alcance do canal local pela distância,
/// grupo entre zonas, recusas só para quem mandou, limite de mensagens,
/// desconexão e a mensagem de sistema do grupo.
/// </summary>
public class ChatStepTests
{
    private const string Field = "campo";
    private const string Town = "vila";
    private const int Tick = 50;

    private readonly FakeClock _clock = new();
    private readonly RecordingSessionControl _sessions = new();

    private static DateTimeOffset Now { get; } = new(2026, 12, 2, 12, 0, 0, TimeSpan.Zero);

    private ChatMessageReceived[] Chat(long id) => _sessions.SentTo(id).OfType<ChatMessageReceived>().ToArray();

    private ChatRejected[] Rejected(long id) => _sessions.SentTo(id).OfType<ChatRejected>().ToArray();

    // Zona

    [Fact]
    public void Zone_PlayerSessionsNear_ByChebyshevDistance_InEntityOrder()
    {
        var zone = new Zone(Field, MonsterTestWorld.Open(80, 40), 1, 1, _clock, _sessions);

        // Entram fora da ordem de sessão: a lista sai pela ordem de entidade.
        zone.JoinAt(4, "Dora", 41, 30);
        zone.JoinAt(3, "Cael", 42, 10);
        zone.JoinAt(1, "Ana", 21, 10);
        zone.JoinAt(2, "Bia", 41, 10);
        zone.JoinAt(5, "Eli", 1, 31);

        // Bia a 20 (entra), Cael a 21 (não), Dora a 20 na diagonal (entra), Eli a 21 na fileira (não).
        Assert.Equal([4L, 1L, 2L], zone.PlayerSessionsNear(1, 20));
        Assert.Equal([1L], zone.PlayerSessionsNear(1, 0));
        Assert.Empty(zone.PlayerSessionsNear(99, 20));
    }

    // Passo do ciclo

    /// <summary>
    /// Mundo com a vila (inicial, segura, entrada em 2,2) e o campo de 80×20
    /// sem monstros, e o passo do ciclo com os dados reais.
    /// </summary>
    private sealed class Game
    {
        private readonly ChatStepTests _test;
        private readonly CommandQueue _commands = new();
        private readonly FakeAccountAuthenticator _accounts;
        private readonly FakeCharacterRequests _characters;

        public Game(ChatStepTests test)
        {
            _test = test;
            _accounts = new FakeAccountAuthenticator(_commands);
            _characters = new FakeCharacterRequests(_commands);
            var gate = new HandshakeGate(test._clock, test._sessions, _accounts, _characters);
            var ids = new EntityIdAllocator();
            var town = Zone.FromMap(
                Town,
                MonsterTestWorld.Map(
                    MonsterTestWorld.Open(20, 20),
                    [new ZonePoint(2, 2, ZonePointType.Entry, null), new ZonePoint(5, 5, ZonePointType.Respawn, null)],
                    isSafe: true),
                test._clock,
                test._sessions,
                ids: ids);
            var field = Zone.FromMap(
                Field,
                MonsterTestWorld.Map(MonsterTestWorld.Open(80, 20), [new ZonePoint(2, 2, ZonePointType.Entry, null)]),
                test._clock,
                test._sessions,
                ids: ids);
            World = new GameWorld([town, field], Town, TextWriter.Null);
            Step = new GameStep(_commands, gate, World, new RecordingSnapshotSink(), test._clock, TestGameData.Real, test._sessions, utcNow: () => Now);
        }

        public GameWorld World { get; }

        public GameStep Step { get; }

        public void Send(long id, IMessage message) =>
            Assert.True(_commands.TryWrite(IncomingCommand.Received(id, message)));

        public void Say(long id, ChatChannel channel, string? text) => Send(id, new SendChatMessage(channel, text));

        public void Disconnect(long id) =>
            Assert.True(_commands.TryWrite(IncomingCommand.Disconnected(id, "teste")));

        public void Run(int milliseconds = Tick)
        {
            _test._clock.Advance(TimeSpan.FromMilliseconds(milliseconds));
            Step.Run();
        }

        /// <summary>Entra com o personagem (DK) criado na hora.</summary>
        public void Enter(long id, string name, string zoneId = Field, int x = 21, int y = 10)
        {
            _characters.Seed(_accounts.IdOf(name), name, zoneId, x, y, null, null);
            Assert.True(_commands.TryWrite(IncomingCommand.Connected(id)));
            Send(id, new ClientHello(Protocol.Version));
            Send(id, new LoginRequest(name, FakeAccountAuthenticator.GoodPassword));
            Run();
            Send(id, new EnterWorldRequest(name));
            Run();
        }

        /// <summary>Conecta e faz só o handshake de versão, sem conta nem personagem.</summary>
        public void Connect(long id)
        {
            Assert.True(_commands.TryWrite(IncomingCommand.Connected(id)));
            Send(id, new ClientHello(Protocol.Version));
            Run();
        }

        public int EntityOf(long id)
        {
            Assert.True(World.TryGetZoneOf(id, out var zone));
            Assert.True(zone.TryGetEntity(id, out var info));
            return info.EntityId;
        }

        /// <summary>O primeiro convida cada um dos outros pelo nome (qualquer zona) e eles aceitam.</summary>
        public void Form(params (long Id, string Name)[] members)
        {
            foreach (var member in members.Skip(1))
            {
                Send(members[0].Id, new PartyInvite(0, member.Name));
                Run();
                Send(member.Id, new PartyInviteResponse(true));
                Run();
            }
        }
    }

    [Fact]
    public void Step_Local_ReachesUpTo20TilesInTheSameZone()
    {
        var game = new Game(this);
        game.Enter(1, "Ana");
        game.Enter(2, "Bia", x: 41);
        game.Enter(3, "Cael", x: 42);
        game.Enter(4, "Dora", zoneId: Town, x: 2, y: 2);
        _sessions.Sends.Clear();

        game.Say(1, ChatChannel.Local, " Bom dia\n");
        game.Run();

        var expected = new ChatMessageReceived(ChatChannel.Local, false, game.EntityOf(1), "Ana", "Bom dia");
        Assert.Equal([expected], Chat(1));
        Assert.Equal([expected], Chat(2));
        Assert.Empty(Chat(3));
        Assert.Empty(Chat(4));
    }

    [Fact]
    public void Step_Party_ReachesMembersInOtherZones()
    {
        var game = new Game(this);
        game.Enter(1, "Ana");
        game.Enter(2, "Bia", x: 70);
        game.Enter(3, "Gil", zoneId: Town, x: 2, y: 2);
        game.Enter(4, "Dora", x: 22);
        game.Form((1, "Ana"), (2, "Bia"), (3, "Gil"));
        _sessions.Sends.Clear();

        game.Say(2, ChatChannel.Party, "a caminho");
        game.Run();

        var expected = new ChatMessageReceived(ChatChannel.Party, false, game.EntityOf(2), "Bia", "a caminho");
        Assert.Equal([expected], Chat(1));
        Assert.Equal([expected], Chat(2));
        Assert.Equal([expected], Chat(3));
        Assert.Empty(Chat(4));
    }

    [Fact]
    public void Step_Party_WithoutParty_IsNotInParty()
    {
        var game = new Game(this);
        game.Enter(1, "Ana");
        game.Enter(2, "Bia", x: 22);
        _sessions.Sends.Clear();

        game.Say(1, ChatChannel.Party, "alguém?");
        game.Run();

        Assert.Equal([new ChatRejected(ChatRejectReason.NotInParty)], Rejected(1));
        Assert.Empty(Chat(1));
        Assert.Empty(Chat(2));
        Assert.Empty(Rejected(2));
    }

    [Fact]
    public void Step_SixthMessageInFiveSeconds_IsRateLimitedOnlyForTheSender()
    {
        var game = new Game(this);
        game.Enter(1, "Ana");
        game.Enter(2, "Bia", x: 22);
        _sessions.Sends.Clear();

        for (var i = 0; i < 6; i++)
        {
            game.Say(1, ChatChannel.Local, $"m{i}");
        }

        game.Run();

        Assert.Equal(5, Chat(2).Length);
        Assert.Equal(["m0", "m1", "m2", "m3", "m4"], Chat(2).Select(m => m.Text));
        Assert.Equal(5, Chat(1).Length);
        Assert.Equal([new ChatRejected(ChatRejectReason.RateLimited)], Rejected(1));
        Assert.Empty(Rejected(2));

        // Passados 5 s, volta a aceitar.
        game.Run(5000);
        _sessions.Sends.Clear();
        game.Say(1, ChatChannel.Local, "de novo");
        game.Run();
        Assert.Equal(["de novo"], Chat(2).Select(m => m.Text));
    }

    [Fact]
    public void Step_TooLongAndInvalidChannel_AreRejectedOnlyForTheSender()
    {
        var game = new Game(this);
        game.Enter(1, "Ana");
        game.Enter(2, "Bia", x: 22);
        _sessions.Sends.Clear();

        game.Say(1, ChatChannel.Local, new string('a', ChatRules.MaxLength + 1));
        game.Say(1, ChatChannel.Unknown, "oi");
        game.Say(1, ChatChannel.Local, "   ");
        game.Run();

        Assert.Equal(
            [new ChatRejected(ChatRejectReason.TooLong), new ChatRejected(ChatRejectReason.InvalidChannel)],
            Rejected(1));
        Assert.Empty(Chat(1));
        Assert.DoesNotContain(_sessions.SentTo(2), m => m is ChatMessageReceived or ChatRejected);
    }

    [Fact]
    public void Step_SessionOutOfTheGame_IsIgnored()
    {
        var game = new Game(this);
        game.Enter(1, "Ana");
        game.Connect(9);
        _sessions.Sends.Clear();

        // A sessão 9 só fez o handshake de versão: não está em jogo.
        game.Say(9, ChatChannel.Local, "oi");
        game.Run();

        Assert.Empty(Chat(1));
        Assert.Empty(Chat(9));
        Assert.Empty(Rejected(9));
        Assert.Equal(0, game.Step.Chat.TrackedSessionCount);
    }

    [Fact]
    public void Step_Disconnect_ClearsTheLimit()
    {
        var game = new Game(this);
        game.Enter(1, "Ana");
        for (var i = 0; i < 3; i++)
        {
            game.Say(1, ChatChannel.Local, "oi");
        }

        game.Run();
        Assert.Equal(1, game.Step.Chat.TrackedSessionCount);

        game.Disconnect(1);
        game.Run();

        Assert.Equal(0, game.Step.Chat.TrackedSessionCount);
    }

    [Fact]
    public void Step_PartyAccept_SendsTheSystemMessageAfterTheState()
    {
        var game = new Game(this);
        game.Enter(1, "Ana");
        game.Enter(2, "Bia", zoneId: Town, x: 2, y: 2);
        game.Send(1, new PartyInvite(0, "Bia"));
        game.Run();
        _sessions.Sends.Clear();

        game.Send(2, new PartyInviteResponse(true));
        game.Run();

        var expected = new ChatMessageReceived(ChatChannel.Party, true, 0, string.Empty, "Bia entrou no grupo.");
        foreach (var id in new long[] { 1, 2 })
        {
            Assert.Equal([expected], Chat(id));
            var sent = _sessions.SentTo(id).Where(m => m is PartyState or ChatMessageReceived).ToArray();
            Assert.IsType<PartyState>(sent[0]);
            Assert.Equal(expected, sent[1]);
        }
    }
}
