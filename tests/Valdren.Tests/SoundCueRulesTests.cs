using Valdren.Shared.Audio;
using Valdren.Shared.Combat;
using Valdren.Shared.Data;
using Valdren.Shared.Messages;

namespace Valdren.Tests;

/// <summary>A tabela de evento para som (#273) de <see cref="SoundCueRules"/>.</summary>
public class SoundCueRulesTests
{
    private const int Self = 7;
    private const int Other = 20;
    private const int Monster = 300;

    public static TheoryData<IServerMessage, string> EffectMessages() => new()
    {
        { new QuestAccepted("q", [0]), SoundEvents.QuestAccepted },
        { new QuestCompleted("q"), SoundEvents.QuestCompleted },
        { new ItemLooted("pocao-de-vida", 1, LootDestination.Inventory), SoundEvents.Loot },
        { new ItemLooted("ouro", 30, LootDestination.Inventory), SoundEvents.Gold },
        { new ShopDealCompleted(Other, "x", 1, 10, 0, "Fulano", false), SoundEvents.ShopDeal },
        { new TradeClosed("Fulano", TradeCloseReason.Completed), SoundEvents.TradeCompleted },
        { new EntityLevelUp(Self, 5), SoundEvents.LevelUp },
        { new EntityDied(Self), SoundEvents.PlayerDeath },
        { new EntityMoved(Self, 3, 4, 300), SoundEvents.Step },
    };

    [Theory]
    [MemberData(nameof(EffectMessages))]
    public void Messages_OfTheSelf_PlayTheirEffect_WithoutPosition(IServerMessage message, string expected)
    {
        var cue = Assert.Single(SoundCueRules.ForMessage(message, Self));

        Assert.Equal(new SoundCue(expected, SoundChannel.Effects, null), cue);
    }

    [Fact]
    public void LevelUpAndDeath_OfOthers_ArePositional()
    {
        Assert.Equal(
            new SoundCue(SoundEvents.LevelUp, SoundChannel.Effects, Other),
            Assert.Single(SoundCueRules.ForMessage(new EntityLevelUp(Other, 3), Self)));
        Assert.Equal(
            new SoundCue(SoundEvents.PlayerDeath, SoundChannel.Effects, Other),
            Assert.Single(SoundCueRules.ForMessage(new EntityDied(Other), Self)));
    }

    [Fact]
    public void StepsOfOthers_AndOutsideTheGame_DoNotPlay()
    {
        Assert.Empty(SoundCueRules.ForMessage(new EntityMoved(Other, 1, 1, 300), Self));
        Assert.Empty(SoundCueRules.ForMessage(new EntityMoved(Self, 1, 1, 300), null));
    }

    [Theory]
    [InlineData(TradeCloseReason.Cancelled)]
    [InlineData(TradeCloseReason.PartnerCancelled)]
    [InlineData(TradeCloseReason.Declined)]
    [InlineData(TradeCloseReason.InventoryFull)]
    public void TradeClosed_NotCompleted_DoesNotPlay(TradeCloseReason reason)
    {
        Assert.Empty(SoundCueRules.ForMessage(new TradeClosed("Fulano", reason), Self));
    }

    public static TheoryData<IServerMessage> Rejections() => new()
    {
        new ItemUseRejected("x", default),
        new SkillLearnRejected("x", default),
        new SkillRejected("x", default),
        new DialogRejected(default),
        new QuestRejected("q", default),
        new GatherRejected(1, default),
        new EquipmentRejected(default),
        new ChatRejected(default),
        new PartyRejected(default),
        new TradeRejected(default),
        new ShopRejected(default),
    };

    [Theory]
    [MemberData(nameof(Rejections))]
    public void Rejections_PlayError_OnTheInterface(IServerMessage message)
    {
        Assert.Equal(
            new SoundCue(SoundEvents.Error, SoundChannel.Interface, null),
            Assert.Single(SoundCueRules.ForMessage(message, Self)));
    }

    [Fact]
    public void OtherMessages_DoNotPlay()
    {
        Assert.Empty(SoundCueRules.ForMessage(new EntityDespawned(Other), Self));
        Assert.Empty(SoundCueRules.ForMessage(new KarmaChanged(3), Self));
    }

