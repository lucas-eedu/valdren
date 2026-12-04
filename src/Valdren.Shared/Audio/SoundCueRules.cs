using Valdren.Shared.Combat;
using Valdren.Shared.Data;
using Valdren.Shared.Economy;
using Valdren.Shared.Messages;

namespace Valdren.Shared.Audio;

/// <summary>
/// Regras de evento para som (#273): que sons tocam para cada mensagem do
/// servidor, cada dano e cada skill usada. Puras; o cliente só toca o que
/// elas devolvem. PROVISÓRIO: a tabela está em
/// <c>docs/design/2026-12-04-valores-provisorios-som.md</c>.
/// </summary>
public static class SoundCueRules
{
    private static readonly IReadOnlyList<SoundCue> None = [];

    /// <summary>
    /// Os sons de uma mensagem do servidor: missão aceita e concluída, loot e
    /// ouro, negócio da loja, troca concluída, subida de nível, morte de
    /// jogador, passo do próprio jogador e as recusas (<c>erro</c>). Os sons
    /// de dano e de skill vêm de <see cref="ForDamage"/> e <see cref="ForSkillUsed"/>.
    /// </summary>
    /// <param name="message">A mensagem.</param>
    /// <param name="selfId">Id da entidade do próprio jogador; nulo fora do jogo.</param>
    /// <param name="fromSnapshot">
    /// Se a mensagem é estado inicial de uma entidade que entrou na vista (ver
    /// <see cref="SoundSnapshotTracker"/>): o <see cref="EntityDied"/> de um
    /// jogador que já estava morto não toca.
    /// </param>
    public static IReadOnlyList<SoundCue> ForMessage(IServerMessage message, int? selfId, bool fromSnapshot) => message switch
    {
        EntityDied when fromSnapshot => None,
        QuestAccepted => Effect(SoundEvents.QuestAccepted),
        QuestCompleted => Effect(SoundEvents.QuestCompleted),
        ItemLooted looted => Effect(
            string.Equals(looted.ItemId, EconomyRules.GoldItemId, StringComparison.Ordinal) ? SoundEvents.Gold : SoundEvents.Loot),
        ShopDealCompleted => Effect(SoundEvents.ShopDeal),
        TradeClosed { Reason: TradeCloseReason.Completed } => Effect(SoundEvents.TradeCompleted),
        EntityLevelUp levelUp => Effect(SoundEvents.LevelUp, SourceOf(levelUp.EntityId, selfId)),
        EntityDied died => Effect(SoundEvents.PlayerDeath, SourceOf(died.EntityId, selfId)),
        EntityMoved moved when selfId is { } self && moved.EntityId == self => Effect(SoundEvents.Step),
        ItemUseRejected or SkillLearnRejected or SkillRejected or DialogRejected or QuestRejected
            or GatherRejected or EquipmentRejected or ChatRejected or PartyRejected or TradeRejected
            or ShopRejected => [new SoundCue(SoundEvents.Error, SoundChannel.Interface, null)],
        _ => None,
    };

    /// <summary>
    /// Os sons de um dano: o golpe pelo tipo (na posição do atacante, ou sem
    /// posição se é o próprio jogador), <c>acerto-alvo</c> quando o próprio
    /// jogador acerta golpe físico, <c>dano-levado</c> quando ele leva dano e
    /// <c>morte-monstro</c> quando o dano leva um monstro a vida 0.
    /// </summary>
    /// <param name="kind">Tipo do golpe (o do projétil escolhido, ou o básico do atacante).</param>
    /// <param name="attackerId">Quem deu o dano.</param>
    /// <param name="targetId">Quem levou o dano.</param>
    /// <param name="selfId">Id do próprio jogador; nulo fora do jogo.</param>
    /// <param name="targetIsMonster">Se o alvo é monstro.</param>
    /// <param name="targetHpPermille">Vida do alvo depois do dano, em milésimos.</param>
    public static IReadOnlyList<SoundCue> ForDamage(
        ProjectileKind kind, int attackerId, int targetId, int? selfId, bool targetIsMonster, int targetHpPermille)
    {
        var cues = new List<SoundCue>(4)
        {
            new(HitEvent(kind), SoundChannel.Effects, SourceOf(attackerId, selfId)),
        };

        if (selfId is { } self)
        {
            if (attackerId == self && targetId != self && kind != ProjectileKind.Magic)
            {
                cues.Add(new SoundCue(SoundEvents.TargetHit, SoundChannel.Effects, null));
            }

            if (targetId == self && attackerId != self)
            {
                cues.Add(new SoundCue(SoundEvents.DamageTaken, SoundChannel.Effects, null));
            }
        }

        if (targetIsMonster && targetHpPermille <= 0)
        {
            cues.Add(new SoundCue(SoundEvents.MonsterDeath, SoundChannel.Effects, SourceOf(targetId, selfId)));
        }

        return cues;
    }

    /// <summary>
    /// O som de uma skill usada, na posição de quem lançou (sem posição se é
    /// o próprio jogador): <c>cura</c> se a skill tem efeito de cura; senão
    /// <c>magia-lancar</c> se o golpe é magia; senão nada. Skill desconhecida
    /// (nula) não toca.
    /// </summary>
    /// <param name="skill">A skill, dos dados do cliente; nula se desconhecida.</param>
    /// <param name="kind">Tipo do golpe da skill (ver <see cref="ProjectileRules.ForSkill"/>).</param>
    /// <param name="casterId">Quem usou a skill.</param>
    /// <param name="selfId">Id do próprio jogador; nulo fora do jogo.</param>
    public static IReadOnlyList<SoundCue> ForSkillUsed(SkillData? skill, ProjectileKind kind, int casterId, int? selfId)
    {
        if (skill is null)
        {
            return None;
        }

        var source = SourceOf(casterId, selfId);
        if (skill.Effects.Any(e => e.Type == SkillEffectType.Heal))
        {
            return [new SoundCue(SoundEvents.Heal, SoundChannel.Effects, source)];
        }

        return kind == ProjectileKind.Magic
            ? [new SoundCue(SoundEvents.MagicCast, SoundChannel.Effects, source)]
            : None;
    }

    /// <summary>O evento do golpe de cada tipo: corte, impacto, flecha (perfuração) e magia.</summary>
    /// <param name="kind">Tipo do golpe.</param>
    public static string HitEvent(ProjectileKind kind) => kind switch
    {
        ProjectileKind.Slash => SoundEvents.SlashHit,
        ProjectileKind.Pierce => SoundEvents.Arrow,
        ProjectileKind.Magic => SoundEvents.MagicHit,
        _ => SoundEvents.ImpactHit,
    };

    private static IReadOnlyList<SoundCue> Effect(string eventId, int? source = null) =>
        [new SoundCue(eventId, SoundChannel.Effects, source)];

    // Som do próprio jogador não é posicional.
    private static int? SourceOf(int entityId, int? selfId) => entityId == selfId ? null : entityId;
}
