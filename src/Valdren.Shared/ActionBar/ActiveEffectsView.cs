using Valdren.Shared.Messages;

namespace Valdren.Shared.ActionBar;

/// <summary>Um buff ou debuff ativo na própria entidade, como o cliente vê.</summary>
/// <param name="SkillId">Skill que aplicou o efeito.</param>
/// <param name="EffectIndex">Posição do efeito na lista <c>effects</c> da skill.</param>
/// <param name="IsDebuff">Se é debuff.</param>
/// <param name="EndsAtMs">Fim, no relógio do cliente.</param>
/// <param name="TotalMs">Duração recebida no último <see cref="EffectApplied"/>.</param>
public readonly record struct ActiveEffect(string SkillId, int EffectIndex, bool IsDebuff, long EndsAtMs, long TotalMs)
{
    /// <summary>Tempo restante, em milissegundos (nunca negativo).</summary>
    public long RemainingMs(long nowMs) => Math.Max(0, EndsAtMs - nowMs);
}

/// <summary>
/// Buffs e debuffs da própria entidade para a fileira acima da barra,
/// montados com os <see cref="EffectApplied"/> e <see cref="EffectRemoved"/>
/// dela (os de outras entidades são ignorados). O fim é calculado pelo
/// relógio do cliente; a lista fica em ordem de chegada (renovar mantém o
/// lugar). Limpa na troca de zona e na volta ao login.
/// </summary>
public sealed class ActiveEffectsView
{
    private readonly List<ActiveEffect> _effects = [];

    /// <summary>Quantidade de efeitos guardados (inclusive os vencidos ainda não removidos).</summary>
    public int Count => _effects.Count;

    /// <summary>Registra um efeito aplicado ou renovado na própria entidade.</summary>
    /// <param name="applied">A mensagem.</param>
    /// <param name="ownEntityId">Id da entidade do próprio jogador.</param>
    /// <param name="nowMs">Agora, no relógio do cliente.</param>
    /// <returns><c>true</c> se a lista mudou.</returns>
    public bool Apply(EffectApplied applied, int ownEntityId, long nowMs)
    {
        ArgumentNullException.ThrowIfNull(applied);
        if (applied.EntityId != ownEntityId || applied.SkillId is null)
        {
            return false;
        }

        var duration = Math.Max(0, applied.RemainingMs);
        var effect = new ActiveEffect(applied.SkillId, applied.EffectIndex, applied.IsDebuff, nowMs + duration, duration);
        var index = IndexOf(applied.SkillId, applied.EffectIndex);
        if (index >= 0)
        {
            _effects[index] = effect;
        }
        else
        {
            _effects.Add(effect);
        }

        return true;
    }

    /// <summary>Tira um efeito da própria entidade.</summary>
    /// <param name="removed">A mensagem.</param>
    /// <param name="ownEntityId">Id da entidade do próprio jogador.</param>
    /// <returns><c>true</c> se a lista mudou.</returns>
    public bool Apply(EffectRemoved removed, int ownEntityId)
    {
        ArgumentNullException.ThrowIfNull(removed);
        if (removed.EntityId != ownEntityId)
        {
            return false;
        }

        var index = IndexOf(removed.SkillId, removed.EffectIndex);
        if (index < 0)
        {
            return false;
        }

        _effects.RemoveAt(index);
        return true;
    }

    /// <summary>Esvazia a lista (troca de zona, volta ao login).</summary>
    public void Clear() => _effects.Clear();

    /// <summary>Efeitos que ainda não venceram, em ordem de chegada.</summary>
    /// <param name="nowMs">Agora, no relógio do cliente.</param>
    public IReadOnlyList<ActiveEffect> Active(long nowMs) => _effects.Where(e => e.EndsAtMs > nowMs).ToArray();

    private int IndexOf(string? skillId, int effectIndex) =>
        _effects.FindIndex(e => e.EffectIndex == effectIndex && string.Equals(e.SkillId, skillId, StringComparison.Ordinal));
}
