using Valdren.Shared.ActionBar;
using Valdren.Shared.Hunting;
using Valdren.Shared.Messages;
using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>
/// Máquina do macro de caça (#232): ligar e recusar, escolha do alvo,
/// rotação das ofensivas, buffs, poções, cura, repetição, movimento dentro da
/// área, volta ao ponto de partida e paradas. Usa as skills de teste
/// (<see cref="TestSkills"/>) e os consumíveis reais.
/// </summary>
public class HuntMacroTests
{
    private const int SelfId = 100;
    private const string Zone = "z";
    private const string Strike = "golpe-teste";
    private const string Slow = "lentidao-teste";
    private const string Weaken = "fraqueza-teste";
    private const string Area = "area-teste";
    private const string Might = "forca-teste";
    private const string Heal = "cura-teste";
    private const string HpPotion = "tonico-de-cicatriz";
    private const string MpPotion = "infusao-de-vigilia";

    private static ZoneGrid Open(int width, int height) =>
        ZoneGrid.FromRows(Enumerable.Repeat(new string('.', width), height).ToArray());

    private static HuntInput Input(
        int x = 10,
        int y = 10,
        long now = 0,
        int? target = null,
        HuntMonster[]? monsters = null,
        ClientActionBar? bar = null,
        ActiveEffectsView? effects = null,
        Func<string, int>? count = null,
        int hp = 100,
        int mp = 100,
        bool alive = true,
        bool safe = false,
        string? zone = Zone,
        ZoneGrid? grid = null,
        bool noGrid = false,
        ZoneExit[]? exits = null,
        bool paused = false,
        int attackRange = 1) =>
        new(
            SelfId,
            x,
            y,
            alive,
            zone,
            safe,
            noGrid ? null : grid ?? Open(30, 30),
            exits ?? [],
            hp,
            100,
            mp,
            100,
            attackRange,
            target,
            monsters ?? [],
            bar,
            effects,
            count ?? (_ => 0),
            paused,
            now);

    /// <summary>Barra com os ids nos espaços dados (skill ou item), todos marcados e as skills aprendidas.</summary>
    private static ClientActionBar Bar(params (int Slot, string Id)[] slots)
    {
        var bar = new ClientActionBar(TestSkills.Data);
        var entries = slots
            .Select(s => new ActionBarEntry(
                s.Slot,
                TestSkills.Data.TryGetSkill(s.Id, out _) ? ActionBarSlotKind.Skill : ActionBarSlotKind.Item,
                s.Id,
                true))
            .ToArray();
        bar.Apply(new ActionBarState(entries));
        bar.SetLearned(TestSkills.Data.Skills.Select(s => s.Id));
        return bar;
    }

    private static HuntMacro Started(int radius = 3, HuntInput? input = null)
    {
        var macro = new HuntMacro();
        Assert.Equal(HuntStartResult.Started, macro.Start(new HuntSettings(radius, 50, 30), input ?? Input()));
        return macro;
    }

    private static IEnumerable<HuntCommand> Uses(HuntUpdate update) =>
        update.Commands.Where(c => c.Kind is HuntCommandKind.UseSkill or HuntCommandKind.UseSkillAtPoint or HuntCommandKind.UseItem);

    [Fact]
    public void Start_InSafeZone_Dead_OrWithoutZone_IsRefused()
    {
        var macro = new HuntMacro();

        Assert.Equal(HuntStartResult.SafeZone, macro.Start(HuntSettings.Default, Input(safe: true)));
        Assert.Equal(HuntStartResult.Dead, macro.Start(HuntSettings.Default, Input(alive: false)));
        Assert.Equal(HuntStartResult.NotReady, macro.Start(HuntSettings.Default, Input(noGrid: true)));
        Assert.Equal(HuntStartResult.NotReady, macro.Start(HuntSettings.Default, Input(zone: null)));
        Assert.False(macro.IsActive);
        Assert.Equal(HuntTexts.SafeZone, HuntTexts.ForStart(HuntStartResult.SafeZone));
        Assert.Equal(HuntTexts.Dead, HuntTexts.ForStart(HuntStartResult.Dead));
    }

