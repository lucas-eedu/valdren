namespace Valdren.Tests;

/// <summary>
/// Caminhos dentro do repositório, para os testes que conferem arquivos que
/// não são copiados para a saída (por exemplo os PNG de
/// <c>client/assets/provisorio/lpc/</c>).
/// </summary>
public static class RepoPaths
{
    private static readonly Lazy<string> RootPath = new(FindRoot);

    /// <summary>Raiz do repositório: a primeira pasta acima da saída dos testes que tem <c>Valdren.sln</c>.</summary>
    public static string Root => RootPath.Value;

    /// <summary>Pasta dos sprites LPC provisórios.</summary>
    public static string LpcDir => Path.Combine(Root, "client", "assets", "provisorio", "lpc");

    /// <summary>Pasta das folhas provisórias das criaturas (monstros que não são bonecos LPC).</summary>
    public static string CreaturesDir => Path.Combine(Root, "client", "assets", "provisorio", "criaturas");

    /// <summary>Pasta dos ícones provisórios das telas de itens.</summary>
    public static string IconsDir => Path.Combine(Root, "client", "assets", "provisorio", "icones");

    /// <summary>Pasta dos sons (efeitos, músicas e ambientes) com o <c>CREDITS.csv</c>.</summary>
    public static string AudioDir => Path.Combine(Root, "client", "assets", "audio");

    private static string FindRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Valdren.sln")))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException($"Valdren.sln não encontrado acima de '{AppContext.BaseDirectory}'.");
    }
}
