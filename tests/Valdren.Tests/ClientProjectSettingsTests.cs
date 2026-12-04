namespace Valdren.Tests;

/// <summary>
/// Confere em <c>client/project.godot</c> as chaves da decisão de 2026-12-03
/// (#220): base 960×540, tela cheia ao abrir, escala inteira e aspecto
/// <c>expand</c>. Protege a decisão contra o editor reordenar ou apagar chaves.
/// </summary>
public class ClientProjectSettingsTests
{
    private static string[] DisplayLines()
    {
        var lines = File.ReadAllLines(Path.Combine(RepoPaths.Root, "client", "project.godot"));
        var result = new List<string>();
        var inDisplay = false;
        foreach (var raw in lines)
        {
            var line = raw.Trim();
            if (line.StartsWith('[') && line.EndsWith(']'))
            {
                inDisplay = line == "[display]";
                continue;
            }

            if (inDisplay && line.Length > 0 && !line.StartsWith(';'))
            {
                result.Add(line);
            }
        }

        return result.ToArray();
    }

    [Theory]
    [InlineData("window/size/viewport_width=960")]
    [InlineData("window/size/viewport_height=540")]
    [InlineData("window/size/mode=3")]
    [InlineData("window/stretch/mode=\"viewport\"")]
    [InlineData("window/stretch/aspect=\"expand\"")]
    [InlineData("window/stretch/scale_mode=\"integer\"")]
    public void DisplaySection_HasTheDecidedKey(string expected)
    {
        Assert.Contains(expected, DisplayLines());
    }
}
