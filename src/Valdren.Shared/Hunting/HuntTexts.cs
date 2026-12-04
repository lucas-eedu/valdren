namespace Valdren.Shared.Hunting;

/// <summary>
/// Textos do macro de caça e do painel. PROVISÓRIOS: ver
/// <c>docs/design/2026-12-04-valores-provisorios-macro-de-caca.md</c>.
/// </summary>
public static class HuntTexts
{
    /// <summary>Macro desligado (pela mão do jogador).</summary>
    public const string Stopped = "Caça automática desligada.";

    /// <summary>Recusa: zona segura.</summary>
    public const string SafeZone = "Não é possível caçar em zona segura.";

    /// <summary>Recusa: jogador morto.</summary>
    public const string Dead = "Você não pode caçar enquanto está morto.";

    /// <summary>Recusa: zona ainda não carregada.</summary>
    public const string NotReady = "Não é possível caçar agora.";

    /// <summary>Parou ao morrer.</summary>
    public const string StoppedDied = "Caça automática parada: você morreu.";

    /// <summary>Parou ao trocar de zona.</summary>
    public const string StoppedLeftZone = "Caça automática parada: você saiu da zona.";

    /// <summary>Parou fora da área.</summary>
    public const string StoppedOutOfArea = "Caça automática parada: você saiu da área de caça.";

    /// <summary>Título do painel.</summary>
    public const string PanelTitle = "Caça automática";

    /// <summary>Rótulo do raio.</summary>
    public const string RadiusLabel = "Raio (tiles)";

    /// <summary>Rótulo do limiar de vida.</summary>
    public const string HpThresholdLabel = "Usar poção de vida abaixo de";

    /// <summary>Rótulo do limiar de mana.</summary>
    public const string MpThresholdLabel = "Usar poção de mana abaixo de";

    /// <summary>Botão de ligar.</summary>
    public const string StartButton = "Ligar";

    /// <summary>Botão de desligar.</summary>
    public const string StopButton = "Desligar";

    /// <summary>Dica do painel.</summary>
    public const string PanelHint = "Marque na barra, com o clique direito, as skills e os itens de uso automático.";

    /// <summary>Macro ligado, com o raio.</summary>
    public static string Started(int radiusTiles) => $"Caça automática ligada (raio de {radiusTiles} tiles).";

    /// <summary>Texto da recusa ao ligar; <c>null</c> quando ligou.</summary>
    public static string? ForStart(HuntStartResult result) => result switch
    {
        HuntStartResult.Dead => Dead,
        HuntStartResult.SafeZone => SafeZone,
        HuntStartResult.NotReady => NotReady,
        _ => null,
    };

    /// <summary>Texto da parada pelo motivo.</summary>
    public static string ForStop(HuntStopReason reason) => reason switch
    {
        HuntStopReason.Died => StoppedDied,
        HuntStopReason.LeftZone => StoppedLeftZone,
        HuntStopReason.OutOfArea => StoppedOutOfArea,
        _ => Stopped,
    };
}
