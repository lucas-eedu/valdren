using System;
using System.Collections.Generic;
using Godot;
using Valdren.Shared.World;

namespace Valdren.Client;

/// <summary>
/// Iluminação 2D da zona, filha de <c>World</c>. A cada zona, cria o
/// <see cref="CanvasModulate"/> com a cor de <c>luz_ambiente</c> (nenhum nó
/// sem ela: luz de dia) e guarda as luzes juntadas pelo
/// <see cref="ZoneView"/> (<see cref="ZoneLights.Collect"/>). A cada quadro,
/// um conjunto fixo de <see cref="PointLight2D"/> (até
/// <see cref="MaxZoneLights"/>) é reaproveitado para as luzes escolhidas por
/// <see cref="ZoneLights.SelectVisible"/>, com a oscilação de
/// <see cref="ZoneLights.Flicker"/>; em zona escura
/// (<see cref="ZoneLights.IsDark"/>), mais uma luz fraca acompanha o próprio
/// boneco. A textura da luz é um degradê radial gerado em código, sem arquivo
/// de arte. As telas, o HUD, as janelas e o minimapa ficam em
/// <see cref="CanvasLayer"/> e não escurecem. Valores provisórios em
/// <c>docs/design/2026-12-03-valores-provisorios-iluminacao.md</c>.
/// </summary>
public partial class ZoneLighting : Node2D
{
    /// <summary>
    /// Limite de luzes de zona acesas ao mesmo tempo, fora a do jogador.
    /// PROVISÓRIO: 30, a meta de desempenho da issue; mantém o total baixo
    /// para o renderizador de compatibilidade.
    /// </summary>
    public const int MaxZoneLights = 30;

    /// <summary>Energia de cada luz de zona antes da oscilação. PROVISÓRIO: 1,0 (neutro do Godot).</summary>
    public const float LightEnergy = 1f;

    /// <summary>Raio da luz do jogador em zona escura, em tiles. PROVISÓRIO: 3.</summary>
    public const int PlayerLightRadiusTiles = 3;

    /// <summary>Energia da luz do jogador, sem oscilação. PROVISÓRIO: 0,6.</summary>
    public const float PlayerLightEnergy = 0.6f;

    /// <summary>Lado da textura radial da luz, em pixels. PROVISÓRIO: 256.</summary>
    public const int TextureSize = 256;

    /// <summary>Cor da luz do jogador: <c>#FFF0D2</c>, branco quente. PROVISÓRIO.</summary>
    public static readonly Color PlayerLightColor = Color.FromHtml("#FFF0D2");

    private readonly List<PointLight2D> _pool = new();
    private IReadOnlyList<ZoneLight> _lights = Array.Empty<ZoneLight>();
    private CanvasModulate? _ambientNode;
    private PointLight2D _playerLight = null!;
    private GradientTexture2D _texture = null!;
    private double _seconds;

    /// <summary>Luz ambiente da zona atual; <c>null</c> sem zona ou sem <c>luz_ambiente</c>.</summary>
    public ZoneColor? Ambient { get; private set; }

    /// <summary>
    /// Multiplicador dos textos do mundo (nomes, marcadores, números de dano e
    /// mira) que desfaz o escurecimento do <see cref="CanvasModulate"/>
    /// (<see cref="ZoneLights.ReadabilityCompensation"/>); branco sem luz ambiente.
    /// </summary>
    public Color TextCompensation { get; private set; } = Colors.White;

    public override void _Ready()
    {
        _texture = CreateTexture();
        for (var i = 0; i < MaxZoneLights; i++)
        {
            var light = CreateLight($"Light{i}");
            _pool.Add(light);
            AddChild(light);
        }

        _playerLight = CreateLight("PlayerLight");
        _playerLight.Color = PlayerLightColor;
        _playerLight.Energy = PlayerLightEnergy;
        _playerLight.TextureScale = ScaleFor(PlayerLightRadiusTiles);
        AddChild(_playerLight);
    }