    [Fact]
    public void Start_AnchorsAtTheCurrentTile_WithTheRadius_NeverAbove15()
    {
        var macro = new HuntMacro();

        Assert.Equal(HuntStartResult.Started, macro.Start(new HuntSettings(40, 50, 30), Input(x: 12, y: 9)));

        Assert.True(macro.IsActive);
        Assert.Equal((12, 9), macro.Anchor);
        Assert.Equal(HuntSettings.MaxRadiusTiles, macro.Settings.RadiusTiles);
        Assert.Equal(TileBounds.Around(12, 9, 15), macro.Area);
    }

    [Fact]
    public void PicksTheNearestMonsterInsideTheArea_NeverOneOutside()
    {
        var macro = Started(radius: 3);
        HuntMonster[] monsters = [new(1, 14, 10), new(2, 12, 12), new(3, 11, 12)];

        var update = macro.Tick(Input(monsters: monsters));

        Assert.Contains(HuntCommand.Select(3), update.Commands);
        Assert.DoesNotContain(HuntCommand.Select(1), update.Commands);
    }

    [Fact]
    public void OnlyMonstersOutsideTheArea_NoTarget()
    {
        var macro = Started(radius: 3);

        var update = macro.Tick(Input(monsters: [new(1, 14, 10), new(2, 10, 6)]));

        Assert.DoesNotContain(update.Commands, c => c.Kind == HuntCommandKind.SelectTarget);
    }

    [Fact]
    public void PrefersWhoAttackedInTheLast5Seconds()
    {
        var macro = Started(radius: 5);
        HuntMonster[] monsters = [new(1, 11, 10), new(2, 14, 10)];
        macro.NoteAttacker(2, 0);

        var update = macro.Tick(Input(monsters: monsters, now: 100));

        Assert.Contains(HuntCommand.Select(2), update.Commands);
    }

    [Fact]
    public void ForgetsAttackersAfter5Seconds()
    {
        var macro = Started(radius: 5);
        HuntMonster[] monsters = [new(1, 11, 10), new(2, 14, 10)];
        macro.NoteAttacker(2, 0);

        var update = macro.Tick(Input(monsters: monsters, now: HuntMacro.AttackerMemoryMs + 1));

        Assert.Contains(HuntCommand.Select(1), update.Commands);
    }

    [Fact]
    public void KeepsAValidTarget_EvenIfAnotherIsNearer()
    {
        var macro = Started(radius: 5);
        HuntMonster[] monsters = [new(1, 11, 10), new(2, 14, 10)];

        var update = macro.Tick(Input(monsters: monsters, target: 2));

        Assert.DoesNotContain(update.Commands, c => c.Kind is HuntCommandKind.SelectTarget or HuntCommandKind.ClearTarget);
    }

    [Fact]
    public void TargetThatLeftTheArea_IsSwapped_OrCleared()
    {
        var macro = Started(radius: 3);

        var swapped = macro.Tick(Input(monsters: [new(1, 14, 10), new(2, 12, 10)], target: 1));
        Assert.Contains(HuntCommand.Select(2), swapped.Commands);

        var cleared = macro.Tick(Input(monsters: [new(1, 14, 10)], target: 1, now: 100));
        Assert.Contains(HuntCommand.Clear(), cleared.Commands);
    }

    [Fact]
    public void DeadTarget_GoneFromTheList_IsSwapped()
    {
        var macro = Started(radius: 3);

        var update = macro.Tick(Input(monsters: [new(2, 12, 10)], target: 1));

        Assert.Contains(HuntCommand.Select(2), update.Commands);
    }

