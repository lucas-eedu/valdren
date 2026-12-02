using System.Collections.Generic;
using Godot;
using Valdren.Shared.Messages;

namespace Valdren.Client;

/// <summary>
/// Boneco provisório de qualquer entidade: um círculo de cor sólida, menor que
/// o tile, com o nome acima (e o nível, nos monstros). O próprio jogador tem
/// outra cor e um contorno; NPCs e monstros têm cor por tipo. Mostra também o
/// marcador de alvo e animações simples: piscar ao levar dano, avanço curto ao
/// atacar e esmaecer ao morrer. Desenhado em código, sem nenhum arquivo de
/// imagem; sai quando a arte dos personagens entrar. Os valores provisórios
/// estão em <c>docs/design/2026-12-02-valores-provisorios-interface-de-combate.md</c>.
/// </summary>
public partial class PlaceholderAvatar : Node2D
{
    /// <summary>Cor provisória dos outros jogadores.</summary>
    public static readonly Color OtherColor = new(0.85f, 0.25f, 0.20f);

    /// <summary>Cor provisória do próprio jogador.</summary>
    public static readonly Color SelfColor = new(0.20f, 0.45f, 0.90f);

    /// <summary>Cor do contorno do próprio jogador.</summary>
    public static readonly Color SelfOutlineColor = new(1f, 0.95f, 0.40f);

    /// <summary>Cor dos NPCs. PROVISÓRIO: verde.</summary>
    public static readonly Color NpcColor = Color.FromHtml("#40a060");

    /// <summary>Cor de monstro sem cor na tabela. PROVISÓRIO: cinza.</summary>
    public static readonly Color DefaultMonsterColor = Color.FromHtml("#808080");

    /// <summary>Cor do marcador de alvo. PROVISÓRIO: branco.</summary>
    public static readonly Color TargetRingColor = Colors.White;

    /// <summary>Cor do círculo ao piscar com o dano. PROVISÓRIO: branco.</summary>
    public static readonly Color FlashColor = Colors.White;

    /// <summary>Raio do círculo em pixels, menor que meio tile.</summary>
    public const float Radius = ZoneView.TileSize * 0.375f;

    /// <summary>Distância do anel de alvo além do círculo, em pixels. PROVISÓRIO.</summary>
    public const float TargetRingGap = 4f;

    /// <summary>Espessura do anel de alvo, em pixels. PROVISÓRIO.</summary>
    public const float TargetRingWidth = 2f;

    /// <summary>Duração do piscar ao levar dano, em segundos. PROVISÓRIO.</summary>
    public const double FlashSeconds = 0.15;

    /// <summary>Distância do avanço ao atacar, em pixels. PROVISÓRIO.</summary>
    public const float LungeDistance = 6f;

    /// <summary>Duração da ida (e também da volta) do avanço, em segundos. PROVISÓRIO.</summary>
    public const double LungeHalfSeconds = 0.1;

    /// <summary>Duração do esmaecer do monstro morto até sumir, em segundos. PROVISÓRIO.</summary>
    public const double MonsterFadeSeconds = 0.5;

    /// <summary>Opacidade do jogador morto. PROVISÓRIO: 40 %.</summary>
    public const float DeadOpacity = 0.4f;

    /// <summary>Duração do esmaecer do jogador morto, em segundos. PROVISÓRIO.</summary>
    public const double DeadFadeSeconds = 0.3;

    /// <summary>Cores provisórias dos monstros, pelo id de <c>data/monsters.json</c>.</summary>
    private static readonly Dictionary<string, Color> MonsterColors = new()
    {
        ["coelho-de-chifre"] = Color.FromHtml("#c8b080"),
        ["javali-do-campo"] = Color.FromHtml("#7a4a2a"),
        ["saqueador"] = Color.FromHtml("#6a3a8a"),
    };

    private Label? _nameLabel;
    private Color _bodyColor = OtherColor;
    private Vector2 _from;
    private Vector2 _to;
    private double _stepElapsed;
    private double _stepDuration;
    private bool _targeted;
    private double _flashRemaining;
    private Vector2 _lungeDirection;
    private double _lungeElapsed = -1;
    private Vector2 _drawOffset;
    private bool _fadingOut;

