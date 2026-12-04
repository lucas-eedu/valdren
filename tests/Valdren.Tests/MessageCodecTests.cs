using System.Buffers;
using System.Buffers.Binary;
using Valdren.Shared;
using Valdren.Shared.ActionBar;
using Valdren.Shared.Appearance;
using Valdren.Shared.Data;
using Valdren.Shared.Items;
using Valdren.Shared.Messages;
using Valdren.Shared.Pvp;
using Valdren.Shared.Shops;

namespace Valdren.Tests;

public class MessageCodecTests
{
    private static IMessage RoundTrip(IMessage message)
    {
        var buffer = new ReadOnlySequence<byte>(MessageCodec.Encode(message));

        Assert.True(MessageCodec.TryDecode(ref buffer, out var decoded));
        Assert.Equal(0, buffer.Length);
        Assert.NotNull(decoded);
        return decoded;
    }

    [Fact]
    public void RoundTrip_ClientHello()
    {
        var original = new ClientHello(Protocol.Version);

        var decoded = Assert.IsType<ClientHello>(RoundTrip(original));
        Assert.Equal(original, decoded);
    }

    [Fact]
    public void RoundTrip_CreateAccountRequest()
    {
        var original = new CreateAccountRequest("Aldric_1", "senha com espaço e ç");

        var decoded = Assert.IsType<CreateAccountRequest>(RoundTrip(original));
        Assert.Equal(original, decoded);
    }

    [Fact]
    public void RoundTrip_LoginRequest()
    {
        var original = new LoginRequest("Aldric_1", "senha-boa-1");

        var decoded = Assert.IsType<LoginRequest>(RoundTrip(original));
        Assert.Equal(original, decoded);
    }

    [Theory]
    [InlineData(AccountOperation.CreateAccount, true, RejectReason.Unknown)]
    [InlineData(AccountOperation.CreateAccount, false, RejectReason.UsernameTaken)]
    [InlineData(AccountOperation.Login, false, RejectReason.InvalidCredentials)]
    [InlineData(AccountOperation.Login, false, RejectReason.AccountInUse)]
    public void RoundTrip_AccountResult(AccountOperation operation, bool success, RejectReason reason)
    {
        var original = new AccountResult(operation, success, reason);

        var decoded = Assert.IsType<AccountResult>(RoundTrip(original));
        Assert.Equal(original, decoded);
    }

    [Fact]
    public void UnionTags_AreFixed()
    {
        // As tags são o primeiro byte do conteúdo e não podem mudar entre versões.
        (IMessage Message, byte Tag)[] expected =
        [
            (new ClientHello(Protocol.Version), 0),
            (new MoveIntent(Direction.None), 1),
            (new CreateAccountRequest("Aldric", "senha-boa-1"), 2),
            (new LoginRequest("Aldric", "senha-boa-1"), 3),
            (new ServerWelcome(1, "vila-de-tharn"), 100),
            (new ServerReject(RejectReason.Unknown), 101),
            (new EntitySpawned(1, "Aldric", 0, 0), 102),
            (new EntityMoved(1, 0, 0, 250), 103),
            (new EntityDespawned(1), 104),
            (new ZoneChange("vila-de-tharn", 0, 0), 105),
            (new AccountResult(AccountOperation.Login, true, RejectReason.Unknown), 106),
            (new ListCharactersRequest(), 4),
            (new CreateCharacterRequest("Aldric", "dk", CharacterLookDefaults.Look), 5),
            (new EnterWorldRequest("Aldric"), 6),
            (new CharacterList([]), 107),
            (new CharacterResult(CharacterOperation.Enter, true, RejectReason.Unknown), 108),
            (new PlayerStatus(1, 0, 1, 1, 1, 1, 0, 0, 0, 0, 1000, 1, 0, 0), 109),
            (new SelectTarget(1), 7),
            (new ClearTarget(), 8),
            (new EntityDamaged(1, 2, 3, 500), 110),
            (new RespawnRequest(), 9),
            (new ExperienceGained(10, 2), 111),
            (new EntityLevelUp(1, 2), 112),
            (new EntityDied(1), 113),
            (new ExperienceLost(15), 114),
            (new UseSkill("golpe-teste", 7), 10),
            (new UseSkillAtPoint("area-teste", 3, 4), 11),
            (new SkillRejected("golpe-teste", SkillRejectReason.OnCooldown), 115),
            (new SkillUsed(1, "golpe-teste", 2, 3, 4), 116),
            (new EntityHealed(1, 2, 30, 900), 117),
            (new EffectApplied(1, "forca-teste", 0, false, 5000), 118),
            (new EffectRemoved(1, "forca-teste", 0), 119),
            (new MoveInventoryItem(0, 1), 12),
            (new InventoryState(30, []), 120),
            (new InventorySlotChanged(0, string.Empty, 0), 121),
            (new EquipItem(0, EquipmentSlot.MainHand), 13),
            (new UnequipItem(EquipmentSlot.Cloak), 14),
            (TestAppearance.Empty(1), 122),
            (new EquipmentRejected(EquipmentRejectReason.InventoryFull), 123),
            (new InteractWithEntity(1), 15),
            (new ChooseDialogOption(0), 16),
            (new DialogShown(1, "Capitã", "Olá.", ["Até logo."]), 124),
            (new DialogClosed(1), 125),
            (new DialogRejected(DialogRejectReason.OutOfRange), 126),
            (new SkillLearned("talho-firme"), 127),
            (new SkillLearnRejected("talho-firme", SkillLearnRejectReason.LevelTooLow), 128),
            (new LearnedSkills(["talho-firme"]), 129),
            (new AbandonQuest("coelhos-dos-pastos"), 17),
            (new ActiveQuests([]), 130),
            (new QuestAccepted("coelhos-dos-pastos", [0]), 131),
            (new QuestProgress("coelhos-dos-pastos", 0, 1), 132),
            (new QuestCompleted("coelhos-dos-pastos"), 133),
            (new QuestAbandoned("coelhos-dos-pastos"), 134),
            (new QuestRejected("coelhos-dos-pastos", QuestRejectReason.WrongNpc), 135),
            (new NpcQuestMarker(1, QuestMarker.Available), 136),
            (new GatherRejected(1, GatherRejectReason.NotNeeded), 137),
            (new QuestRewarded("coelhos-dos-pastos", 120, []), 138),
            (new PartyInvite(1, null), 18),
            (new PartyInviteResponse(true), 19),
            (new PartyLeave(), 20),
            (new PartyKick(1), 21),
            (new PartyPromote(1), 22),
            (new PartyInviteReceived(1, "Ana", 30), 139),
            (new PartyInviteAnswered("Ana", PartyInviteOutcome.Declined), 140),
            (new PartyRejected(PartyRejectReason.PartyFull), 141),
            (new PartyState(1, []), 142),
            (new PartyLeft(PartyLeftReason.Kicked), 143),
            (new SendChatMessage(ChatChannel.Local, "oi"), 23),
            (new DeleteCharacterRequest("Aldric", "Aldric"), 24),
            (new ChatMessageReceived(ChatChannel.Party, false, 1, "Ana", "oi"), 144),
            (new ChatRejected(ChatRejectReason.RateLimited), 145),
            (new StatusRequest(), 25),
            (new ServerStatusReply(21), 146),
            (new SetAutoLoot(false), 26),
            (new AutoLootState(true), 147),
            (new ItemLooted("pedra-marcada", 1, LootDestination.Inventory), 148),
            (new SetActionBarSlot(0, ActionBarSlotKind.Skill, "talho-firme", false), 27),
            (new MoveActionBarSlot(0, 1), 28),
            (new UseItem("tonico-de-cicatriz"), 29),
            (new ActionBarState([]), 149),
            (new ActionBarSlotChanged(0, ActionBarSlotKind.Empty, string.Empty, false), 150),
            (new ItemUsed("tonico-de-cicatriz", 10000), 151),
            (new ItemUseRejected("tonico-de-cicatriz", ItemUseRejectReason.OnCooldown), 152),
            (new TradeRequest(1, null), 30),
            (new TradeRequestResponse(true), 31),
            (new TradeSetOffer([]), 32),
            (new TradeConfirm(1), 33),
            (new TradeCancel(), 34),
            (new TradeRequestReceived(1, "Ana", 30), 153),
            (new TradeOpened(1, "Ana"), 154),
            (new TradeState(1, [], [], false, false), 155),
            (new TradeClosed("Ana", TradeCloseReason.Completed), 156),
            (new TradeRejected(TradeRejectReason.TooFar), 157),
            (new ShopOpen(PlayerShopKind.Sell, "Barato", []), 35),
            (new ShopClose(), 36),
            (new ShopView(1), 37),
            (new ShopDeal(1, 1, 0, 1, 10), 38),
            (new ShopSign(1, PlayerShopKind.Sell, "Barato"), 158),
            (new ShopContents(1, 1, PlayerShopKind.Sell, "Barato", "Ana", []), 159),
            (new ShopClosed(ShopCloseReason.Closed), 160),
            (new ShopRejected(ShopRejectReason.TooFar), 161),
            (new ShopDealCompleted(1, "ouro", 1, 10, 0, "Ana", false), 162),
            (new ForceAttack(1), 39),
            (new EntityPvpStatus(1, PvpStatus.Flagged), 163),
            (new KarmaChanged(100), 164),
            (new ItemDroppedOnDeath("ouro", 1), 165),
        ];

        foreach (var (message, tag) in expected)
        {
            Assert.Equal(tag, MessageCodec.Encode(message)[MessageCodec.HeaderLength]);
        }
    }

