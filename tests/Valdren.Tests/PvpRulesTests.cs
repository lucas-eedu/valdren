using Valdren.Shared.Pvp;

namespace Valdren.Tests;

/// <summary>Regras puras do PvP (#238), sem relógio nem rede (ver <c>docs/tecnico/pvp.md</c>).</summary>
public class PvpRulesTests
{
    private static readonly TimeSpan T = TimeSpan.FromSeconds(100);

    // Status

    [Fact]
    public void StatusOf_KarmaWinsOverTheFlag()
    {
        Assert.Equal(PvpStatus.Karma, PvpRules.StatusOf(1, T + TimeSpan.FromSeconds(10), T));
        Assert.Equal(PvpStatus.Karma, PvpRules.StatusOf(100, null, T));
    }

    [Fact]
    public void StatusOf_FlaggedOnlyInsideTheDeadline()
    {
        Assert.Equal(PvpStatus.Flagged, PvpRules.StatusOf(0, T + TimeSpan.FromTicks(1), T));
        Assert.Equal(PvpStatus.Normal, PvpRules.StatusOf(0, T, T)); // no limite exato, já venceu
        Assert.Equal(PvpStatus.Normal, PvpRules.StatusOf(0, T - TimeSpan.FromSeconds(1), T));
        Assert.Equal(PvpStatus.Normal, PvpRules.StatusOf(0, null, T));
    }

    [Fact]
    public void PvpState_ClampsTheKarmaAndUsesTheRule()
    {
        var state = new PvpState(-5);
        Assert.Equal(0, state.Karma);
        state.Karma = 99_999;
        Assert.Equal(PvpRules.MaxKarma, state.Karma);

        state.Karma = 0;
        state.FlaggedUntil = T + TimeSpan.FromSeconds(1);
        Assert.Equal(PvpStatus.Flagged, state.StatusAt(T));
        Assert.Equal(PvpStatus.Normal, state.StatusAt(T + TimeSpan.FromSeconds(1)));
    }

    [Fact]
    public void Constants_AreTheProvisionalValues()
    {
        Assert.Equal(20, PvpRules.MinLevel);
        Assert.Equal(TimeSpan.FromSeconds(30), PvpRules.FlagDuration);
        Assert.Equal(100, PvpRules.KarmaPerKill);
        Assert.Equal(10_000, PvpRules.MaxKarma);
        Assert.Equal(5, PvpRules.KarmaPerMonsterKill);
        Assert.Equal(25, PvpRules.DropChancePercent);
    }

    // Quem bate em quem

    [Fact]
    public void CanAttack_FlaggedOrKarmaTarget_WithoutForcing()
    {
        Assert.True(PvpRules.CanAttack(false, 20, 20, true, false, PvpStatus.Flagged, false));
        Assert.True(PvpRules.CanAttack(false, 30, 25, true, false, PvpStatus.Karma, false));
    }

    [Fact]
    public void CanAttack_NormalTarget_OnlyForced()
    {
        Assert.False(PvpRules.CanAttack(false, 20, 20, true, false, PvpStatus.Normal, false));
        Assert.True(PvpRules.CanAttack(false, 20, 20, true, false, PvpStatus.Normal, true));
    }

    [Theory]
    [InlineData(true, 20, 20, true, false)] // zona segura
    [InlineData(false, 19, 20, true, false)] // quem bate abaixo do 20
    [InlineData(false, 20, 19, true, false)] // alvo abaixo do 20
    [InlineData(false, 20, 20, false, false)] // alguém morto
    [InlineData(false, 20, 20, true, true)] // mesmo grupo
    public void CanAttack_Refusals_EvenForcedAgainstKarma(bool safe, int attackerLevel, int targetLevel, bool alive, bool party)
    {
        Assert.False(PvpRules.CanAttack(safe, attackerLevel, targetLevel, alive, party, PvpStatus.Karma, true));
    }

    [Fact]
    public void MeetsLevel_From20()
    {
        Assert.False(PvpRules.MeetsLevel(19));
        Assert.True(PvpRules.MeetsLevel(20));
        Assert.True(PvpRules.MeetsLevel(30));
    }

    // Marcação e karma

    [Fact]
    public void FlagsAttacker_ExceptAgainstKarma()
    {
        Assert.True(PvpRules.FlagsAttacker(PvpStatus.Normal));
        Assert.True(PvpRules.FlagsAttacker(PvpStatus.Flagged));
        Assert.False(PvpRules.FlagsAttacker(PvpStatus.Karma));
    }

    [Fact]
    public void GivesKarma_OnlyForANormalVictim()
    {
        Assert.True(PvpRules.GivesKarma(PvpStatus.Normal));
        Assert.False(PvpRules.GivesKarma(PvpStatus.Flagged));
        Assert.False(PvpRules.GivesKarma(PvpStatus.Karma));
    }

