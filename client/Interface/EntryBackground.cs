using System.Collections.Generic;
using Godot;
using Valdren.Shared.Interface;

namespace Valdren.Client.Interface;

/// <summary>Cena de fundo mostrada pelo <see cref="EntryBackground"/>.</summary>
public enum EntryScene
{
    /// <summary>Vila de Tharn à noite (login).</summary>
    Entrance,

    /// <summary>A mesma cena com a praça iluminada (seleção e criação).</summary>
    Selection,
}

/// <summary>
/// Fundo animado das telas de entrada, em tela cheia e sem pegar o mouse. A
/// imagem de 960×540 é desenhada centralizada, com a mesma escala nos dois
/// eixos dada por <see cref="BackdropScale.Compute"/> (cobre a área do jogo e
/// corta o que sobra nas bordas), com filtro nearest. Por cima, dois efeitos
/// leves: brasas que sobem das tochas (um <c>CPUParticles2D</c> por
/// tocha, porque o renderizador <c>gl_compatibility</c> não usa
/// <c>GPUParticles2D</c>) e uma névoa que desliza devagar no terço de baixo
/// (um shader de ruído criado em código, sem arquivo <c>.gdshader</c>).
/// </summary>
public partial class EntryBackground : Control
{
    private const string EntrancePath = "res://assets/interface/fundo-entrada.png";
    private const string SelectionPath = "res://assets/interface/fundo-selecao.png";

    /// <summary>Alfa máximo da névoa, no pé da tela. PROVISÓRIO: leve, sem tirar a leitura do painel.</summary>
    public const float MistAlpha = 0.18f;

    /// <summary>Velocidade da névoa, em pixels da tela por segundo. PROVISÓRIO.</summary>
    public const float MistSpeed = 6f;

    /// <summary>Cor da névoa (cinza azulado da noite). PROVISÓRIO.</summary>
    private static readonly Color MistColor = new("#BFC7D9");

    /// <summary>Partículas por tocha. PROVISÓRIO.</summary>
    public const int EmberAmount = 6;

    /// <summary>Vida de cada brasa, em segundos. PROVISÓRIO.</summary>
    public const double EmberLifetime = 1.6;

    /// <summary>Velocidade de subida das brasas, em pixels por segundo. PROVISÓRIO.</summary>
    public const float EmberSpeedMin = 18f;

    /// <summary>Velocidade de subida das brasas, em pixels por segundo. PROVISÓRIO.</summary>
    public const float EmberSpeedMax = 30f;

    /// <summary>Cor da brasa ao nascer e ao sumir. PROVISÓRIO.</summary>
    private static readonly Color EmberStart = new("#FFB347");

    private static readonly Color EmberEnd = new(1f, 0x6A / 255f, 0f, 0f);

    /// <summary>
    /// Chamas das tochas em <c>fundo-entrada.png</c>, em pixels da imagem de
    /// 960×540 (as duas tochas da praça). A cena da seleção é a mesma, com
    /// as tochas no mesmo lugar. PROVISÓRIO: depende da arte da #140.
    /// </summary>
    public static readonly Vector2[] TorchPoints = [new(368, 172), new(495, 172)];

    // Shader da névoa: ruído de valor por hash, 2 oitavas, deslizando na
    // horizontal; só o terço de baixo recebe névoa, mais densa no pé da tela.
    private const string MistShaderCode = """
        shader_type canvas_item;

        uniform vec2 rect_size = vec2(1152.0, 648.0);
        uniform float max_alpha = 0.18;
        uniform float speed = 6.0;
        uniform vec4 mist_color : source_color = vec4(0.75, 0.78, 0.85, 1.0);

        float hash(vec2 p) {
            return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453);
        }

        float value_noise(vec2 p) {
            vec2 i = floor(p);
            vec2 f = fract(p);
            float a = hash(i);
            float b = hash(i + vec2(1.0, 0.0));
            float c = hash(i + vec2(0.0, 1.0));
            float d = hash(i + vec2(1.0, 1.0));
            vec2 u = f * f * (3.0 - 2.0 * f);
            return mix(mix(a, b, u.x), mix(c, d, u.x), u.y);
        }

        void fragment() {
            vec2 px = UV * rect_size;
            vec2 p = (px + vec2(TIME * speed, 0.0)) / 96.0;
            float n = value_noise(p) * 0.65 + value_noise(p * 2.0 + vec2(17.0, 5.0)) * 0.35;
            float band = smoothstep(2.0 / 3.0, 1.0, UV.y);
            COLOR = vec4(mist_color.rgb, n * band * max_alpha);
        }
        """;