    [Fact]
    public void RoundTrip_StatusMessages()
    {
        var request = Assert.IsType<StatusRequest>(RoundTrip(new StatusRequest()));
        Assert.Equal(new StatusRequest(), request);

        var original = new ServerStatusReply(Protocol.Version);
        var decoded = Assert.IsType<ServerStatusReply>(RoundTrip(original));
        Assert.Equal(original, decoded);
    }

    [Fact]
    public void RoundTrip_SkillMessages()
    {
        IMessage[] originals =
        [
            new UseSkill("golpe-teste", 42),
            new UseSkill("cura-teste", 0),
            new UseSkillAtPoint("area-teste", -1, 300),
            new SkillRejected("x", SkillRejectReason.NoLineOfSight),
            new SkillRejected(string.Empty, SkillRejectReason.Unknown),
            new SkillUsed(5, "area-teste", 0, 10, 12),
            new EntityHealed(5, 6, 0, 1000),
            new EffectApplied(9, "lentidao-teste", 2, true, 1),
            new EffectRemoved(9, "lentidao-teste", 2),
        ];

        foreach (var original in originals)
        {
            Assert.Equal(original, RoundTrip(original));
        }
    }

    [Fact]
    public void RoundTrip_InventoryMessages()
    {
        IMessage[] originals =
        [
            new MoveInventoryItem(0, 29),
            new MoveInventoryItem(-1, 30),
            new InventorySlotChanged(3, "pedra-com-marca", 20),
            new InventorySlotChanged(4, string.Empty, 0),
        ];

        foreach (var original in originals)
        {
            Assert.Equal(original, RoundTrip(original));
        }
    }

    [Fact]
    public void RoundTrip_EquipmentMessages()
    {
        IMessage[] originals =
        [
            new EquipItem(0, EquipmentSlot.MainHand),
            new EquipItem(29, EquipmentSlot.Cloak),
            new EquipItem(-1, (EquipmentSlot)99),
            new UnequipItem(EquipmentSlot.OffHand),
            new EquipmentRejected(EquipmentRejectReason.Dead),
            new EquipmentRejected(EquipmentRejectReason.OffHandBlocked),
        ];

        foreach (var original in originals)
        {
            Assert.Equal(original, RoundTrip(original));
        }
    }

    [Fact]
    public void RoundTrip_DialogMessages()
    {
        IMessage[] originals =
        [
            new InteractWithEntity(42),
            new InteractWithEntity(-1),
            new ChooseDialogOption(0),
            new ChooseDialogOption(int.MaxValue),
            new DialogShown(7, "Capitã Mareth Ivenn", "Dentro da paliçada você está seguro.", ["Voltar.", "Até logo."]),
            new DialogShown(7, "Capitã", string.Empty, []),
            new DialogClosed(7),
            new DialogRejected(DialogRejectReason.InvalidChoice),
            new DialogRejected(DialogRejectReason.InCombat),
            new DialogRejected(DialogRejectReason.Unknown),
        ];

        foreach (var original in originals)
        {
            Assert.Equal(original, RoundTrip(original));
        }
    }

    [Fact]
    public void RoundTrip_SkillLearningMessages()
    {
        IMessage[] originals =
        [
            new SkillLearned("talho-firme"),
            new SkillLearned(string.Empty),
            new SkillLearnRejected("postura-de-muralha", SkillLearnRejectReason.LevelTooLow),
            new SkillLearnRejected(string.Empty, SkillLearnRejectReason.Unknown),
            new SkillLearnRejected("x", (SkillLearnRejectReason)200),
            new LearnedSkills(["postura-de-muralha", "talho-firme"]),
            new LearnedSkills([]),
        ];

        foreach (var original in originals)
        {
            Assert.Equal(original, RoundTrip(original));
        }
    }

    [Fact]
    public void RoundTrip_QuestMessages()
    {
        IMessage[] originals =
        [
            new AbandonQuest("coelhos-dos-pastos"),
            new AbandonQuest(string.Empty),
            new ActiveQuests([new QuestProgressState("a", [1, 0]), new QuestProgressState("b", [])]),
            new ActiveQuests([]),
            new QuestAccepted("coelhos-dos-pastos", [0, 3]),
            new QuestProgress("coelhos-dos-pastos", 1, 5),
            new QuestCompleted("coelhos-dos-pastos"),
            new QuestAbandoned("coelhos-dos-pastos"),
            new QuestRejected("x", QuestRejectReason.ObjectivesIncomplete),
            new QuestRejected("x", (QuestRejectReason)200),
            new NpcQuestMarker(7, QuestMarker.Deliverable),
            new NpcQuestMarker(7, QuestMarker.None),
            new GatherRejected(9, GatherRejectReason.InventoryFull),
            new GatherRejected(9, GatherRejectReason.NotYours),
            new EntitySpawned(9, "Pedra com Marca do Reino", 4, 5, EntityKind.Gatherable, 1),
            new QuestRejected("x", QuestRejectReason.InventoryFull),
            new QuestRewarded("coelhos-dos-pastos", 120, []),
            new QuestRewarded(
                "x",
                0,
                [new QuestRewardItemState("espada-de-desbravador", 1), new QuestRewardItemState("escudo-de-tabuas", 2)]),
        ];

        foreach (var original in originals)
        {
            Assert.Equal(original, RoundTrip(original));
        }
    }

    [Fact]
    public void RoundTrip_PartyMessages()
    {
        IMessage[] originals =
        [
            new PartyInvite(42, null),
            new PartyInvite(0, "Ana"),
            new PartyInvite(0, string.Empty),
            new PartyInviteResponse(true),
            new PartyInviteResponse(false),
            new PartyLeave(),
            new PartyKick(7),
            new PartyPromote(-1),
            new PartyInviteReceived(5, "Brann", 30),
            new PartyInviteAnswered("Brann", PartyInviteOutcome.Expired),
            new PartyInviteAnswered(string.Empty, (PartyInviteOutcome)200),
            new PartyRejected(PartyRejectReason.NotMember),
            new PartyRejected((PartyRejectReason)200),
            new PartyState(
                5,
                [
                    new PartyMemberState(5, "Brann", "dk", 7, 1000, 250, "vila-de-tharn", 10, 12),
                    new PartyMemberState(9, "Ana", "arqueiro", 30, 0, 1, "pastos-do-moinho", 0, 0),
                ]),
            new PartyState(0, []),
            new PartyLeft(PartyLeftReason.Disbanded),
        ];

        foreach (var original in originals)
        {
            Assert.Equal(original, RoundTrip(original));
        }
    }

    [Fact]
    public void RoundTrip_ChatMessages()
    {
        IMessage[] originals =
        [
            new SendChatMessage(ChatChannel.Local, "Olá, Tharn!"),
            new SendChatMessage(ChatChannel.Party, string.Empty),
            new SendChatMessage(ChatChannel.Unknown, null),
            new SendChatMessage((ChatChannel)200, "x"),
            new ChatMessageReceived(ChatChannel.Local, false, 42, "Brann", "Bom dia."),
            new ChatMessageReceived(ChatChannel.Party, true, 0, string.Empty, "Ana entrou no grupo."),
            new ChatRejected(ChatRejectReason.NotInParty),
            new ChatRejected((ChatRejectReason)200),
        ];

        foreach (var original in originals)
        {
            Assert.Equal(original, RoundTrip(original));
        }
    }