    [Fact]
    public void Offensives_RotateInSlotOrder_RespectingTheRepeatGuard()
    {
        var bar = Bar((0, Strike), (1, Slow), (3, Weaken));
        var macro = Started();
        HuntMonster[] monsters = [new(1, 11, 10)];

        var first = macro.Tick(Input(monsters: monsters, bar: bar, now: 0));
        Assert.Equal(new[] {HuntCommand.Skill(Strike, 1) }, Uses(first));

        Assert.Equal(new[] {HuntCommand.Skill(Slow, 1) }, Uses(macro.Tick(Input(monsters: monsters, bar: bar, target: 1, now: 100))));
        Assert.Equal(new[] {HuntCommand.Skill(Weaken, 1) }, Uses(macro.Tick(Input(monsters: monsters, bar: bar, target: 1, now: 200))));

        // Todas pedidas há menos de 600 ms: nada sai.
        Assert.Empty(Uses(macro.Tick(Input(monsters: monsters, bar: bar, target: 1, now: 300))));

        Assert.Equal(new[] {HuntCommand.Skill(Strike, 1) }, Uses(macro.Tick(Input(monsters: monsters, bar: bar, target: 1, now: 700))));
    }

    [Fact]
    public void SkillOnCooldown_IsSkipped_WithoutLosingTheNextTurn()
    {
        var bar = Bar((0, Strike), (1, Slow), (2, Weaken));
        bar.OnSkillUsed(new SkillUsed(SelfId, Strike, 1, 0, 0), SelfId, 0);
        var macro = Started();
        HuntMonster[] monsters = [new(1, 11, 10)];

        Assert.Equal(new[] {HuntCommand.Skill(Slow, 1) }, Uses(macro.Tick(Input(monsters: monsters, bar: bar, now: 100))));
        Assert.Equal(new[] {HuntCommand.Skill(Weaken, 1) }, Uses(macro.Tick(Input(monsters: monsters, bar: bar, target: 1, now: 200))));
    }

    [Fact]
    public void SkillWithoutMana_IsSkipped()
    {
        var bar = Bar((0, Strike), (1, Slow));
        var macro = Started();

        var update = macro.Tick(Input(monsters: [new(1, 11, 10)], bar: bar, mp: 5));

        Assert.Empty(Uses(update));
        Assert.Contains(HuntCommand.Select(1), update.Commands);
    }

    [Fact]
    public void UnmarkedSkill_IsNeverUsed()
    {
        var bar = new ClientActionBar(TestSkills.Data);
        bar.Apply(new ActionBarState([new ActionBarEntry(0, ActionBarSlotKind.Skill, Strike, false)]));
        bar.SetLearned([Strike]);
        var macro = Started();

        Assert.Empty(Uses(macro.Tick(Input(monsters: [new(1, 11, 10)], bar: bar))));
    }

    [Fact]
    public void WithoutMarks_OnlyPicksTheTarget()
    {
        var macro = Started();

        var update = macro.Tick(Input(monsters: [new(1, 11, 10)], bar: Bar()));

        Assert.Empty(Uses(update));
        Assert.Contains(HuntCommand.Select(1), update.Commands);
    }

    [Fact]
    public void GroundSkill_TargetsTheMonsterTile_OnlyInRange()
    {
        var bar = Bar((0, Area));
        var macro = Started(radius: 10);

        var inRange = macro.Tick(Input(monsters: [new(1, 13, 10)], bar: bar));
        Assert.Equal(new[] {HuntCommand.SkillAt(Area, 13, 10) }, Uses(inRange));

        var far = Started(radius: 10);
        Assert.Empty(Uses(far.Tick(Input(monsters: [new(1, 18, 10)], bar: bar))));
    }