    [Theory]
    [InlineData(ProjectileKind.Slash, SoundEvents.SlashHit)]
    [InlineData(ProjectileKind.Impact, SoundEvents.ImpactHit)]
    [InlineData(ProjectileKind.Pierce, SoundEvents.Arrow)]
    [InlineData(ProjectileKind.Magic, SoundEvents.MagicHit)]
    public void HitEvent_FollowsTheKind(ProjectileKind kind, string expected)
    {
        Assert.Equal(expected, SoundCueRules.HitEvent(kind));
    }

    [Fact]
    public void Damage_BySelf_PhysicalHit_PlaysHitAndTargetHit_WithoutPosition()
    {
        var cues = SoundCueRules.ForDamage(ProjectileKind.Slash, Self, Monster, Self, true, 500);

        Assert.Equal(
            [
                new SoundCue(SoundEvents.SlashHit, SoundChannel.Effects, null),
                new SoundCue(SoundEvents.TargetHit, SoundChannel.Effects, null),
            ],
            cues);
    }

    [Fact]
    public void Damage_BySelf_Magic_HasNoTargetHit()
    {
        var cues = SoundCueRules.ForDamage(ProjectileKind.Magic, Self, Monster, Self, true, 500);

        Assert.Equal([new SoundCue(SoundEvents.MagicHit, SoundChannel.Effects, null)], cues);
    }

    [Fact]
    public void Damage_OnSelf_PlaysHitAtTheAttacker_AndDamageTaken()
    {
        var cues = SoundCueRules.ForDamage(ProjectileKind.Impact, Monster, Self, Self, false, 800);

        Assert.Equal(
            [
                new SoundCue(SoundEvents.ImpactHit, SoundChannel.Effects, Monster),
                new SoundCue(SoundEvents.DamageTaken, SoundChannel.Effects, null),
            ],
            cues);
    }

    [Fact]
    public void Damage_KillingAMonster_PlaysMonsterDeathAtTheMonster()
    {
        var cues = SoundCueRules.ForDamage(ProjectileKind.Pierce, Other, Monster, Self, true, 0);

        Assert.Equal(
            [
                new SoundCue(SoundEvents.Arrow, SoundChannel.Effects, Other),
                new SoundCue(SoundEvents.MonsterDeath, SoundChannel.Effects, Monster),
            ],
            cues);
    }

    [Fact]
    public void Damage_KillingAPlayer_HasNoMonsterDeath()
    {
        var cues = SoundCueRules.ForDamage(ProjectileKind.Slash, Other, Other + 1, Self, false, 0);

        Assert.Equal([new SoundCue(SoundEvents.SlashHit, SoundChannel.Effects, Other)], cues);
    }

    [Fact]
    public void Skill_WithHeal_PlaysHeal()
    {
        var skill = Skill(new SkillEffectData(SkillEffectType.Heal, Power: 10));

        Assert.Equal(
            [new SoundCue(SoundEvents.Heal, SoundChannel.Effects, null)],
            SoundCueRules.ForSkillUsed(skill, ProjectileKind.Magic, Self, Self));
        Assert.Equal(
            [new SoundCue(SoundEvents.Heal, SoundChannel.Effects, Other)],
            SoundCueRules.ForSkillUsed(skill, ProjectileKind.Magic, Other, Self));
    }

    [Fact]
    public void Skill_Magic_PlaysMagicCast_AtTheCaster()
    {
        var skill = Skill(new SkillEffectData(SkillEffectType.Damage, AttackType.Magic, Power: 10));

        Assert.Equal(
            [new SoundCue(SoundEvents.MagicCast, SoundChannel.Effects, Other)],
            SoundCueRules.ForSkillUsed(skill, ProjectileKind.Magic, Other, Self));
    }

    [Fact]
    public void Skill_Physical_OrUnknown_DoesNotPlay()
    {
        var skill = Skill(new SkillEffectData(SkillEffectType.Damage, Power: 10));

        Assert.Empty(SoundCueRules.ForSkillUsed(skill, ProjectileKind.Slash, Self, Self));
        Assert.Empty(SoundCueRules.ForSkillUsed(null, ProjectileKind.Magic, Self, Self));
    }

    private static SkillData Skill(SkillEffectData effect) =>
        new("teste", "Teste", "Teste", "guerreiro", 1, 0, 0, 3, SkillTargetType.Enemy, 0, [effect]);
}