    /// <summary>Id da entidade no servidor.</summary>
    public int EntityId { get; private set; }

    /// <summary>Se o boneco é do próprio jogador.</summary>
    public bool IsSelf { get; private set; }

    /// <summary>Tipo da entidade.</summary>
    public EntityKind Kind { get; private set; }

    /// <summary>Nível da entidade.</summary>
    public int Level { get; private set; } = 1;

    /// <summary>Nome exibido.</summary>
    public string DisplayName { get; private set; } = string.Empty;

    /// <summary>
    /// Última vida conhecida, em milésimos da máxima. Começa em 1000: o
    /// <see cref="EntitySpawned"/> não traz a vida.
    /// </summary>
    public int HpPermille { get; set; } = 1000;

    /// <summary>Se o jogador está morto (esmaecido até renascer ou sair da vista).</summary>
    public bool IsDead { get; private set; }

    /// <summary>Coluna do tile atual (ou de destino, durante um passo).</summary>
    public int TileX { get; private set; }

    /// <summary>Linha do tile atual (ou de destino, durante um passo).</summary>
    public int TileY { get; private set; }

    /// <summary>Prepara o boneco antes de entrar na árvore.</summary>
    /// <param name="entityId">Id da entidade.</param>
    /// <param name="name">Nome exibido.</param>
    /// <param name="isSelf">Se é o próprio jogador.</param>
    /// <param name="tileX">Coluna do tile.</param>
    /// <param name="tileY">Linha do tile.</param>
    /// <param name="kind">Tipo da entidade.</param>
    /// <param name="level">Nível.</param>
    /// <param name="monsterId">Id do monstro em <c>data/monsters.json</c> (para a cor), ou <c>null</c>.</param>
    public void Setup(int entityId, string name, bool isSelf, int tileX, int tileY, EntityKind kind, int level, string? monsterId)
    {
        EntityId = entityId;
        IsSelf = isSelf;
        Kind = kind;
        Level = level;
        DisplayName = name;
        Name = $"Avatar{entityId}";
        _bodyColor = ColorFor(isSelf, kind, monsterId);

        _nameLabel = new Label
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            Size = new Vector2(ZoneView.TileSize * 6, 0),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _nameLabel.Position = new Vector2(-_nameLabel.Size.X / 2f, -Radius - 28f);
        if (isSelf)
        {
            _nameLabel.AddThemeColorOverride("font_color", SelfOutlineColor);
        }

        AddChild(_nameLabel);
        UpdateLabel();
        PlaceAt(tileX, tileY);
    }

    /// <summary>Posiciona direto no tile, sem animação.</summary>
    public void PlaceAt(int tileX, int tileY)
    {
        TileX = tileX;
        TileY = tileY;
        _to = TileCenter(tileX, tileY);
        _from = _to;
        _stepDuration = 0;
        _stepElapsed = 0;
        Position = _to;
    }

    /// <summary>
    /// Começa a andar da posição atual até o centro do tile de destino, em
    /// linha reta, durante <paramref name="durationMs"/> milissegundos.
    /// </summary>
    public void MoveTo(int tileX, int tileY, int durationMs)
    {
        if (durationMs <= 0)
        {
            PlaceAt(tileX, tileY);
            return;
        }

        TileX = tileX;
        TileY = tileY;
        _from = Position;
        _to = TileCenter(tileX, tileY);
        _stepDuration = durationMs / 1000.0;
        _stepElapsed = 0;
    }

    /// <summary>Troca o nível (e o rótulo, nos monstros).</summary>
    public void SetLevel(int level)
    {
        Level = level;
        UpdateLabel();
    }

    /// <summary>Liga ou desliga o marcador de alvo (anel em volta do círculo).</summary>
    public void SetTargeted(bool targeted)
    {
        if (_targeted != targeted)
        {
            _targeted = targeted;
            QueueRedraw();
        }
    }