    /// <summary>Troca a iluminação pela da zona recém-montada.</summary>
    /// <param name="ambient">Luz ambiente (<see cref="ZoneView.AmbientLight"/>).</param>
    /// <param name="lights">Luzes da zona (<see cref="ZoneView.Lights"/>).</param>
    public void SetZone(ZoneColor? ambient, IReadOnlyList<ZoneLight> lights)
    {
        ClearZone();
        Ambient = ambient;
        _lights = lights;

        if (ambient is { } color)
        {
            _ambientNode = new CanvasModulate { Name = "Ambient", Color = ToColor(color) };
            AddChild(_ambientNode);
            var (r, g, b) = ZoneLights.ReadabilityCompensation(color);
            TextCompensation = new Color(r, g, b, 1f);
        }
    }

    /// <summary>Tira a luz ambiente e apaga todas as luzes (troca de zona ou volta à tela inicial).</summary>
    public void ClearZone()
    {
        if (_ambientNode is not null)
        {
            // Sai da árvore já, para não escurecer o quadro seguinte.
            RemoveChild(_ambientNode);
            _ambientNode.Free();
            _ambientNode = null;
        }

        Ambient = null;
        TextCompensation = Colors.White;
        _lights = Array.Empty<ZoneLight>();
        foreach (var light in _pool)
        {
            Disable(light);
        }

        if (_playerLight is not null)
        {
            Disable(_playerLight);
        }
    }

    /// <summary>
    /// Acende as luzes que entram na câmera, com a oscilação, e põe a luz do
    /// jogador sobre o boneco em zona escura.
    /// </summary>
    /// <param name="view">Retângulo visível da câmera, em pixels de mundo.</param>
    /// <param name="player">Posição do próprio boneco; <c>null</c> sem boneco.</param>
    /// <param name="delta">Tempo do quadro, em segundos.</param>
    public void UpdateFrame(Rect2 view, Vector2? player, double delta)
    {
        _seconds += delta;

        var visible = ZoneLights.SelectVisible(
            _lights, view.Position.X, view.Position.Y, view.End.X, view.End.Y, MaxZoneLights);
        for (var i = 0; i < _pool.Count; i++)
        {
            var node = _pool[i];
            if (i >= visible.Count)
            {
                Disable(node);
                continue;
            }

            var light = visible[i];
            node.Position = new Vector2(light.X, light.Y);
            node.Color = ToColor(light.Color);
            node.Energy = LightEnergy * (float)ZoneLights.Flicker(_seconds, light.X, light.Y);
            node.TextureScale = ScaleFor(light.RadiusTiles) * (float)ZoneLights.FlickerScale(_seconds, light.X, light.Y);
            node.Enabled = true;
            node.Visible = true;
        }

        if (player is { } position && ZoneLights.IsDark(Ambient))
        {
            _playerLight.Position = position;
            _playerLight.Enabled = true;
            _playerLight.Visible = true;
        }
        else
        {
            Disable(_playerLight);
        }
    }

    /// <summary>Escala da textura para o raio em tiles: raio × 32 px dividido pela metade do lado da textura.</summary>
    private static float ScaleFor(int radiusTiles) => radiusTiles * ZoneView.TileSize / (TextureSize / 2f);

    private static Color ToColor(ZoneColor color) => new(color.R / 255f, color.G / 255f, color.B / 255f, 1f);

    private static void Disable(PointLight2D light)
    {
        light.Enabled = false;
        light.Visible = false;
    }

    private PointLight2D CreateLight(string name)
    {
        var light = new PointLight2D
        {
            Name = name,
            Texture = _texture,
            Energy = LightEnergy,
            Enabled = false,
            Visible = false,
        };
        return light;
    }

    /// <summary>Degradê radial: branco no centro, transparente na borda do círculo inscrito.</summary>
    private static GradientTexture2D CreateTexture()
    {
        var gradient = new Gradient
        {
            Offsets = new[] { 0f, 1f },
            Colors = new[] { new Color(1f, 1f, 1f, 1f), new Color(1f, 1f, 1f, 0f) },
        };

        return new GradientTexture2D
        {
            Gradient = gradient,
            Width = TextureSize,
            Height = TextureSize,
            Fill = GradientTexture2D.FillEnum.Radial,
            FillFrom = new Vector2(0.5f, 0.5f),
            FillTo = new Vector2(1f, 0.5f),
        };
    }
}
