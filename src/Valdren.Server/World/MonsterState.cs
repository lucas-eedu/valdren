namespace Valdren.Server.World;

/// <summary>Estado da IA de um monstro de ponto (ver <c>docs/tecnico/monstros.md</c>).</summary>
public enum MonsterState
{
    /// <summary>Vagar: passos curtos e aleatórios perto do ponto; o agressivo percebe jogadores.</summary>
    Wander,

    /// <summary>
    /// Perseguir: anda até o alvo e, com o alvo no alcance e à vista, para e
    /// ataca (o ataque acontece dentro deste estado).
    /// </summary>
    Chase,

    /// <summary>Fugir de quem o atacou (só o passivo); nunca ataca.</summary>
    Flee,

    /// <summary>Voltar ao ponto: ignora ataques e não reage; ao chegar, vida cheia.</summary>
    Return,

    /// <summary>Morto: fora da zona, esperando o reaparecimento.</summary>
    Dead,
}
