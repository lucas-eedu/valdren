namespace Valdren.Launcher.Core;

/// <summary>Gravação de arquivo sem deixar um arquivo pela metade se o processo cair.</summary>
internal static class AtomicFile
{
    /// <summary>Grava num arquivo temporário ao lado e troca pelo destino.</summary>
    public static void WriteAllText(string path, string contents)
    {
        var temporary = path + ".tmp";
        File.WriteAllText(temporary, contents);
        File.Move(temporary, path, overwrite: true);
    }
}