    [Fact]
    public void Buff_IsCastOnSelf_WhenMissingOrEndingInLessThan3Seconds()
    {
        var bar = Bar((0, Might));
        var effects = new ActiveEffectsView();
        var macro = Started();

        Assert.Equal(new[] {HuntCommand.Skill(Might, SelfId) }, Uses(macro.Tick(Input(bar: bar, effects: effects, now: 0))));

        effects.Apply(new EffectApplied(SelfId, Might, 0, false, 4000), SelfId, 0);
        effects.Apply(new EffectApplied(SelfId, Might, 1, false, 4000), SelfId, 0);
        Assert.Empty(Uses(macro.Tick(Input(bar: bar, effects: effects, now: 700))));

        Assert.Equal(new[] {HuntCommand.Skill(Might, SelfId) }, Uses(macro.Tick(Input(bar: bar, effects: effects, now: 1500))));
    }

    [Fact]
    public void HpPotion_BelowTheThreshold_WithCountAndWithoutCooldown()
    {
        var bar = Bar((0, HpPotion));
        var macro = Started();

        Assert.Empty(Uses(macro.Tick(Input(bar: bar, hp: 60, count: _ => 3, now: 0))));
        Assert.Equal(new[] {HuntCommand.Item(HpPotion) }, Uses(macro.Tick(Input(bar: bar, hp: 40, count: _ => 3, now: 100))));

        var empty = Started();
        Assert.Empty(Uses(empty.Tick(Input(bar: bar, hp: 40, count: _ => 0))));

        var cooling = Bar((0, HpPotion));
        cooling.OnItemUsed(new ItemUsed(HpPotion, 10000), 0);
        var waiting = Started();
        Assert.Empty(Uses(waiting.Tick(Input(bar: cooling, hp: 40, count: _ => 3, now: 100))));
    }

    [Fact]
    public void MpPotion_BelowTheManaThreshold()
    {
        var bar = Bar((0, HpPotion), (1, MpPotion));
        var macro = Started();

        Assert.Empty(Uses(macro.Tick(Input(bar: bar, mp: 40, count: _ => 3, now: 0))));
        Assert.Equal(new[] {HuntCommand.Item(MpPotion) }, Uses(macro.Tick(Input(bar: bar, mp: 20, count: _ => 3, now: 100))));
    }

    [Fact]
    public void HpPotion_ComesBeforeTheHealSkill_AndTheHealIsOnSelf()
    {
        var bar = Bar((0, Heal), (1, HpPotion));
        var macro = Started();

        Assert.Equal(new[] {HuntCommand.Item(HpPotion) }, Uses(macro.Tick(Input(bar: bar, hp: 40, count: _ => 3))));

        var noPotion = Started();
        Assert.Equal(new[] {HuntCommand.Skill(Heal, SelfId) }, Uses(noPotion.Tick(Input(bar: bar, hp: 40, count: _ => 0))));

        var healthy = Started();
        Assert.Empty(Uses(healthy.Tick(Input(bar: bar, hp: 90, count: _ => 0))));
    }

    [Fact]
    public void TheSameRequest_IsNotRepeatedBefore600Ms()
    {
        var bar = Bar((0, HpPotion));
        var macro = Started();

        Assert.Single(Uses(macro.Tick(Input(bar: bar, hp: 10, count: _ => 3, now: 0))));
        for (var now = 100; now < HuntMacro.RepeatGuardMs; now += 100)
        {
            Assert.Empty(Uses(macro.Tick(Input(bar: bar, hp: 10, count: _ => 3, now: now))));
        }

        Assert.Single(Uses(macro.Tick(Input(bar: bar, hp: 10, count: _ => 3, now: HuntMacro.RepeatGuardMs))));
    }

    [Fact]
    public void InRangeWithSight_SendsNoneOnce()
    {
        var macro = Started();
        HuntMonster[] monsters = [new(1, 11, 10)];

        Assert.Contains(HuntCommand.Move(Direction.None), macro.Tick(Input(monsters: monsters)).Commands);
        Assert.DoesNotContain(macro.Tick(Input(monsters: monsters, target: 1, now: 100)).Commands, c => c.Kind == HuntCommandKind.Move);
    }