    [Fact]
    public void Karma_AddsUpToTheCeiling_AndFallsToZero()
    {
        Assert.Equal(100, PvpRules.AddKillKarma(0));
        Assert.Equal(250, PvpRules.AddKillKarma(150));
        Assert.Equal(10_000, PvpRules.AddKillKarma(9_950));
        Assert.Equal(10_000, PvpRules.AddKillKarma(10_000));

        Assert.Equal(95, PvpRules.ReduceByMonsterKill(100));
        Assert.Equal(0, PvpRules.ReduceByMonsterKill(3));
        Assert.Equal(0, PvpRules.ReduceByMonsterKill(0));
    }

    [Fact]
    public void DeathLossMultiplier_DoubleWithKarma()
    {
        Assert.Equal(100, PvpRules.DeathLossMultiplierPercent(0));
        Assert.Equal(200, PvpRules.DeathLossMultiplierPercent(1));
        Assert.Equal(200, PvpRules.DeathLossMultiplierPercent(10_000));
    }

    // Queda de item

    [Theory]
    [InlineData("espada-de-desbravador", true)] // equipamento
    [InlineData("tonico-de-cicatriz", true)] // consumível
    [InlineData("carta-do-comprador", false)] // missão
    [InlineData("ouro", false)] // moeda
    public void CanDropOnDeath_NeverQuestNorCurrency(string itemId, bool expected)
    {
        Assert.True(TestGameData.Real.TryGetItem(itemId, out var item));
        Assert.Equal(expected, PvpRules.CanDropOnDeath(item));
    }

    [Fact]
    public void ShouldDrop_With25PercentAndOnlyWithKarma()
    {
        Assert.True(PvpRules.ShouldDrop(1, new FixedCombatRandom(0)));
        Assert.True(PvpRules.ShouldDrop(1, new FixedCombatRandom(24)));
        Assert.False(PvpRules.ShouldDrop(1, new FixedCombatRandom(25)));

        var random = new FixedCombatRandom(0);
        Assert.False(PvpRules.ShouldDrop(0, random));
        Assert.Empty(random.Calls); // sem karma nem sorteia

        var drawn = new FixedCombatRandom(10);
        PvpRules.ShouldDrop(5, drawn);
        Assert.Equal([(0, 100)], drawn.Calls);
    }

    [Fact]
    public void PickDrop_DrawsAmongTheCandidates()
    {
        var random = new FixedCombatRandom(2);
        Assert.Equal(2, PvpRules.PickDrop(4, random));
        Assert.Equal([(0, 4)], random.Calls);
        Assert.Equal(-1, PvpRules.PickDrop(0, new FixedCombatRandom(0)));
    }

    // Textos e cores

    [Fact]
    public void SafeZoneNotice_OnlyWhenItChanges()
    {
        Assert.Null(PvpTexts.SafeZoneNotice(null, true));
        Assert.Null(PvpTexts.SafeZoneNotice(null, false));
        Assert.Null(PvpTexts.SafeZoneNotice(true, true));
        Assert.Null(PvpTexts.SafeZoneNotice(false, false));
        Assert.Equal("Você entrou numa zona segura.", PvpTexts.SafeZoneNotice(false, true));
        Assert.Equal("Você saiu da zona segura. Aqui outros jogadores podem atacar.", PvpTexts.SafeZoneNotice(true, false));
    }

    [Fact]
    public void Texts_KarmaDropAndNpc()
    {
        Assert.Equal("Seu karma agora é 100.", PvpTexts.KarmaNow(100));
        Assert.Equal("Seu karma foi limpo.", PvpTexts.KarmaNow(0));
        Assert.Equal("Você derrubou Espada x3 ao morrer.", PvpTexts.ItemDropped("Espada", 3));
        Assert.Equal("Você derrubou Espada ao morrer.", PvpTexts.ItemDropped("Espada", 1));
        Assert.Equal("Ninguém aqui fala com quem carrega sangue inocente.", PvpTexts.NpcRefusal);
        Assert.Equal("Atacar", PvpTexts.AttackMenu);
        Assert.Equal(PvpTexts.NpcRefusal, Valdren.Shared.Skills.SkillTexts.DialogRejected(Valdren.Shared.Messages.DialogRejectReason.Karma));
    }

    [Fact]
    public void NameColors_OnePerStatus()
    {
        Assert.Equal(((byte)0xFF, (byte)0xFF, (byte)0xFF), PvpNameColors.Of(PvpStatus.Normal));
        Assert.Equal(((byte)0xB0, (byte)0x70, (byte)0xFF), PvpNameColors.Of(PvpStatus.Flagged));
        Assert.Equal(((byte)0xFF, (byte)0x40, (byte)0x40), PvpNameColors.Of(PvpStatus.Karma));
        Assert.Equal(PvpNameColors.Of(PvpStatus.Normal), PvpNameColors.Of((PvpStatus)200));
    }
}
