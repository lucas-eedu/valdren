namespace Valdren.Launcher.Core.Update;

/// <summary>Fase da atualização do cliente.</summary>
public enum UpdatePhase
{
    /// <summary>Baixando o manifesto e comparando com a pasta do jogo.</summary>
    Checking,

    /// <summary>Baixando os arquivos que mudaram.</summary>
    Downloading,

    /// <summary>Conferindo e trocando os arquivos.</summary>
    Applying,
}

/// <summary>Progresso da atualização do cliente.</summary>
/// <param name="Phase">Fase atual.</param>
/// <param name="BytesDone">Bytes já baixados.</param>
/// <param name="BytesTotal">Total de bytes a baixar.</param>
/// <param name="CurrentFile">Arquivo em download; nulo fora da fase de download.</param>
/// <param name="FileIndex">Posição do arquivo atual, a partir de 1.</param>
/// <param name="FileCount">Quantidade de arquivos a baixar.</param>
public sealed record UpdateProgress(
    UpdatePhase Phase,
    long BytesDone,
    long BytesTotal,
    string? CurrentFile,
    int FileIndex,
    int FileCount)
{
    /// <summary>Fração concluída, de 0 a 1.</summary>
    public double Fraction => BytesTotal <= 0 ? (Phase == UpdatePhase.Applying ? 1 : 0) : Math.Clamp((double)BytesDone / BytesTotal, 0, 1);

    /// <summary>Texto de status da fase.</summary>
    public string Text => Phase switch
    {
        UpdatePhase.Checking => UpdateTexts.Checking,
        UpdatePhase.Downloading => UpdateTexts.Downloading(CurrentFile ?? string.Empty, FileIndex, FileCount),
        _ => UpdateTexts.Applying,
    };
}

/// <summary>Textos de status da atualização (provisórios, ver <c>docs/design/2026-12-03-valores-provisorios-launcher.md</c>).</summary>
public static class UpdateTexts
{
    /// <summary>Baixando e comparando o manifesto.</summary>
    public const string Checking = "Verificando atualizações…";

    /// <summary>Conferindo e trocando os arquivos.</summary>
    public const string Applying = "Conferindo arquivos…";

    /// <summary>Atualização concluída ou cliente já em dia.</summary>
    public const string Updated = "Jogo atualizado";

    /// <summary>Atualização falhou; o cliente anterior foi mantido.</summary>
    public const string Failed = "Atualização falhou; jogando a versão instalada";

    /// <summary>O launcher está baixando a própria atualização.</summary>
    public const string UpdatingLauncher = "Atualizando o launcher…";

    /// <summary>Texto do download de um arquivo.</summary>
    public static string Downloading(string file, int index, int count) => $"Baixando {file} ({index} de {count})";
}
