namespace Valdren.Shared.Navigation;

/// <summary>
/// Avisos curtos da caminhada automática. PROVISÓRIOS (ver
/// <c>docs/design/2026-12-04-valores-provisorios-caminhada-automatica.md</c>).
/// </summary>
public static class AutoWalkTexts
{
    /// <summary>Missão sem ponto conhecido no mapa.</summary>
    public const string NoDestination = "Não foi possível achar o objetivo no mapa.";

    /// <summary>A* ou rota entre zonas sem resultado.</summary>
    public const string NoPath = "Não há caminho até lá.";

    /// <summary>Desistência depois dos recálculos sem avanço.</summary>
    public const string Interrupted = "Caminhada interrompida.";

    /// <summary>Chegada sem o NPC à vista ou fora do alcance de conversa.</summary>
    public const string Arrived = "Você chegou ao destino.";

    /// <summary>Início da caminhada: "Caminhando até {destino}."</summary>
    public static string Walking(string? destination) => $"Caminhando até {destination}.";
}
