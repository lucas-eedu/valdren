namespace Valdren.Launcher.Core.Update;

/// <summary>Como terminou a atualização do cliente.</summary>
public enum UpdateOutcome
{
    /// <summary>Arquivos baixados e trocados.</summary>
    Updated,

    /// <summary>O cliente já estava igual ao manifesto; nada foi baixado.</summary>
    UpToDate,

    /// <summary>Atualização desligada (URL vazia ou que não é <c>https://</c>).</summary>
    Disabled,

    /// <summary>Falhou; o cliente anterior foi mantido.</summary>
    Failed,
}

/// <summary>Resultado da atualização do cliente.</summary>
/// <param name="Outcome">Como terminou.</param>
/// <param name="Reason">Motivo da falha; nulo nos outros casos.</param>
/// <param name="FilesDownloaded">Arquivos baixados e instalados.</param>
/// <param name="FilesDeleted">Arquivos antigos apagados.</param>
public sealed record UpdateResult(UpdateOutcome Outcome, string? Reason, int FilesDownloaded, int FilesDeleted)
{
    /// <summary>Atualização desligada.</summary>
    public static UpdateResult Disabled { get; } = new(UpdateOutcome.Disabled, null, 0, 0);

    /// <summary>Cliente já em dia.</summary>
    public static UpdateResult UpToDate { get; } = new(UpdateOutcome.UpToDate, null, 0, 0);

    /// <summary>Atualização concluída.</summary>
    public static UpdateResult Updated(int downloaded, int deleted) => new(UpdateOutcome.Updated, null, downloaded, deleted);

    /// <summary>Atualização falhou e o cliente anterior foi mantido.</summary>
    public static UpdateResult Failed(string reason) => new(UpdateOutcome.Failed, reason, 0, 0);

    /// <summary>O cliente que já estava instalado continua como estava.</summary>
    public bool PreviousClientKept => Outcome == UpdateOutcome.Failed;
}
