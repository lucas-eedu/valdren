using Godot;
using Valdren.Shared.Appearance;

namespace Valdren.Client;

/// <summary>
/// Criatura desenhada com folha própria (coelho, javali, lobo e golem; ver
/// <see cref="CreatureSheets"/>): um <see cref="Sprite2D"/> com o recorte do
/// quadro atual. O quadro, o espelho e a posição dos pés vêm do
/// <see cref="CreatureAnimator"/>; aqui só se desenha. Os pés ficam na origem
/// do nó (o centro do tile), então a criatura maior que um tile cresce para
/// cima. Mesma API do <see cref="LayeredCharacter"/> para o avatar: direção,
/// andar, ataque, morte e o piscar do dano. A cor de modulação vem da
/// aparência; com <c>grayscale</c>, um shader troca a cor pela luminância
/// antes da modulação. O nó não guarda decisão de jogo.
/// </summary>
public partial class CreatureSprite : Node2D
{
    /// <summary>
    /// Shader da dessaturação: a cor da textura vira a luminância
    /// (pesos 0,299; 0,587; 0,114) e só depois recebe a modulação do nó
    /// (a cor da aparência e o piscar). PROVISÓRIO (ver
    /// <c>docs/design/2026-12-04-valores-provisorios-sprites-dos-monstros.md</c>).
    /// </summary>
    private const string GrayscaleShaderCode = """
        shader_type canvas_item;

        varying vec4 modulate_color;

        void vertex() {
            modulate_color = COLOR;
        }

        void fragment() {
            vec4 tex = texture(TEXTURE, UV);
            float luminance = dot(tex.rgb, vec3(0.299, 0.587, 0.114));
            COLOR = vec4(vec3(luminance), tex.a) * modulate_color;
        }
        """;

    private static Shader? _grayscaleShader;

    private readonly Sprite2D _sprite = new()
    {
        Name = "Sprite",
        RegionEnabled = true,
        Centered = false,
        Visible = false,
    };

    private CreatureSheet? _sheet;
    private CreatureAnimation _animation = CreatureAnimation.Idle;
    private double _elapsedMs;
    private bool _moving;
    private double _flashRemaining;

    /// <summary>Direção desenhada.</summary>
    public SpriteFacing Facing { get; private set; } = SpriteFacing.Down;

    /// <summary>Se está no meio do ataque.</summary>
    public bool IsAttacking => _animation == CreatureAnimation.Attack;

    /// <summary>Altura do alto do desenho acima dos pés, em pixels (0 sem folha).</summary>
    public int TopAboveFeet => _sheet?.TopAboveFeet ?? 0;

    /// <summary>Se a folha tem textura no quadro atual (sem ela, quem usa a criatura cai no círculo).</summary>
    public bool HasArt =>
        _sheet is not null
        && CreatureAnimator.FrameFor(_sheet, _animation, Facing, _elapsedMs) is { } frame
        && LpcTextures.GetCreature(frame.Path) is not null;

    public override void _Ready()
    {
        if (_sprite.GetParent() is null)
        {
            AddChild(_sprite);
        }
    }

    /// <summary>
    /// Troca a folha e a cor: <paramref name="modulate"/> é uma cor
    /// <c>#RRGGBB</c> (ou <c>null</c>, sem cor) e <paramref name="grayscale"/>
    /// desenha em tons de cinza antes dela.
    /// </summary>
    public void SetSheet(CreatureSheet sheet, string? modulate, bool grayscale)
    {
        _sheet = sheet;
        if (_sprite.GetParent() is null)
        {
            AddChild(_sprite);
        }

        _sprite.Modulate = modulate is { } color ? Color.FromHtml(color) : Colors.White;
        if (grayscale)
        {
            _grayscaleShader ??= new Shader { Code = GrayscaleShaderCode };
            _sprite.Material = new ShaderMaterial { Shader = _grayscaleShader };
        }
        else
        {
            _sprite.Material = null;
        }

        _animation = _moving ? CreatureAnimation.Walk : CreatureAnimation.Idle;
        _elapsedMs = 0;
        Refresh();
    }

    /// <summary>Troca a direção desenhada.</summary>
    public void SetFacing(SpriteFacing facing)
    {
        if (Facing == facing)
        {
            return;
        }

        Facing = facing;
        Refresh();
    }

    /// <summary>Diz se a criatura está andando; fora do ataque e da morte, troca entre parado e andar.</summary>
    public void SetMoving(bool moving)
    {
        _moving = moving;
        if (_animation is CreatureAnimation.Idle or CreatureAnimation.Walk)
        {
            var next = moving ? CreatureAnimation.Walk : CreatureAnimation.Idle;
            if (next != _animation)
            {
                _animation = next;
                _elapsedMs = 0;
                Refresh();
            }
        }
    }

    /// <summary>Começa o ataque do começo. Depois da morte, nada troca a animação.</summary>
    public void PlayAttack()
    {
        if (_animation == CreatureAnimation.Die)
        {
            return;
        }

        _animation = CreatureAnimation.Attack;
        _elapsedMs = 0;
        Refresh();
    }

    /// <summary>A morte, parada no último quadro; sem ela na folha (coelho), mantém o quadro atual.</summary>
    public void PlayDeath()
    {
        if (_sheet is null || !_sheet.Has(CreatureAnimation.Die))
        {
            return;
        }

        _animation = CreatureAnimation.Die;
        _elapsedMs = 0;
        Refresh();
    }

    /// <summary>Clareia a criatura por um instante, ao levar dano (a mesma modulação do boneco).</summary>
    public void Flash()
    {
        _flashRemaining = LayeredCharacter.FlashSeconds;
        Modulate = LayeredCharacter.FlashModulate;
    }

    public override void _Process(double delta)
    {
        _elapsedMs += delta * 1000.0;
        if (_sheet is not null && CreatureAnimator.IsFinished(_animation, _elapsedMs, _sheet))
        {
            _animation = _moving ? CreatureAnimation.Walk : CreatureAnimation.Idle;
            _elapsedMs = 0;
        }

        if (_flashRemaining > 0)
        {
            _flashRemaining -= delta;
            if (_flashRemaining <= 0)
            {
                Modulate = Colors.White;
            }
        }

        Refresh();
    }

    /// <summary>Atualiza o quadro; sem faixa ou sem textura, o sprite fica oculto.</summary>
    private void Refresh()
    {
        if (_sheet is null
            || CreatureAnimator.FrameFor(_sheet, _animation, Facing, _elapsedMs) is not { } frame
            || LpcTextures.GetCreature(frame.Path) is not { } texture)
        {
            _sprite.Visible = false;
            return;
        }

        _sprite.Texture = texture;
        _sprite.RegionRect = new Rect2(frame.SourceX, frame.SourceY, frame.Width, frame.Height);
        _sprite.FlipH = frame.FlipH;
        _sprite.Position = new Vector2(frame.OffsetX, frame.OffsetY);
        _sprite.Visible = true;
    }
}