    [Fact]
    public void ChatEnums_ValuesAreFixed()
    {
        Assert.Equal(
            new byte[] { 0, 1, 2 },
            new[] { ChatChannel.Unknown, ChatChannel.Local, ChatChannel.Party }.Select(c => (byte)c));
        Assert.Equal(3, Enum.GetValues<ChatChannel>().Length);
        Assert.Equal(
            new byte[] { 0, 1, 2, 3, 4 },
            new[]
            {
                ChatRejectReason.Unknown,
                ChatRejectReason.InvalidChannel,
                ChatRejectReason.TooLong,
                ChatRejectReason.RateLimited,
                ChatRejectReason.NotInParty,
            }.Select(r => (byte)r));
        Assert.Equal(5, Enum.GetValues<ChatRejectReason>().Length);
    }

    [Fact]
    public void PartyEnums_ValuesAreFixed()
    {
        Assert.Equal(
            new byte[] { 0, 1, 2 },
            new[] { PartyInviteOutcome.Unknown, PartyInviteOutcome.Declined, PartyInviteOutcome.Expired }.Select(o => (byte)o));
        Assert.Equal(3, Enum.GetValues<PartyInviteOutcome>().Length);
        Assert.Equal(
            Enumerable.Range(0, 11).Select(i => (byte)i),
            new[]
            {
                PartyRejectReason.Unknown,
                PartyRejectReason.TargetNotFound,
                PartyRejectReason.CannotInviteSelf,
                PartyRejectReason.NotLeader,
                PartyRejectReason.TargetInParty,
                PartyRejectReason.TargetHasInvite,
                PartyRejectReason.PartyFull,
                PartyRejectReason.NoInvite,
                PartyRejectReason.InviterUnavailable,
                PartyRejectReason.NotInParty,
                PartyRejectReason.NotMember,
            }.Select(r => (byte)r));
        Assert.Equal(11, Enum.GetValues<PartyRejectReason>().Length);
        Assert.Equal(
            new byte[] { 0, 1, 2, 3 },
            new[] { PartyLeftReason.Unknown, PartyLeftReason.Left, PartyLeftReason.Kicked, PartyLeftReason.Disbanded }
                .Select(r => (byte)r));
        Assert.Equal(4, Enum.GetValues<PartyLeftReason>().Length);
    }