    [Fact]
    public void Path_StaysInsideTheArea_AndNeverStepsOnAnExit()
    {
        var macro = Started(radius: 3, input: Input(x: 5, y: 5, grid: Open(15, 15)));
        ZoneExit[] exits = [new(6, 5, 1, 1, "outra", 0, 0)];

        var update = macro.Tick(Input(x: 5, y: 5, grid: Open(15, 15), exits: exits, monsters: [new(1, 8, 5)]));

        var move = Assert.Single(update.Commands, c => c.Kind == HuntCommandKind.Move);
        Assert.NotEqual(Direction.East, move.Direction);
        Assert.NotEmpty(macro.RemainingPath);
        Assert.All(macro.RemainingPath, t => Assert.True(macro.Area.Contains(t.X, t.Y)));
        Assert.DoesNotContain((6, 5), macro.RemainingPath);
    }

    [Fact]
    public void TargetReachableOnlyThroughOutsideTheArea_IsIgnored()
    {
        // Área 2..8; a parede da coluna 6 só tem passagem na linha 1, fora da área.
        var rows = Enumerable.Range(0, 11)
            .Select(y => y >= 2 ? "......#...." : "...........")
            .ToArray();
        var grid = ZoneGrid.FromRows(rows);
        var macro = Started(radius: 3, input: Input(x: 5, y: 5, grid: grid));
        HuntMonster[] monsters = [new(1, 8, 5)];

        var first = macro.Tick(Input(x: 5, y: 5, grid: grid, monsters: monsters));
        Assert.Contains(HuntCommand.Move(Direction.None), first.Commands);
        Assert.Empty(macro.RemainingPath);

        var second = macro.Tick(Input(x: 5, y: 5, grid: grid, monsters: monsters, target: 1, now: 100));
        Assert.Contains(HuntCommand.Clear(), second.Commands);
    }

    [Fact]
    public void WithoutTarget_WalksBackToTheAnchor_AndStopsThere()
    {
        var macro = Started(radius: 3, input: Input(x: 5, y: 5, grid: Open(15, 15)));

        Assert.Contains(HuntCommand.Move(Direction.West), macro.Tick(Input(x: 7, y: 5, grid: Open(15, 15))).Commands);
        Assert.DoesNotContain(macro.Tick(Input(x: 6, y: 5, grid: Open(15, 15), now: 100)).Commands, c => c.Kind == HuntCommandKind.Move);
        Assert.Contains(HuntCommand.Move(Direction.None), macro.Tick(Input(x: 5, y: 5, grid: Open(15, 15), now: 200)).Commands);
        Assert.Empty(macro.Tick(Input(x: 5, y: 5, grid: Open(15, 15), now: 300)).Commands);
    }

    [Fact]
    public void DecidesAtMostEvery100Ms_AndNothingWhilePaused()
    {
        var macro = Started();
        HuntMonster[] monsters = [new(1, 11, 10)];

        Assert.Equal(new[] { HuntCommand.Move(Direction.None) }, macro.Tick(Input(monsters: monsters, paused: true)).Commands);
        Assert.Empty(macro.Tick(Input(monsters: monsters, paused: true, now: 200)).Commands);
        Assert.True(macro.IsActive);
        Assert.NotEmpty(macro.Tick(Input(monsters: monsters, now: 0)).Commands);
        Assert.Same(HuntUpdate.Nothing, macro.Tick(Input(monsters: monsters, now: 50)));
    }

