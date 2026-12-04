using Godot;
using Valdren.Shared.Combat;

namespace Valdren.Client;

/// <summary>
/// Golpe que viaja de quem atacou até o alvo (#229), desenhado em código por
/// tipo (<see cref="ProjectileKind"/>): arco no corte, traço com ponta na
/// perfuração, anel no impacto e orbe com halo na magia. Anda da origem ao
/// destino em <see cref="ProjectileRules.TravelMs"/> e some ao chegar. Fica na
/// camada dos bonecos, acima deles e abaixo do número de dano, e legível na
/// zona escura como o <see cref="FloatingNumber"/>. Formas e cores
/// provisórias em <see cref="ProjectileRules"/> (ver
/// <c>docs/design/2026-12-04-valores-provisorios-combate-a-distancia.md</c>).
/// A arte final fica para uma issue de arte.
/// </summary>
public partial class ProjectileEffect : Node2D
{
    /// <summary>
    /// ZIndex na camada dos bonecos (que tem Y-sort): acima de qualquer boneco
    /// (0) e abaixo do número de dano (10).
    /// </summary>
    public const int Layer = 5;

    private const int ArcPoints = 12;

    private ProjectileKind _kind;
    private Vector2 _from;
    private Vector2 _to;
    private double _durationSeconds;
    private double _elapsed;
    private Color _color = Colors.White;

    /// <summary>Prepara o projétil antes de entrar na árvore.</summary>
    /// <param name="kind">Tipo do projétil.</param>
    /// <param name="from">Centro de quem atacou, na camada dos bonecos.</param>
    /// <param name="to">Centro do alvo, na camada dos bonecos.</param>
    /// <param name="textCompensation">Modulação que desfaz a luz ambiente da zona.</param>
    public void Setup(ProjectileKind kind, Vector2 from, Vector2 to, Color textCompensation)
    {
        Name = "ProjectileEffect";
        _kind = kind;
        _from = from;
        _to = to;
        _durationSeconds = ProjectileRules.TravelMs(from.DistanceTo(to)) / 1000.0;
        _color = new Color((ProjectileRules.ColorOf(kind) << 8) | 0xFFu);
        ZIndex = Layer;
        LightMask = 0;
        SelfModulate = textCompensation;
        Position = from;
        var direction = to - from;
        Rotation = direction == Vector2.Zero ? 0f : direction.Angle();
    }

    public override void _Process(double delta)
    {
        _elapsed += delta;
        var t = _durationSeconds <= 0 ? 1.0 : _elapsed / _durationSeconds;
        if (t >= 1.0)
        {
            QueueFree();
            return;
        }

        Position = _from.Lerp(_to, (float)t).Round();
    }

    public override void _Draw()
    {
        // O eixo +X aponta para o alvo (Rotation em Setup).
        switch (_kind)
        {
            case ProjectileKind.Slash:
                var half = Mathf.DegToRad(ProjectileRules.SlashArcDegrees / 2f);
                DrawArc(
                    new Vector2(-ProjectileRules.SlashRadius / 2f, 0), ProjectileRules.SlashRadius,
                    -half, half, ArcPoints, _color, 2f);
                break;
            case ProjectileKind.Pierce:
                DrawLine(new Vector2(-ProjectileRules.PierceLength, 0), Vector2.Zero, _color, 1.5f);
                DrawColoredPolygon(
                    [new Vector2(3, 0), new Vector2(-2, -2.5f), new Vector2(-2, 2.5f)], _color);
                break;
            case ProjectileKind.Impact:
                DrawArc(Vector2.Zero, ProjectileRules.ImpactRadius, 0f, Mathf.Tau, ArcPoints * 2, _color, 2f);
                break;
            default:
                DrawCircle(Vector2.Zero, ProjectileRules.MagicRadius + 3f, new Color(_color, 0.35f));
                DrawCircle(Vector2.Zero, ProjectileRules.MagicRadius, _color);
                break;
        }
    }
}
