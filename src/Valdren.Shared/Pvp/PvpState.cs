namespace Valdren.Shared.Pvp;

/// <summary>
/// Estado de PvP de um personagem (ver <c>docs/tecnico/pvp.md</c>): o karma,
/// gravado no banco, e o prazo da marcação, só em memória. Uma instância só,
/// compartilhada entre o personagem em jogo e a entidade da zona (como o
/// inventário), para os dois verem o mesmo valor; vai junto na troca de zona
/// e no renascimento. No servidor, uso exclusivo da thread do ciclo.
/// </summary>
public sealed class PvpState
{
    private int _karma;

    /// <summary>Cria o estado com o karma salvo e sem marcação.</summary>
    /// <param name="karma">Karma salvo; fica entre 0 e <see cref="PvpRules.MaxKarma"/>.</param>
    public PvpState(int karma = 0)
    {
        Karma = karma;
    }

    /// <summary>Karma, de 0 até <see cref="PvpRules.MaxKarma"/>; o valor fora disso é cortado.</summary>
    public int Karma
    {
        get => _karma;
        set => _karma = Math.Clamp(value, 0, PvpRules.MaxKarma);
    }

    /// <summary>
    /// Instante (relógio do ciclo) em que a marcação vence; <c>null</c> sem
    /// marcação. A marcação vale enquanto agora é menor que ele.
    /// </summary>
    public TimeSpan? FlaggedUntil { get; set; }

    /// <summary>Status no instante dado (ver <see cref="PvpRules.StatusOf"/>).</summary>
    /// <param name="now">Agora, no relógio do ciclo.</param>
    public PvpStatus StatusAt(TimeSpan now) => PvpRules.StatusOf(Karma, FlaggedUntil, now);
}