    /// <summary>Pisca o círculo em branco por um instante, ao levar dano.</summary>
    public void Flash()
    {
        _flashRemaining = FlashSeconds;
        QueueRedraw();
    }

    /// <summary>
    /// Avanço curto do desenho na direção indicada e volta, ao atacar. Não
    /// mexe na posição do boneco (a do passo interpolado).
    /// </summary>
    public void Lunge(Vector2 towards)
    {
        if (towards.LengthSquared() <= 0f)
        {
            return;
        }

        _lungeDirection = towards.Normalized();
        _lungeElapsed = 0;
    }

    /// <summary>Esmaece até a opacidade de jogador morto.</summary>
    public void MarkDead()
    {
        if (IsDead)
        {
            return;
        }

        IsDead = true;
        SetTargeted(false);
        CreateTween().TweenProperty(this, "modulate:a", DeadOpacity, DeadFadeSeconds);
    }

    /// <summary>Esmaece até sumir e se libera (monstro morto que saiu da vista).</summary>
    public void FadeOutAndFree()
    {
        if (_fadingOut)
        {
            return;
        }

        _fadingOut = true;
        SetTargeted(false);
        var tween = CreateTween();
        tween.TweenProperty(this, "modulate:a", 0f, MonsterFadeSeconds);
        tween.TweenCallback(Callable.From(QueueFree));
    }

    public override void _Process(double delta)
    {
        if (_stepDuration > 0)
        {
            _stepElapsed += delta;
            var t = Math.Min(_stepElapsed / _stepDuration, 1.0);
            Position = _from.Lerp(_to, (float)t);
            if (t >= 1.0)
            {
                _stepDuration = 0;
            }
        }

        if (_flashRemaining > 0)
        {
            _flashRemaining -= delta;
            if (_flashRemaining <= 0)
            {
                QueueRedraw();
            }
        }

        if (_lungeElapsed >= 0)
        {
            _lungeElapsed += delta;
            var total = LungeHalfSeconds * 2;
            Vector2 offset;
            if (_lungeElapsed >= total)
            {
                _lungeElapsed = -1;
                offset = Vector2.Zero;
            }
            else
            {
                var amount = _lungeElapsed < LungeHalfSeconds
                    ? _lungeElapsed / LungeHalfSeconds
                    : 1.0 - ((_lungeElapsed - LungeHalfSeconds) / LungeHalfSeconds);
                offset = (_lungeDirection * LungeDistance * (float)amount).Round();
            }

            if (offset != _drawOffset)
            {
                _drawOffset = offset;
                QueueRedraw();
            }
        }
    }

    public override void _Draw()
    {
        DrawCircle(_drawOffset, Radius, _flashRemaining > 0 ? FlashColor : _bodyColor);
        if (IsSelf)
        {
            DrawArc(_drawOffset, Radius, 0f, Mathf.Tau, 32, SelfOutlineColor, 4f);
        }

        if (_targeted)
        {
            DrawArc(_drawOffset, Radius + TargetRingGap, 0f, Mathf.Tau, 40, TargetRingColor, TargetRingWidth);
        }
    }

    private void UpdateLabel()
    {
        if (_nameLabel is null)
        {
            return;
        }

        _nameLabel.Text = Kind == EntityKind.Monster
            ? PlayerMessages.NameWithLevel(DisplayName, Level)
            : DisplayName;
    }

    private static Color ColorFor(bool isSelf, EntityKind kind, string? monsterId)
    {
        if (isSelf)
        {
            return SelfColor;
        }

        return kind switch
        {
            EntityKind.Monster => monsterId is not null && MonsterColors.TryGetValue(monsterId, out var color)
                ? color
                : DefaultMonsterColor,
            EntityKind.Npc => NpcColor,
            _ => OtherColor,
        };
    }

    private static Vector2 TileCenter(int tileX, int tileY) => new(
        (tileX * ZoneView.TileSize) + (ZoneView.TileSize / 2f),
        (tileY * ZoneView.TileSize) + (ZoneView.TileSize / 2f));
}