    [Fact]
    public void PartyState_EqualityIsByContentInOrder()
    {
        var ana = new PartyMemberState(1, "Ana", "dk", 2, 500, 1000, "campo", 3, 4);
        var bia = new PartyMemberState(2, "Bia", "arqueiro", 3, 1000, 0, "vila", 5, 6);
        var state = new PartyState(1, [ana, bia]);

        Assert.Equal(new PartyState(1, [ana, bia]), state);
        Assert.Equal(new PartyState(1, [ana, bia]).GetHashCode(), state.GetHashCode());
        Assert.NotEqual(new PartyState(1, [bia, ana]), state);
        Assert.NotEqual(new PartyState(2, [ana, bia]), state);
        Assert.StartsWith("PartyState { LeaderEntityId = 1, Members = [PartyMemberState { EntityId = 1, Name = Ana", state.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void QuestRewarded_EqualityIsByContent()
    {
        var a = new QuestRewarded("x", 5, [new QuestRewardItemState("espada-de-desbravador", 1)]);
        var b = new QuestRewarded("x", 5, [new QuestRewardItemState("espada-de-desbravador", 1)]);

        Assert.Equal(a, b);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
        Assert.NotEqual(a, new QuestRewarded("x", 6, [new QuestRewardItemState("espada-de-desbravador", 1)]));
        Assert.NotEqual(a, new QuestRewarded("x", 5, [new QuestRewardItemState("espada-de-desbravador", 2)]));
        Assert.NotEqual(a, new QuestRewarded("x", 5, []));
        Assert.Contains("Items = [QuestRewardItemState { ItemId = espada-de-desbravador, Quantity = 1 }]", a.ToString());
    }

    [Fact]
    public void QuestEnums_ValuesAreFixed()
    {
        Assert.Equal(
            Enumerable.Range(0, 12).Select(i => (byte)i),
            new[]
            {
                QuestRejectReason.Unknown,
                QuestRejectReason.UnknownQuest,
                QuestRejectReason.OutOfRange,
                QuestRejectReason.WrongNpc,
                QuestRejectReason.AlreadyActive,
                QuestRejectReason.AlreadyCompleted,
                QuestRejectReason.LevelTooLow,
                QuestRejectReason.MissingPrerequisite,
                QuestRejectReason.TooManyActive,
                QuestRejectReason.NotActive,
                QuestRejectReason.ObjectivesIncomplete,
                QuestRejectReason.InventoryFull,
            }.Select(r => (byte)r));
        Assert.Equal(12, Enum.GetValues<QuestRejectReason>().Length);
        Assert.Equal(11, (byte)QuestRejectReason.InventoryFull);
        Assert.Equal(
            new byte[] { 0, 1, 2 },
            new[] { QuestMarker.None, QuestMarker.Available, QuestMarker.Deliverable }.Select(m => (byte)m));
        Assert.Equal(3, Enum.GetValues<QuestMarker>().Length);
        Assert.Equal(
            new byte[] { 0, 1, 2, 3, 4 },
            new[]
            {
                GatherRejectReason.Unknown,
                GatherRejectReason.OutOfRange,
                GatherRejectReason.NotNeeded,
                GatherRejectReason.InventoryFull,
                GatherRejectReason.NotYours,
            }.Select(r => (byte)r));
        Assert.Equal(5, Enum.GetValues<GatherRejectReason>().Length);
        Assert.Equal(3, (byte)EntityKind.Gatherable);
    }

    [Fact]
    public void RoundTrip_LootMessages()
    {
        IMessage[] originals =
        [
            new SetAutoLoot(true),
            new SetAutoLoot(false),
            new AutoLootState(true),
            new AutoLootState(false),
            new ItemLooted("pedra-marcada", 1, LootDestination.Inventory),
            new ItemLooted("pedra-marcada", 3, LootDestination.GroundInventoryFull),
            new ItemLooted(string.Empty, 1, LootDestination.GroundAutoLootOff),
            new ItemLooted("x", 1, (LootDestination)200),
        ];

        foreach (var original in originals)
        {
            Assert.Equal(original, RoundTrip(original));
        }
    }

    [Fact]
    public void RoundTrip_ActionBarAndItemUseMessages()
    {
        IMessage[] originals =
        [
            new SetActionBarSlot(0, ActionBarSlotKind.Skill, "talho-firme", true),
            new SetActionBarSlot(23, ActionBarSlotKind.Item, "tonico-de-cicatriz", false),
            new SetActionBarSlot(5, ActionBarSlotKind.Empty, string.Empty, false),
            new SetActionBarSlot(-1, (ActionBarSlotKind)200, "x", false),
            new MoveActionBarSlot(0, 23),
            new UseItem("infusao-de-vigilia"),
            new UseItem(string.Empty),
            new ActionBarState([]),
            new ActionBarState(
            [
                new ActionBarEntry(0, ActionBarSlotKind.Skill, "talho-firme", false),
                new ActionBarEntry(12, ActionBarSlotKind.Item, "tonico-de-cicatriz", true),
            ]),
            new ActionBarSlotChanged(7, ActionBarSlotKind.Item, "infusao-de-vigilia", true),
            new ActionBarSlotChanged(7, ActionBarSlotKind.Empty, string.Empty, false),
            new ItemUsed("tonico-de-cicatriz", 10000),
            new ItemUseRejected("tonico-de-cicatriz", ItemUseRejectReason.AlreadyFull),
            new ItemUseRejected("x", (ItemUseRejectReason)200),
        ];

        foreach (var original in originals)
        {
            Assert.Equal(original, RoundTrip(original));
        }
    }

    [Fact]
    public void RoundTrip_TradeMessages()
    {
        TradeOfferItem[] offer = [new("espada-de-desbravador", 1), new("tonico-de-cicatriz", 5)];
        IMessage[] originals =
        [
            new TradeRequest(42, null),
            new TradeRequest(0, "Ana"),
            new TradeRequest(0, string.Empty),
            new TradeRequestResponse(true),
            new TradeRequestResponse(false),
            new TradeSetOffer(offer),
            new TradeSetOffer([]),
            new TradeSetOffer([new TradeOfferItem("x", -3)]),
            new TradeConfirm(7),
            new TradeConfirm(-1),
            new TradeCancel(),
            new TradeRequestReceived(5, "Brann", 30),
            new TradeOpened(5, "Brann"),
            new TradeState(3, offer, [], true, false),
            new TradeState(1, [], [], false, false),
            new TradeClosed("Brann", TradeCloseReason.OfferUnavailable),
            new TradeClosed(string.Empty, (TradeCloseReason)200),
            new TradeRejected(TradeRejectReason.StaleRevision),
            new TradeRejected((TradeRejectReason)200),
        ];

        foreach (var original in originals)
        {
            Assert.Equal(original, RoundTrip(original));
        }
    }

    [Fact]
    public void TradeOfferItem_RoundTripsInsideTheOffer()
    {
        var decoded = Assert.IsType<TradeSetOffer>(RoundTrip(new TradeSetOffer([new TradeOfferItem("pedra", 12)])));

        Assert.Equal(new TradeOfferItem("pedra", 12), Assert.Single(decoded.Items));
        Assert.Equal("TradeSetOffer { Items = [TradeOfferItem { ItemId = pedra, Quantity = 12 }] }", decoded.ToString());
    }

    [Fact]
    public void TradeState_EqualityIsByContentInOrder()
    {
        var a = new TradeOfferItem("a", 1);
        var b = new TradeOfferItem("b", 2);
        var state = new TradeState(2, [a, b], [b], true, false);

        Assert.Equal(new TradeState(2, [a, b], [b], true, false), state);
        Assert.Equal(new TradeState(2, [a, b], [b], true, false).GetHashCode(), state.GetHashCode());
        Assert.NotEqual(new TradeState(2, [b, a], [b], true, false), state);
        Assert.NotEqual(new TradeState(2, [b], [a, b], true, false), state);
        Assert.NotEqual(new TradeState(3, [a, b], [b], true, false), state);
        Assert.NotEqual(new TradeState(2, [a, b], [b], false, false), state);
        Assert.NotEqual(new TradeState(2, [a, b], [b], true, true), state);
        Assert.Contains("MyOffer = [TradeOfferItem { ItemId = a, Quantity = 1 }", state.ToString(), StringComparison.Ordinal);
        Assert.Equal(new TradeSetOffer([a, b]), new TradeSetOffer([a, b]));
        Assert.NotEqual(new TradeSetOffer([b, a]), new TradeSetOffer([a, b]));
    }

    [Fact]
    public void TradeEnums_ValuesAreFixed()
    {
        Assert.Equal(
            Enumerable.Range(0, 12).Select(i => (byte)i),
            new[]
            {
                TradeCloseReason.Unknown,
                TradeCloseReason.Completed,
                TradeCloseReason.Cancelled,
                TradeCloseReason.PartnerCancelled,
                TradeCloseReason.Declined,
                TradeCloseReason.Expired,
                TradeCloseReason.TooFar,
                TradeCloseReason.Died,
                TradeCloseReason.InCombat,
                TradeCloseReason.Disconnected,
                TradeCloseReason.InventoryFull,
                TradeCloseReason.OfferUnavailable,
            }.Select(r => (byte)r));
        Assert.Equal(12, Enum.GetValues<TradeCloseReason>().Length);
        Assert.Equal(
            Enumerable.Range(0, 18).Select(i => (byte)i),
            new[]
            {
                TradeRejectReason.Unknown,
                TradeRejectReason.TargetNotFound,
                TradeRejectReason.CannotTradeSelf,
                TradeRejectReason.TooFar,
                TradeRejectReason.TargetBusy,
                TradeRejectReason.AlreadyTrading,
                TradeRejectReason.InCombat,
                TradeRejectReason.Dead,
                TradeRejectReason.TargetHasRequest,
                TradeRejectReason.NoRequest,
                TradeRejectReason.NotTrading,
                TradeRejectReason.ItemNotTradable,
                TradeRejectReason.NotEnough,
                TradeRejectReason.OfferTooLarge,
                TradeRejectReason.InvalidQuantity,
                TradeRejectReason.StaleRevision,
                TradeRejectReason.TargetInCombat,
                TradeRejectReason.TargetDead,
            }.Select(r => (byte)r));
        Assert.Equal(18, Enum.GetValues<TradeRejectReason>().Length);
    }

    [Fact]
    public void RoundTrip_ShopMessages()
    {
        ShopListing[] listings = [new("tonico-de-cicatriz", 5, 10), new("espada-de-desbravador", 0, 500)];
        IMessage[] originals =
        [
            new ShopOpen(PlayerShopKind.Sell, "Barato", listings),
            new ShopOpen(PlayerShopKind.Buy, string.Empty, []),
            new ShopOpen((PlayerShopKind)200, "x", [new ShopListing("x", -3, -1)]),
            new ShopClose(),
            new ShopView(42),
            new ShopView(-1),
            new ShopDeal(42, 7, 1, 3, 500),
            new ShopDeal(0, -1, -1, -1, -1),
            new ShopSign(42, PlayerShopKind.Buy, "Compro"),
            new ShopSign(42, PlayerShopKind.Unknown, string.Empty),
            new ShopContents(42, 7, PlayerShopKind.Sell, "Barato", "Ana", listings),
            new ShopContents(42, 7, PlayerShopKind.Buy, string.Empty, string.Empty, []),
            new ShopClosed(ShopCloseReason.Completed),
            new ShopClosed((ShopCloseReason)200),
            new ShopRejected(ShopRejectReason.OwnerInventoryFull),
            new ShopRejected((ShopRejectReason)200),
            new ShopDealCompleted(42, "tonico-de-cicatriz", 2, 100, 2, "Brann", true),
            new ShopDealCompleted(42, string.Empty, 0, 0, 0, string.Empty, false),
        ];

        foreach (var original in originals)
        {
            Assert.Equal(original, RoundTrip(original));
        }
    }

    [Fact]
    public void RoundTrip_PvpMessages()
    {
        IMessage[] originals =
        [
            new ForceAttack(42),
            new ForceAttack(-1),
            new EntityPvpStatus(42, PvpStatus.Flagged),
            new EntityPvpStatus(42, PvpStatus.Karma),
            new EntityPvpStatus(0, (PvpStatus)200),
            new KarmaChanged(100),
            new KarmaChanged(0),
            new ItemDroppedOnDeath("espada-de-desbravador", 1),
            new ItemDroppedOnDeath(string.Empty, 0),
            new DialogRejected(DialogRejectReason.Karma),
        ];

        foreach (var original in originals)
        {
            Assert.Equal(original, RoundTrip(original));
        }
    }

    [Fact]
    public void ShopListing_RoundTripsInsideTheContents()
    {
        var decoded = Assert.IsType<ShopContents>(
            RoundTrip(new ShopContents(1, 2, PlayerShopKind.Sell, "T", "Ana", [new ShopListing("pedra", 12, 3)])));

        Assert.Equal(new ShopListing("pedra", 12, 3), Assert.Single(decoded.Listings));
        Assert.Contains("Listings = [ShopListing { ItemId = pedra, Quantity = 12, UnitPrice = 3 }]", decoded.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void ShopContentsAndOpen_EqualityIsByContentInOrder()
    {
        var a = new ShopListing("a", 1, 1);
        var b = new ShopListing("b", 2, 2);
        var contents = new ShopContents(1, 2, PlayerShopKind.Sell, "T", "Ana", [a, b]);

        Assert.Equal(new ShopContents(1, 2, PlayerShopKind.Sell, "T", "Ana", [a, b]), contents);
        Assert.Equal(new ShopContents(1, 2, PlayerShopKind.Sell, "T", "Ana", [a, b]).GetHashCode(), contents.GetHashCode());
        Assert.NotEqual(new ShopContents(1, 2, PlayerShopKind.Sell, "T", "Ana", [b, a]), contents);
        Assert.NotEqual(new ShopContents(1, 3, PlayerShopKind.Sell, "T", "Ana", [a, b]), contents);
        Assert.NotEqual(new ShopContents(1, 2, PlayerShopKind.Buy, "T", "Ana", [a, b]), contents);
        Assert.NotEqual(new ShopContents(1, 2, PlayerShopKind.Sell, "U", "Ana", [a, b]), contents);
        Assert.NotEqual(new ShopContents(1, 2, PlayerShopKind.Sell, "T", "Bia", [a, b]), contents);
        Assert.NotEqual(new ShopContents(2, 2, PlayerShopKind.Sell, "T", "Ana", [a, b]), contents);
        Assert.Equal(new ShopOpen(PlayerShopKind.Sell, "T", [a, b]), new ShopOpen(PlayerShopKind.Sell, "T", [a, b]));
        Assert.NotEqual(new ShopOpen(PlayerShopKind.Sell, "T", [b, a]), new ShopOpen(PlayerShopKind.Sell, "T", [a, b]));
    }

    [Fact]
    public void ShopEnums_ValuesAreFixed()
    {
        Assert.Equal(
            Enumerable.Range(0, 3).Select(i => (byte)i),
            new[] { PlayerShopKind.Unknown, PlayerShopKind.Sell, PlayerShopKind.Buy }.Select(k => (byte)k));
        Assert.Equal(3, Enum.GetValues<PlayerShopKind>().Length);
        Assert.Equal(
            Enumerable.Range(0, 5).Select(i => (byte)i),
            new[]
            {
                ShopCloseReason.Unknown,
                ShopCloseReason.Closed,
                ShopCloseReason.Moved,
                ShopCloseReason.Died,
                ShopCloseReason.Completed,
            }.Select(r => (byte)r));
        Assert.Equal(5, Enum.GetValues<ShopCloseReason>().Length);
        Assert.Equal(
            Enumerable.Range(0, 25).Select(i => (byte)i),
            new[]
            {
                ShopRejectReason.Unknown,
                ShopRejectReason.InvalidKind,
                ShopRejectReason.Dead,
                ShopRejectReason.NotInSafeZone,
                ShopRejectReason.InCombat,
                ShopRejectReason.AlreadyOpen,
                ShopRejectReason.Busy,
                ShopRejectReason.InvalidTitle,
                ShopRejectReason.NoListings,
                ShopRejectReason.TooManyListings,
                ShopRejectReason.InvalidQuantity,
                ShopRejectReason.InvalidPrice,
                ShopRejectReason.TotalTooHigh,
                ShopRejectReason.ItemNotTradable,
                ShopRejectReason.DuplicateItem,
                ShopRejectReason.NotEnough,
                ShopRejectReason.NotEnoughGold,
                ShopRejectReason.ShopNotFound,
                ShopRejectReason.TooFar,
                ShopRejectReason.ShopChanged,
                ShopRejectReason.OwnShop,
                ShopRejectReason.SoldOut,
                ShopRejectReason.OwnerUnavailable,
                ShopRejectReason.InventoryFull,
                ShopRejectReason.OwnerInventoryFull,
            }.Select(r => (byte)r));
        Assert.Equal(25, Enum.GetValues<ShopRejectReason>().Length);
    }

    [Fact]
    public void ActionBarEntry_EqualityAndToString()
    {
        var a = new ActionBarState([new ActionBarEntry(3, ActionBarSlotKind.Skill, "talho-firme", true)]);
        var b = new ActionBarState([new ActionBarEntry(3, ActionBarSlotKind.Skill, "talho-firme", true)]);

        Assert.Equal(a, b);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
        Assert.NotEqual(a, new ActionBarState([]));
        Assert.Contains("talho-firme", a.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void ActionBarSlotKind_AndItemUseRejectReason_HaveFixedValues()
    {
        Assert.Equal(
            new byte[] { 0, 1, 2 },
            new[] { (byte)ActionBarSlotKind.Empty, (byte)ActionBarSlotKind.Skill, (byte)ActionBarSlotKind.Item });
        Assert.Equal(
            new byte[] { 0, 1, 2, 3, 4 },
            new[]
            {
                (byte)ItemUseRejectReason.Unknown,
                (byte)ItemUseRejectReason.NotUsable,
                (byte)ItemUseRejectReason.NotInInventory,
                (byte)ItemUseRejectReason.OnCooldown,
                (byte)ItemUseRejectReason.AlreadyFull,
            });
    }

    [Fact]
    public void LootDestination_HasFixedValues()
    {
        Assert.Equal(
            new byte[] { 0, 1, 2, 3 },
            new[]
            {
                LootDestination.Unknown,
                LootDestination.Inventory,
                LootDestination.GroundInventoryFull,
                LootDestination.GroundAutoLootOff,
            }.Select(d => (byte)d));
        Assert.Equal(4, Enum.GetValues<LootDestination>().Length);
    }

    [Fact]
    public void QuestMessages_EqualityIsByContentInOrder()
    {
        var accepted = new QuestAccepted("a", [1, 2]);
        Assert.Equal(new QuestAccepted("a", [1, 2]), accepted);
        Assert.Equal(new QuestAccepted("a", [1, 2]).GetHashCode(), accepted.GetHashCode());
        Assert.NotEqual(new QuestAccepted("a", [2, 1]), accepted);
        Assert.Equal("QuestAccepted { QuestId = a, Progress = [1, 2] }", accepted.ToString());

        var active = new ActiveQuests([new QuestProgressState("a", [1]), new QuestProgressState("b", [0, 2])]);
        Assert.Equal(new ActiveQuests([new QuestProgressState("a", [1]), new QuestProgressState("b", [0, 2])]), active);
        Assert.Equal(
            new ActiveQuests([new QuestProgressState("a", [1]), new QuestProgressState("b", [0, 2])]).GetHashCode(),
            active.GetHashCode());
        Assert.NotEqual(new ActiveQuests([new QuestProgressState("b", [0, 2]), new QuestProgressState("a", [1])]), active);
        Assert.Equal(
            "ActiveQuests { Quests = [QuestProgressState { QuestId = a, Progress = [1] }, QuestProgressState { QuestId = b, Progress = [0, 2] }] }",
            active.ToString());
    }

    [Fact]
    public void SkillLearnRejectReason_ValuesAreFixed()
    {
        Assert.Equal(
            new byte[] { 0, 1, 2, 3, 4, 5 },
            new[]
            {
                SkillLearnRejectReason.Unknown,
                SkillLearnRejectReason.UnknownSkill,
                SkillLearnRejectReason.OutOfRange,
                SkillLearnRejectReason.WrongClass,
                SkillLearnRejectReason.LevelTooLow,
                SkillLearnRejectReason.AlreadyKnown,
            }.Select(r => (byte)r));
        Assert.Equal(6, Enum.GetValues<SkillLearnRejectReason>().Length);
    }

    [Fact]
    public void LearnedSkills_EqualityIsByContentInOrder()
    {
        string[] ids = ["a", "b"];
        var learned = new LearnedSkills(ids);

        Assert.Equal(new LearnedSkills(ids.ToArray()), learned);
        Assert.Equal(new LearnedSkills(ids.ToArray()).GetHashCode(), learned.GetHashCode());
        Assert.NotEqual(new LearnedSkills(["b", "a"]), learned);
        Assert.Equal("LearnedSkills { SkillIds = [a, b] }", learned.ToString());
    }

    [Fact]
    public void DialogShown_EqualityIsByContent()
    {
        string[] choices = ["Voltar.", "Até logo."];
        var shown = new DialogShown(7, "Capitã", "Olá.", choices);

        Assert.Equal(new DialogShown(7, "Capitã", "Olá.", choices.ToArray()), shown);
        Assert.Equal(new DialogShown(7, "Capitã", "Olá.", choices.ToArray()).GetHashCode(), shown.GetHashCode());
        Assert.NotEqual(new DialogShown(7, "Capitã", "Olá.", ["Até logo.", "Voltar."]), shown);
        Assert.NotEqual(new DialogShown(7, "Capitã", "Oi.", choices), shown);
        Assert.NotEqual(new DialogShown(8, "Capitã", "Olá.", choices), shown);
        Assert.Contains("Até logo.", shown.ToString());
    }

    [Fact]
    public void DialogRejectReason_ValuesAreFixed()
    {
        Assert.Equal(
            [0, 1, 2, 3, 4, 5, 6],
            new[]
            {
                DialogRejectReason.Unknown,
                DialogRejectReason.InvalidTarget,
                DialogRejectReason.OutOfRange,
                DialogRejectReason.NoDialogOpen,
                DialogRejectReason.InvalidChoice,
                DialogRejectReason.InCombat,
                DialogRejectReason.Karma,
            }.Select(r => (int)r));
    }

    [Fact]
    public void PvpStatus_ValuesAreFixed()
    {
        Assert.Equal(
            [0, 1, 2],
            new[] { PvpStatus.Normal, PvpStatus.Flagged, PvpStatus.Karma }.Select(s => (int)s));
    }

    [Fact]
    public void RoundTrip_EntityAppearance()
    {
        string[] slots = ["espada-de-desbravador", "escudo-de-tabuas", "", "gibao-de-tharn", "", "", "", ""];

        var decoded = Assert.IsType<EntityAppearance>(RoundTrip(new EntityAppearance(7, slots, TestAppearance.Other)));
        Assert.Equal(new EntityAppearance(7, slots.ToArray(), TestAppearance.Other with { }), decoded);
        Assert.Equal(
            new EntityAppearance(7, slots.ToArray(), TestAppearance.Other with { }).GetHashCode(), decoded.GetHashCode());
        Assert.Equal(slots, decoded.Slots);
        Assert.Equal(TestAppearance.Other, decoded.Look);
        Assert.Contains("gibao-de-tharn", decoded.ToString());
        Assert.Contains("cabelo-ruivo", decoded.ToString());
        Assert.NotEqual(new EntityAppearance(7, Equipment.EmptyAppearance(), TestAppearance.Other), decoded);
        Assert.NotEqual(new EntityAppearance(7, slots.ToArray(), CharacterLookDefaults.Look), decoded);
    }

    [Fact]
    public void EquipmentRejectReason_ValuesAreFixed()
    {
        Assert.Equal(
            [0, 1, 2, 3, 4, 5, 6, 7, 8, 9],
            new[]
            {
                EquipmentRejectReason.None,
                EquipmentRejectReason.InvalidSlot,
                EquipmentRejectReason.EmptySource,
                EquipmentRejectReason.NotEquipment,
                EquipmentRejectReason.WrongSlot,
                EquipmentRejectReason.WrongClass,
                EquipmentRejectReason.LevelTooLow,
                EquipmentRejectReason.OffHandBlocked,
                EquipmentRejectReason.InventoryFull,
                EquipmentRejectReason.Dead,
            }.Select(r => (int)r));
    }

    [Fact]
    public void RoundTrip_InventoryState()
    {
        InventorySlotState[] slots =
        [
            new(0, "espada-de-desbravador", 1),
            new(5, "pedra-com-marca", 12),
        ];

        var decoded = Assert.IsType<InventoryState>(RoundTrip(new InventoryState(30, slots)));
        Assert.Equal(30, decoded.SlotCount);
        Assert.Equal(slots, decoded.Slots);
        Assert.Contains("pedra-com-marca", decoded.ToString());
        Assert.Empty(Assert.IsType<InventoryState>(RoundTrip(new InventoryState(30, []))).Slots);
    }

    [Fact]
    public void SkillRejectReason_ValuesAreFixed()
    {
        Assert.Equal(
            [0, 1, 2, 3, 4, 5, 6, 7],
            new[]
            {
                SkillRejectReason.Unknown,
                SkillRejectReason.UnknownSkill,
                SkillRejectReason.InvalidTarget,
                SkillRejectReason.SafeZone,
                SkillRejectReason.OnCooldown,
                SkillRejectReason.NotEnoughMana,
                SkillRejectReason.OutOfRange,
                SkillRejectReason.NoLineOfSight,
            }.Select(r => (int)r));
    }

    [Fact]
    public void RoundTrip_RespawnRequest()
    {
        Assert.IsType<RespawnRequest>(RoundTrip(new RespawnRequest()));
    }

    [Theory]
    [InlineData(1L, 7)]
    [InlineData(5_000_000_000L, 123)]
    public void RoundTrip_ExperienceGained(long amount, int sourceId)
    {
        var original = new ExperienceGained(amount, sourceId);

        Assert.Equal(original, Assert.IsType<ExperienceGained>(RoundTrip(original)));
    }

    [Fact]
    public void RoundTrip_EntityLevelUp()
    {
        var original = new EntityLevelUp(9, 30);

        Assert.Equal(original, Assert.IsType<EntityLevelUp>(RoundTrip(original)));
    }

    [Fact]
    public void RoundTrip_EntityDied()
    {
        var original = new EntityDied(42);

        Assert.Equal(original, Assert.IsType<EntityDied>(RoundTrip(original)));
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(175L)]
    public void RoundTrip_ExperienceLost(long amount)
    {
        var original = new ExperienceLost(amount);

        Assert.Equal(original, Assert.IsType<ExperienceLost>(RoundTrip(original)));
    }

    [Fact]
    public void RoundTrip_SelectTarget()
    {
        var original = new SelectTarget(42);

        var decoded = Assert.IsType<SelectTarget>(RoundTrip(original));
        Assert.Equal(original, decoded);
    }

    [Fact]
    public void RoundTrip_ClearTarget()
    {
        Assert.IsType<ClearTarget>(RoundTrip(new ClearTarget()));
    }

    [Theory]
    [InlineData(1, 2, 7, 1000)]
    [InlineData(3, 9, 1, 1)]
    [InlineData(3, 9, 25, 0)]
    public void RoundTrip_EntityDamaged(int attackerId, int targetId, int damage, int permille)
    {
        var original = new EntityDamaged(attackerId, targetId, damage, permille);

        var decoded = Assert.IsType<EntityDamaged>(RoundTrip(original));
        Assert.Equal(original, decoded);
    }

    [Theory]
    [InlineData(EntityKind.Player, 1)]
    [InlineData(EntityKind.Monster, 7)]
    [InlineData(EntityKind.Npc, 30)]
    [InlineData(EntityKind.Gatherable, 1)]
    public void RoundTrip_EntitySpawnedWithKindAndLevel(EntityKind kind, int level)
    {
        var original = new EntitySpawned(5, "Saqueador", 10, 20, kind, level);

        var decoded = Assert.IsType<EntitySpawned>(RoundTrip(original));
        Assert.Equal(original, decoded);
    }

    [Fact]
    public void EntitySpawned_DefaultsToPlayerLevelOne()
    {
        Assert.Equal(new EntitySpawned(1, "Ana", 2, 3, EntityKind.Player, 1), new EntitySpawned(1, "Ana", 2, 3));
        Assert.Equal(0, (byte)EntityKind.Player);
        Assert.Equal(1, (byte)EntityKind.Monster);
        Assert.Equal(2, (byte)EntityKind.Npc);
        Assert.Equal(3, (byte)EntityKind.Gatherable);
    }

    [Fact]
    public void RejectReason_KeepsOldCodesAndAddsAccountCodes()
    {
        Assert.Equal(0, (byte)RejectReason.Unknown);
        Assert.Equal(1, (byte)RejectReason.VersionMismatch);
        Assert.Equal(2, (byte)RejectReason.InvalidName);
        Assert.Equal(3, (byte)RejectReason.NameInUse);
        Assert.Equal(4, (byte)RejectReason.UsernameTaken);
        Assert.Equal(5, (byte)RejectReason.InvalidCredentials);
        Assert.Equal(6, (byte)RejectReason.AccountInUse);
        Assert.Equal(7, (byte)RejectReason.TooManyAttempts);
        Assert.Equal(8, (byte)RejectReason.CharacterLimitReached);
        Assert.Equal(9, (byte)RejectReason.InvalidClass);
        Assert.Equal(10, (byte)RejectReason.CharacterInUse);
        Assert.Equal(11, (byte)RejectReason.CharacterNotFound);
        Assert.Equal(12, (byte)RejectReason.DeleteConfirmationMismatch);
        Assert.Equal(13, (byte)RejectReason.InvalidAppearance);
        Assert.Equal(0, (byte)AccountOperation.CreateAccount);
        Assert.Equal(1, (byte)AccountOperation.Login);
        Assert.Equal(0, (byte)CharacterOperation.Create);
        Assert.Equal(1, (byte)CharacterOperation.Enter);
        Assert.Equal(2, (byte)CharacterOperation.Delete);
    }

    [Fact]
    public void RoundTrip_DeleteCharacterRequest()
    {
        var original = new DeleteCharacterRequest("Aldric", "aldric");

        var decoded = Assert.IsType<DeleteCharacterRequest>(RoundTrip(original));
        Assert.Equal(original, decoded);
    }

    [Fact]
    public void RoundTrip_ListCharactersRequest()
    {
        Assert.IsType<ListCharactersRequest>(RoundTrip(new ListCharactersRequest()));
    }

    [Fact]
    public void RoundTrip_CreateCharacterRequest()
    {
        var original = new CreateCharacterRequest("Aldric", "arqueiro", TestAppearance.Other);

        var decoded = Assert.IsType<CreateCharacterRequest>(RoundTrip(original));
        Assert.Equal(original, decoded);
        Assert.Equal(TestAppearance.Other, decoded.Look);
        Assert.NotEqual(new CreateCharacterRequest("Aldric", "arqueiro", CharacterLookDefaults.Look), decoded);
    }

    [Fact]
    public void RoundTrip_CreateCharacterRequestWithoutLook_DecodesNull()
    {
        var decoded = Assert.IsType<CreateCharacterRequest>(RoundTrip(new CreateCharacterRequest("Aldric", "dk", null!)));

        Assert.Null(decoded.Look);
    }

    [Fact]
    public void CharacterLook_EqualityComparesEachId()
    {
        var look = new CharacterLook("feminino", "pele-escura", "penteado-cacheado", "cabelo-ruivo");

        Assert.Equal(TestAppearance.Other, look);
        Assert.Equal(TestAppearance.Other.GetHashCode(), look.GetHashCode());
        Assert.NotEqual(look with { GenderId = "masculino" }, look);
        Assert.NotEqual(look with { SkinToneId = "pele-clara" }, look);
        Assert.NotEqual(look with { HairstyleId = "penteado-liso" }, look);
        Assert.NotEqual(look with { HairColorId = "cabelo-preto" }, look);
    }

    [Fact]
    public void RoundTrip_EnterWorldRequest()
    {
        var original = new EnterWorldRequest("Aldric");

        var decoded = Assert.IsType<EnterWorldRequest>(RoundTrip(original));
        Assert.Equal(original, decoded);
    }

    [Fact]
    public void RoundTrip_CharacterList()
    {
        CharacterSummary[] characters =
        [
            new("Aldric", "dk", 1, "vila-de-tharn", ["espada-de-desbravador", "escudo-de-tabuas", "", "", "", "", "", "capa-do-recruta"], CharacterLookDefaults.Look),
            new("Brann", "healer", 12, "pastos-do-moinho", Equipment.EmptyAppearance(), TestAppearance.Other),
        ];

        var decoded = Assert.IsType<CharacterList>(RoundTrip(new CharacterList(characters)));
        Assert.Equal(characters, decoded.Characters);
        Assert.Equal(TestAppearance.Other, decoded.Characters[1].Look);
        Assert.Contains("Brann", decoded.ToString());
        Assert.Contains("capa-do-recruta", decoded.ToString());
        Assert.Contains("penteado-cacheado", decoded.ToString());
    }

    [Fact]
    public void CharacterSummary_EqualityComparesTheVisibleEquipmentContentAndTheLook()
    {
        var look = CharacterLookDefaults.Look;
        var summary = new CharacterSummary("Aldric", "dk", 1, "vila-de-tharn", ["espada-de-desbravador", "", "", "", "", "", "", ""], look);

        Assert.Equal(
            new CharacterSummary("Aldric", "dk", 1, "vila-de-tharn", ["espada-de-desbravador", "", "", "", "", "", "", ""], look with { }),
            summary);
        Assert.Equal(
            new CharacterSummary("Aldric", "dk", 1, "vila-de-tharn", ["espada-de-desbravador", "", "", "", "", "", "", ""], look with { }).GetHashCode(),
            summary.GetHashCode());
        Assert.NotEqual(new CharacterSummary("Aldric", "dk", 1, "vila-de-tharn", Equipment.EmptyAppearance(), look), summary);
        Assert.NotEqual(new CharacterSummary("Aldric", "dk", 2, "vila-de-tharn", ["espada-de-desbravador", "", "", "", "", "", "", ""], look), summary);
        Assert.NotEqual(
            new CharacterSummary("Aldric", "dk", 1, "vila-de-tharn", ["espada-de-desbravador", "", "", "", "", "", "", ""], TestAppearance.Other),
            summary);
        Assert.Contains("VisibleEquipment = [espada-de-desbravador", summary.ToString());
        Assert.Contains("Look = CharacterLook { GenderId = masculino", summary.ToString());
    }

    [Fact]
    public void RoundTrip_EmptyCharacterList()
    {
        var decoded = Assert.IsType<CharacterList>(RoundTrip(new CharacterList([])));
        Assert.Empty(decoded.Characters);
    }

    [Theory]
    [InlineData(CharacterOperation.Create, true, RejectReason.Unknown)]
    [InlineData(CharacterOperation.Create, false, RejectReason.CharacterLimitReached)]
    [InlineData(CharacterOperation.Enter, false, RejectReason.CharacterInUse)]
    [InlineData(CharacterOperation.Enter, false, RejectReason.CharacterNotFound)]
    [InlineData(CharacterOperation.Delete, true, RejectReason.Unknown)]
    [InlineData(CharacterOperation.Delete, false, RejectReason.DeleteConfirmationMismatch)]
    public void RoundTrip_CharacterResult(CharacterOperation operation, bool success, RejectReason reason)
    {
        var original = new CharacterResult(operation, success, reason);

        var decoded = Assert.IsType<CharacterResult>(RoundTrip(original));
        Assert.Equal(original, decoded);
    }

    [Fact]
    public void ToString_HidesPassword()
    {
        IMessage[] messages = [new LoginRequest("u", "segredo123"), new CreateAccountRequest("u", "segredo123")];

        foreach (var message in messages)
        {
            var text = message.ToString();
            Assert.DoesNotContain("segredo123", text);
            Assert.Contains("***", text);
            Assert.Contains("Username = u", text);

            var command = Valdren.Server.Network.IncomingCommand.Received(1, message).ToString();
            Assert.DoesNotContain("segredo123", command);
            Assert.Contains("***", command);
        }
    }

    [Theory]
    [InlineData(Direction.None)]
    [InlineData(Direction.North)]
    [InlineData(Direction.NorthEast)]
    [InlineData(Direction.East)]
    [InlineData(Direction.SouthEast)]
    [InlineData(Direction.South)]
    [InlineData(Direction.SouthWest)]
    [InlineData(Direction.West)]
    [InlineData(Direction.NorthWest)]
    public void RoundTrip_MoveIntent(Direction direction)
    {
        var original = new MoveIntent(direction);

        var decoded = Assert.IsType<MoveIntent>(RoundTrip(original));
        Assert.Equal(original, decoded);
    }

    [Fact]
    public void RoundTrip_ServerWelcome()
    {
        var original = new ServerWelcome(42, "vila-de-tharn");

        var decoded = Assert.IsType<ServerWelcome>(RoundTrip(original));
        Assert.Equal(original, decoded);
        Assert.Equal("vila-de-tharn", decoded.ZoneId);
    }

    [Fact]
    public void RoundTrip_ServerWelcome_KeepsZoneIdTextAsIs()
    {
        // O codec não valida o id: quem recebe confere o formato antes de usar.
        var original = new ServerWelcome(1, "../Fora");

        var decoded = Assert.IsType<ServerWelcome>(RoundTrip(original));
        Assert.Equal("../Fora", decoded.ZoneId);
    }

    [Fact]
    public void RoundTrip_ServerReject()
    {
        var original = new ServerReject(RejectReason.VersionMismatch, "esperado 1");

        var decoded = Assert.IsType<ServerReject>(RoundTrip(original));
        Assert.Equal(original, decoded);
    }

    [Fact]
    public void RoundTrip_ServerReject_WithoutDetail()
    {
        var original = new ServerReject(RejectReason.InvalidName);

        var decoded = Assert.IsType<ServerReject>(RoundTrip(original));
        Assert.Equal(original, decoded);
        Assert.Null(decoded.Detail);
    }

    [Fact]
    public void RoundTrip_EntitySpawned()
    {
        var original = new EntitySpawned(3, "Lobo", -5, 12);

        var decoded = Assert.IsType<EntitySpawned>(RoundTrip(original));
        Assert.Equal(original, decoded);
    }

    [Fact]
    public void RoundTrip_EntityMoved()
    {
        var original = new EntityMoved(3, 10, 11, 250);

        var decoded = Assert.IsType<EntityMoved>(RoundTrip(original));
        Assert.Equal(original, decoded);
    }

    [Fact]
    public void RoundTrip_EntityDespawned()
    {
        var original = new EntityDespawned(3);

        var decoded = Assert.IsType<EntityDespawned>(RoundTrip(original));
        Assert.Equal(original, decoded);
    }

    [Fact]
    public void RoundTrip_ZoneChange()
    {
        var original = new ZoneChange("pastos-do-moinho", 79, 157);

        var decoded = Assert.IsType<ZoneChange>(RoundTrip(original));
        Assert.Equal(original, decoded);
        Assert.Equal("pastos-do-moinho", decoded.ZoneId);
        Assert.Equal((79, 157), (decoded.X, decoded.Y));
    }

    [Fact]
    public void RoundTrip_PlayerStatus()
    {
        var original = new PlayerStatus(30, 9_876_543_210L, 400, 526, 0, 117, 99, 31, 97, 64, 1500, 1, 107, 34);

        var decoded = Assert.IsType<PlayerStatus>(RoundTrip(original));
        Assert.Equal(original, decoded);
        Assert.Equal(9_876_543_210L, decoded.Experience);
        Assert.Equal((400, 526, 0, 117), (decoded.CurrentHp, decoded.MaxHp, decoded.CurrentMp, decoded.MaxMp));
    }

    [Fact]
    public void Encode_PrefixIsPayloadLengthLittleEndian()
    {
        var frame = MessageCodec.Encode(new LoginRequest("Aldric", "senha-boa-1"));

        var payloadLength = frame.Length - MessageCodec.HeaderLength;
        Assert.True(payloadLength > 0);
        Assert.Equal((uint)payloadLength, BinaryPrimitives.ReadUInt32LittleEndian(frame));
        Assert.Equal((byte)(payloadLength & 0xFF), frame[0]);
        Assert.Equal((byte)((payloadLength >> 8) & 0xFF), frame[1]);
        Assert.Equal(0, frame[2]);
        Assert.Equal(0, frame[3]);
    }

    [Fact]
    public void TryDecode_PartialHeader_ReturnsFalseUntilRestArrives()
    {
        var frame = MessageCodec.Encode(new EntityDespawned(9));

        var partial = new ReadOnlySequence<byte>(frame, 0, 2);
        Assert.False(MessageCodec.TryDecode(ref partial, out var none));
        Assert.Null(none);
        Assert.Equal(2, partial.Length);

        var full = new ReadOnlySequence<byte>(frame);
        Assert.True(MessageCodec.TryDecode(ref full, out var message));
        Assert.Equal(new EntityDespawned(9), message);
    }

    [Fact]
    public void TryDecode_PartialPayload_ReturnsFalseUntilRestArrives()
    {
        var frame = MessageCodec.Encode(new EntitySpawned(1, "Aldric", 4, 5));

        var partial = new ReadOnlySequence<byte>(frame, 0, frame.Length - 1);
        Assert.False(MessageCodec.TryDecode(ref partial, out var none));
        Assert.Null(none);
        Assert.Equal(frame.Length - 1, partial.Length);

        var full = new ReadOnlySequence<byte>(frame);
        Assert.True(MessageCodec.TryDecode(ref full, out var message));
        Assert.Equal(new EntitySpawned(1, "Aldric", 4, 5), message);
    }

    [Fact]
    public void TryDecode_FrameSplitAcrossSegments_Decodes()
    {
        var frame = MessageCodec.Encode(new EntityMoved(2, 3, 4, 200));
        var buffer = CreateSegmented(frame.AsMemory(0, 3), frame.AsMemory(3));

        Assert.True(MessageCodec.TryDecode(ref buffer, out var message));
        Assert.Equal(new EntityMoved(2, 3, 4, 200), message);
        Assert.Equal(0, buffer.Length);
    }

    [Fact]
    public void TryDecode_TwoFrames_ReturnsOneMessageAtATime()
    {
        var first = MessageCodec.Encode(new MoveIntent(Direction.East));
        var second = MessageCodec.Encode(new ServerWelcome(5, "vila-de-tharn"));
        var bytes = first.Concat(second).ToArray();
        var buffer = new ReadOnlySequence<byte>(bytes);

        Assert.True(MessageCodec.TryDecode(ref buffer, out var message1));
        Assert.Equal(new MoveIntent(Direction.East), message1);
        Assert.Equal(second.Length, buffer.Length);

        Assert.True(MessageCodec.TryDecode(ref buffer, out var message2));
        Assert.Equal(new ServerWelcome(5, "vila-de-tharn"), message2);
        Assert.Equal(0, buffer.Length);

        Assert.False(MessageCodec.TryDecode(ref buffer, out _));
    }

    [Fact]
    public void TryDecode_FrameAboveLimit_Throws()
    {
        var bytes = new byte[MessageCodec.HeaderLength];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, Protocol.MaxFrameLength + 1);
        var buffer = new ReadOnlySequence<byte>(bytes);

        var ex = Assert.Throws<InvalidDataException>(() => MessageCodec.TryDecode(ref buffer, out _));
        Assert.Contains("limite", ex.Message);
    }

    [Fact]
    public void TryDecode_FrameAtLimit_IsNotRejectedByLength()
    {
        var bytes = new byte[MessageCodec.HeaderLength];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, Protocol.MaxFrameLength);
        var buffer = new ReadOnlySequence<byte>(bytes);

        // Tamanho no limite é aceito; sem o conteúdo, o quadro só está incompleto.
        Assert.False(MessageCodec.TryDecode(ref buffer, out _));
        Assert.Equal(MessageCodec.HeaderLength, buffer.Length);
    }

    [Fact]
    public void TryDecode_InvalidPayload_ThrowsInvalidData()
    {
        // Tag de união que não existe no protocolo.
        byte[] bytes = [1, 0, 0, 0, 250];
        var buffer = new ReadOnlySequence<byte>(bytes);

        Assert.Throws<InvalidDataException>(() => MessageCodec.TryDecode(ref buffer, out _));
    }

    [Fact]
    public void TryDecode_TruncatedPayloadInsideCompleteFrame_ThrowsInvalidDataWithoutAdvancing()
    {
        var original = MessageCodec.Encode(new EntitySpawned(7, "Aldric", 1, 2));
        var payload = original.AsSpan(MessageCodec.HeaderLength);

        // Cada corte do conteúdo vira um quadro completo, mas com a mensagem pela metade.
        for (var cut = 1; cut < payload.Length; cut++)
        {
            var bytes = new byte[MessageCodec.HeaderLength + cut];
            BinaryPrimitives.WriteUInt32LittleEndian(bytes, (uint)cut);
            payload[..cut].CopyTo(bytes.AsSpan(MessageCodec.HeaderLength));
            var buffer = new ReadOnlySequence<byte>(bytes);

            var ex = Assert.Throws<InvalidDataException>(() => MessageCodec.TryDecode(ref buffer, out _));
            Assert.NotNull(ex.InnerException);
            Assert.Equal(bytes.Length, buffer.Length);
        }
    }

    [Fact]
    public void TryDecode_NullPayload_ThrowsInvalidData()
    {
        // 255 é o marcador de objeto nulo da união do MemoryPack.
        byte[] bytes = [1, 0, 0, 0, 255];
        var buffer = new ReadOnlySequence<byte>(bytes);

        Assert.Throws<InvalidDataException>(() => MessageCodec.TryDecode(ref buffer, out _));
        Assert.Equal(bytes.Length, buffer.Length);
    }

    [Fact]
    public void TryDecode_InvalidPayload_KeepsOriginalExceptionAndBuffer()
    {
        byte[] bytes = [1, 0, 0, 0, 250];
        var buffer = new ReadOnlySequence<byte>(bytes);

        var ex = Assert.Throws<InvalidDataException>(() => MessageCodec.TryDecode(ref buffer, out _));
        Assert.NotNull(ex.InnerException);
        Assert.Contains("válida", ex.Message);
        Assert.Equal(bytes.Length, buffer.Length);
    }

    [Fact]
    public void TryDecode_RandomPayloads_OnlyDecodeOrThrowInvalidData()
    {
        // Semente fixa: o teste é repetível.
        var random = new Random(2026_12_01);
        for (var i = 0; i < 5000; i++)
        {
            var length = random.Next(1, 64);
            var bytes = new byte[MessageCodec.HeaderLength + length];
            BinaryPrimitives.WriteUInt32LittleEndian(bytes, (uint)length);
            random.NextBytes(bytes.AsSpan(MessageCodec.HeaderLength));

            // Metade das vezes, usa uma tag válida, para exercitar o conteúdo
            // de cada tipo de mensagem, e não só a tag.
            if (i % 2 == 0)
            {
                byte[] tags = [0, 1, 2, 3, 4, 5, 6, 100, 101, 102, 103, 104, 105, 106, 107, 108];
                bytes[MessageCodec.HeaderLength] = tags[random.Next(tags.Length)];
            }

            var buffer = new ReadOnlySequence<byte>(bytes);
            try
            {
                Assert.True(MessageCodec.TryDecode(ref buffer, out var message));
                Assert.NotNull(message);
                Assert.Equal(0, buffer.Length);
            }
            catch (InvalidDataException)
            {
                Assert.Equal(bytes.Length, buffer.Length);
            }
        }
    }

    [Fact]
    public void Encode_MessageAboveLimit_Throws()
    {
        var hugeName = new string('a', Protocol.MaxFrameLength + 1);

        var ex = Assert.Throws<InvalidDataException>(
            () => MessageCodec.Encode(new EntitySpawned(1, hugeName, 0, 0)));
        Assert.Contains("limite", ex.Message);
    }

    [Fact]
    public void Encode_Null_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => MessageCodec.Encode(null!));
    }

    private static ReadOnlySequence<byte> CreateSegmented(ReadOnlyMemory<byte> first, ReadOnlyMemory<byte> second)
    {
        var start = new Segment(first);
        var end = start.Append(second);
        return new ReadOnlySequence<byte>(start, 0, end, end.Memory.Length);
    }

    private sealed class Segment : ReadOnlySequenceSegment<byte>
    {
        public Segment(ReadOnlyMemory<byte> memory)
        {
            Memory = memory;
        }

        public Segment Append(ReadOnlyMemory<byte> memory)
        {
            var next = new Segment(memory) { RunningIndex = RunningIndex + Memory.Length };
            Next = next;
            return next;
        }
    }
}