    [Fact]
    public void Pause_ReleasesTheMovementOnce_AndResumesAfterwards()
    {
        var macro = Started(radius: 3, input: Input(x: 5, y: 5, grid: Open(15, 15)));

        var walking = macro.Tick(Input(x: 7, y: 5, grid: Open(15, 15)));
        Assert.Contains(HuntCommand.Move(Direction.West), walking.Commands);
        Assert.NotEmpty(macro.RemainingPath);

        var paused = macro.Tick(Input(x: 7, y: 5, grid: Open(15, 15), paused: true, now: 100));
        Assert.Equal(new[] { HuntCommand.Move(Direction.None) }, paused.Commands);
        Assert.Null(paused.Stopped);
        Assert.True(macro.IsActive);
        Assert.Empty(macro.RemainingPath);

        Assert.Empty(macro.Tick(Input(x: 7, y: 5, grid: Open(15, 15), paused: true, now: 200)).Commands);
        Assert.Empty(macro.Tick(Input(x: 7, y: 5, grid: Open(15, 15), paused: true, now: 300)).Commands);

        var resumed = macro.Tick(Input(x: 7, y: 5, grid: Open(15, 15), now: 400));
        Assert.Contains(HuntCommand.Move(Direction.West), resumed.Commands);
        Assert.True(macro.IsActive);
    }

    [Fact]
    public void StopsOnDeath_HandingBackTheKeys()
    {
        var macro = Started(radius: 3, input: Input(x: 5, y: 5, grid: Open(15, 15)));
        macro.Tick(Input(x: 7, y: 5, grid: Open(15, 15)));

        var update = macro.OnSelfDied(Direction.None);

        Assert.Equal(HuntStopReason.Died, update.Stopped);
        Assert.Equal(new[] {HuntCommand.Move(Direction.None) }, update.Commands);
        Assert.False(macro.IsActive);
        Assert.Equal(HuntTexts.StoppedDied, HuntTexts.ForStop(HuntStopReason.Died));
    }

    [Fact]
    public void StopsWhenDeadInTheInput()
    {
        var macro = Started();

        Assert.Equal(HuntStopReason.Died, macro.Tick(Input(alive: false)).Stopped);
    }

    [Fact]
    public void StopsOnZoneChange()
    {
        var byEvent = Started();
        Assert.Equal(HuntStopReason.LeftZone, byEvent.OnZoneChanged().Stopped);

        var byInput = Started();
        Assert.Equal(HuntStopReason.LeftZone, byInput.Tick(Input(zone: "outra")).Stopped);
        Assert.False(byInput.IsActive);
    }

    [Fact]
    public void StopsOutsideTheArea()
    {
        var macro = Started(radius: 3);

        var update = macro.Tick(Input(x: 14, y: 10));

        Assert.Equal(HuntStopReason.OutOfArea, update.Stopped);
        Assert.False(macro.IsActive);
    }

    [Fact]
    public void ManualStop_SendsTheKeysDirection_OnlyIfDifferent()
    {
        var macro = Started(radius: 3, input: Input(x: 5, y: 5, grid: Open(15, 15)));
        macro.Tick(Input(x: 7, y: 5, grid: Open(15, 15)));

        var same = macro.Stop(Direction.West);
        Assert.Equal(HuntStopReason.Manual, same.Stopped);
        Assert.Empty(same.Commands);

        var other = Started(radius: 3, input: Input(x: 5, y: 5, grid: Open(15, 15)));
        other.Tick(Input(x: 7, y: 5, grid: Open(15, 15)));
        Assert.Equal(new[] {HuntCommand.Move(Direction.North) }, other.Stop(Direction.North).Commands);
    }

    [Fact]
    public void StopWhileOff_DoesNothing_AndCancelSendsNothing()
    {
        var macro = new HuntMacro();
        Assert.Same(HuntUpdate.Nothing, macro.Stop(Direction.None));
        Assert.Same(HuntUpdate.Nothing, macro.Tick(Input()));

        var active = Started();
        Assert.True(active.Cancel());
        Assert.False(active.IsActive);
        Assert.False(active.Cancel());
    }

    [Fact]
    public void ChangeSettings_WhileActive_KeepsTheRadius_AndTakesTheThresholds()
    {
        var macro = Started(radius: 5);

        macro.ChangeSettings(new HuntSettings(10, 70, 40));

        Assert.Equal(new HuntSettings(5, 70, 40), macro.Settings);
        Assert.Equal(TileBounds.Around(10, 10, 5), macro.Area);
    }
}
