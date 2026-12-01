using Godot;
using Valdren.Shared;

namespace Valdren.Client;

/// <summary>
/// Cena principal do cliente. Por enquanto só mostra a versão do protocolo,
/// lida da biblioteca compartilhada com o servidor.
/// </summary>
public partial class Main : Control
{
    public override void _Ready()
    {
        var label = GetNode<Label>("VersionLabel");
        label.Text = $"Versão do protocolo: {Protocol.Version}";
    }
}