    private readonly List<CpuParticles2D> _embers = new();
    private Texture2D _entrance = null!;
    private Texture2D _selection = null!;
    private Texture2D _current = null!;
    private ShaderMaterial _mistMaterial = null!;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        TextureFilter = TextureFilterEnum.Nearest;

        _entrance = GD.Load<Texture2D>(EntrancePath);
        _selection = GD.Load<Texture2D>(SelectionPath);
        _current = _entrance;

        _mistMaterial = new ShaderMaterial { Shader = new Shader { Code = MistShaderCode } };
        _mistMaterial.SetShaderParameter("max_alpha", MistAlpha);
        _mistMaterial.SetShaderParameter("speed", MistSpeed);
        _mistMaterial.SetShaderParameter("mist_color", MistColor);
        var mist = new ColorRect
        {
            Name = "Mist",
            Color = Colors.White,
            Material = _mistMaterial,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        mist.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(mist);

        foreach (var _ in TorchPoints)
        {
            var embers = CreateEmbers();
            _embers.Add(embers);
            AddChild(embers);
        }

        Relayout();
    }

    /// <summary>Troca a imagem de fundo; as brasas e a névoa continuam.</summary>
    public void SetScene(EntryScene scene)
    {
        var texture = scene == EntryScene.Selection ? _selection : _entrance;
        if (texture == _current)
        {
            return;
        }

        _current = texture;
        Relayout();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationResized && _current is not null)
        {
            Relayout();
        }
    }

    public override void _Draw()
    {
        if (TryGetPlacement(out var offset, out var scale))
        {
            DrawTextureRect(_current, new Rect2(offset, _current.GetSize() * scale), false);
        }
    }

    /// <summary>Redesenha a imagem e reposiciona as brasas e a névoa no tamanho atual.</summary>
    private void Relayout()
    {
        QueueRedraw();
        _mistMaterial?.SetShaderParameter("rect_size", Size);
        var width = (int)Size.X;
        var height = (int)Size.Y;
        if (_current is null || width <= 0 || height <= 0)
        {
            return;
        }

        var textureSize = _current.GetSize();
        for (var i = 0; i < _embers.Count; i++)
        {
            var (x, y) = BackdropScale.MapPoint(
                width, height, (int)textureSize.X, (int)textureSize.Y, TorchPoints[i].X, TorchPoints[i].Y);
            _embers[i].Position = new Vector2(x, y);
        }
    }

    /// <summary>Deslocamento e escala da imagem no controle; <c>false</c> antes de ter tamanho.</summary>
    private bool TryGetPlacement(out Vector2 offset, out float scale)
    {
        offset = Vector2.Zero;
        scale = 1f;
        var width = (int)Size.X;
        var height = (int)Size.Y;
        if (_current is null || width <= 0 || height <= 0)
        {
            return false;
        }

        var textureSize = _current.GetSize();
        scale = BackdropScale.Compute(width, height, (int)textureSize.X, (int)textureSize.Y);
        // Mesma conta das brasas e do boneco (canto 0,0 da imagem), para não sobrar diferença de arredondamento.
        var (x, y) = BackdropScale.MapPoint(width, height, (int)textureSize.X, (int)textureSize.Y, 0f, 0f);
        offset = new Vector2(x, y);
        return true;
    }

    /// <summary>Brasas de uma tocha: quadrados de 1 ou 2 px que sobem e somem.</summary>
    private static CpuParticles2D CreateEmbers()
    {
        var ramp = new Gradient();
        ramp.SetColor(0, EmberStart);
        ramp.SetColor(1, EmberEnd);

        return new CpuParticles2D
        {
            Name = "Embers",
            Amount = EmberAmount,
            Lifetime = EmberLifetime,
            Direction = Vector2.Up,
            Spread = 15f,
            Gravity = Vector2.Zero,
            InitialVelocityMin = EmberSpeedMin,
            InitialVelocityMax = EmberSpeedMax,
            ScaleAmountMin = 1f,
            ScaleAmountMax = 2f,
            ColorRamp = ramp,
            EmissionShape = CpuParticles2D.EmissionShapeEnum.Rectangle,
            EmissionRectExtents = new Vector2(3f, 2f),
        };
    }
}
