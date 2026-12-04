using Valdren.Server;

namespace Valdren.Tests;

/// <summary>
/// A carga dos dados ao subir o servidor (<see cref="GameDataSetup"/>), como o
/// <c>Program.cs</c> faz antes das migrações: com erro, devolve falha (o
/// servidor sai com código 5) e escreve todos os erros.
/// </summary>
public class ServerGameDataLoadingTests
{
    private static string CasesDir(string name) => Path.Combine(AppContext.BaseDirectory, "GameData", name);

    [Fact]
    public void TryLoad_RealData_SucceedsWithoutWritingErrors()
    {
        var log = new StringWriter();

        Assert.True(GameDataSetup.TryLoad(TestGameData.DataDir, log, out var data));

        Assert.Equal(4, data.Classes.Count);
        Assert.Equal(10, data.Monsters.Count);
        Assert.Equal(30, data.Levels.Count);
        Assert.Equal(16, data.Skills.Count);
        Assert.Equal(100, data.Items.Count);
        Assert.Equal(20, data.Dialogs.Count);
        Assert.Equal(9, data.Npcs.Count);
        Assert.Equal(19, data.Quests.Count);
        Assert.Equal(string.Empty, log.ToString());
    }

    [Fact]
    public void TryLoad_InvalidData_FailsAndWritesEveryError()
    {
        var log = new StringWriter();
        var dir = CasesDir("varios-erros");

        Assert.False(GameDataSetup.TryLoad(dir, log, out var data));

        Assert.Null(data);
        var lines = log.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal($"Os dados do jogo em '{dir}' têm 11 erro(s):", lines[0]);
        Assert.Equal(12, lines.Length);
        Assert.Contains("  - classes.json: provisorio: campo obrigatório ausente", lines);
        Assert.Contains("  - monsters.json: saqueador: behavior: valor 'bravo' não é passivo, defensivo nem agressivo", lines);
        Assert.Contains("  - monsters.json: coelho-de-chifre: maxLevel: esperado número inteiro, veio 1.5", lines);
    }

    [Fact]
    public void TryLoad_MissingDirectory_FailsWithMissingFiles()
    {
        var log = new StringWriter();

        Assert.False(GameDataSetup.TryLoad(CasesDir("nao-existe"), log, out _));

        Assert.Contains("classes.json: arquivo ausente", log.ToString());
        Assert.Contains("monsters.json: arquivo ausente", log.ToString());
        Assert.Contains("levels.json: arquivo ausente", log.ToString());
        Assert.Contains("skills.json: arquivo ausente", log.ToString());
        Assert.Contains("items.json: arquivo ausente", log.ToString());
        Assert.Contains("dialogs.json: arquivo ausente", log.ToString());
        Assert.Contains("npcs.json: arquivo ausente", log.ToString());
        Assert.Contains("quests.json: arquivo ausente", log.ToString());
    }
}
