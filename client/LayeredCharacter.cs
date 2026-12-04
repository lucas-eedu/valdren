using System.Collections.Generic;
using Godot;
using Valdren.Shared.Appearance;
using Valdren.Shared.Data;
using Valdren.Shared.Messages;

namespace Valdren.Client;

/// <summary>
/// Boneco em camadas de um jogador, de um NPC <c>pessoa</c> com aparência ou
/// de um monstro em camadas: um <see cref="Sprite2D"/> por camada
/// (corpo, cabeça, cabelo e as peças equipadas), na ordem de
/// <see cref="LayerOrder"/>, todos com o mesmo relógio de animação, então
/// ficam sincronizados. Escala 1 e filtro nearest herdado do projeto. A
/// montagem, a direção e o quadro vêm de <c>Valdren.Shared.Appearance</c>;
/// aqui só se desenha. Os pés do quadro de 64×64 ficam na origem do nó (o
/// centro do tile, ver <see cref="CharacterAnimator.FootAnchorX"/>). Formato
/// em <c>docs/tecnico/boneco-em-camadas.md</c>.
/// </summary>
public partial class LayeredCharacter : Node2D
{
    /// <summary>
    /// Modulação do piscar ao levar dano: clareia o boneco inteiro.
    /// PROVISÓRIO (ver <c>docs/design/2026-12-02-valores-provisorios-boneco.md</c>).
    /// </summary>
    public static readonly Color FlashModulate = new(1.8f, 1.8f, 1.8f);

    /// <summary>Duração do piscar ao levar dano, em segundos (a mesma do círculo). PROVISÓRIO.</summary>
    public const double FlashSeconds = EntityAvatar.FlashSeconds;

    private readonly Dictionary<ComposedLayer, Sprite2D> _sprites = new(ReferenceEqualityComparer.Instance);
    private CharacterComposition _composition = CharacterLayers.Compose(null, look: null, null);
    private CharacterAnimation _animation = CharacterAnimation.Idle;
    private double _elapsedMs;
    private bool _moving;
    private bool _seated;
    private double _flashRemaining;

    /// <summary>Direção desenhada.</summary>
    public SpriteFacing Facing { get; private set; } = SpriteFacing.Down;

    /// <summary>Animação atual.</summary>
    public CharacterAnimation Animation => _animation;

    /// <summary>Se está no meio de uma animação de ataque ou de skill.</summary>
    public bool IsAttacking => CharacterAnimations.IsAttack(_animation);

    /// <summary>A peça da arma desenhada, ou <c>null</c>.</summary>
    public LpcPiece? Weapon => _composition.Weapon;

    public override void _Ready()
    {
        if (_sprites.Count == 0)
        {
            SetAppearance(null, look: null);
        }
    }

    /// <summary>
    /// Refaz as camadas, na hora, com o equipamento (8 ids na ordem de
    /// <c>EquipmentSlot</c>; <c>null</c> = sem equipamento) e a aparência
    /// escolhida na criação (<c>null</c> = a padrão). É o único lugar do
    /// cliente que monta o boneco: o mundo e as telas usam este nó.
    /// </summary>
    public void SetAppearance(IReadOnlyList<string>? ids, CharacterLook? look) =>
        Rebuild(CharacterLayers.Compose(ids, look, ClientGameData.Data));

    /// <summary>
    /// Refaz as camadas, na hora, com a aparência de um NPC (campo
    /// <c>appearance</c> de <c>data/npcs.json</c>): o look e as peças vestidas.
    /// </summary>
    public void SetNpcAppearance(NpcAppearance appearance) =>
        Rebuild(CharacterLayers.ComposeNpc(appearance, ClientGameData.Data));

    /// <summary>
    /// Refaz as camadas, na hora, com uma montagem pronta (a do monstro em
    /// camadas, de <c>MonsterLayers.Compose</c>).
    /// </summary>
    public void SetComposition(CharacterComposition composition) => Rebuild(composition);

    /// <summary>
    /// Se a camada do corpo tem textura na animação atual (sem ela, quem usa
    /// o boneco cai no círculo).
    /// </summary>
    public bool HasArt
    {
        get
        {
            var sheetAnimation = CharacterAnimations.SheetFor(_animation);
            foreach (var layer in _composition.Layers)
            {
                if (layer.Slot == LayerSlot.Body
                    && layer.Layer.SheetFor(sheetAnimation) is { } sheet
                    && LpcTextures.Get(sheet.Path) is not null)
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>Troca os sprites pelos da montagem dada.</summary>
    private void Rebuild(CharacterComposition composition)
    {
        foreach (var sprite in _sprites.Values)
        {
            RemoveChild(sprite);
            sprite.QueueFree();
        }

        _sprites.Clear();
        _composition = composition;
        foreach (var layer in _composition.Layers)
        {
            var sprite = new Sprite2D
            {
                Name = $"Layer{_sprites.Count}",
                RegionEnabled = true,
                Centered = false,
                Visible = false,
                Modulate = layer.Modulate is { } color ? Color.FromHtml(color) : Colors.White,
            };
            _sprites.Add(layer, sprite);
            AddChild(sprite);
        }

        ApplyOrder();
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
        ApplyOrder();
        Refresh();
    }

    /// <summary>
    /// Diz se o boneco está andando. Fora de uma animação que toca uma vez,
    /// troca entre parado, sentado e andar (<see cref="CharacterAnimations.Resting"/>);
    /// o relógio do andar continua enquanto anda.
    /// </summary>
    public void SetMoving(bool moving)
    {
        _moving = moving;
        ApplyResting(CharacterAnimations.Resting(_moving, _seated));
    }

    /// <summary>Se o boneco está sentado (dono de loja aberta).</summary>
    public bool IsSeated => _seated;

    /// <summary>
    /// Senta ou levanta o boneco. Fora de uma animação que toca uma vez, troca
    /// para a animação de repouso (<see cref="CharacterAnimations.Resting"/>);
    /// camada sem folha <c>sit</c> (capa, escudo, armas) fica oculta. Depois
    /// da morte, só guarda o valor.
    /// </summary>
    public void SetSeated(bool seated)
    {
        _seated = seated;
        ApplyResting(CharacterAnimations.Resting(_moving, _seated));
    }

    /// <summary>Com a animação de repouso (parado, andar ou sentado), troca para <paramref name="next"/>.</summary>
    private void ApplyResting(CharacterAnimation next)
    {
        if (_animation is CharacterAnimation.Idle or CharacterAnimation.Walk or CharacterAnimation.Sit)
        {
            if (next != _animation)
            {
                _animation = next;
                _elapsedMs = 0;
                Refresh();
            }
        }
    }

    /// <summary>
    /// Começa uma animação (ataque, skill ou reação ao dano) do começo. Depois
    /// da morte, nada troca a animação.
    /// </summary>
    public void Play(CharacterAnimation animation)
    {
        if (_animation == CharacterAnimation.Die)
        {
            return;
        }

        _animation = animation;
        _elapsedMs = 0;
        Refresh();
    }

    /// <summary>Animação de morte: a queda inteira, parada no último quadro.</summary>
    public void PlayDeath()
    {
        _animation = CharacterAnimation.Die;
        _elapsedMs = 0;
        Refresh();
    }

    /// <summary>Clareia o boneco por um instante, ao levar dano.</summary>
    public void Flash()
    {
        _flashRemaining = FlashSeconds;
        Modulate = FlashModulate;
    }

    public override void _Process(double delta)
    {
        _elapsedMs += delta * 1000.0;
        if (CharacterAnimator.IsFinished(_animation, _elapsedMs))
        {
            _animation = CharacterAnimations.Resting(_moving, _seated);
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

    /// <summary>Põe os sprites na ordem de desenho da direção atual.</summary>
    private void ApplyOrder()
    {
        var index = 0;
        foreach (var layer in _composition.For(Facing))
        {
            if (_sprites.TryGetValue(layer, out var sprite))
            {
                MoveChild(sprite, index);
                index++;
            }
        }
    }

    /// <summary>Atualiza o quadro de cada camada; camada sem folha (ou sem textura) fica oculta.</summary>
    private void Refresh()
    {
        var sheetAnimation = CharacterAnimations.SheetFor(_animation);
        foreach (var (layer, sprite) in _sprites)
        {
            var sheet = layer.Layer.SheetFor(sheetAnimation);
            var texture = sheet is null ? null : LpcTextures.Get(sheet.Path);
            if (sheet is null || texture is null)
            {
                sprite.Visible = false;
                continue;
            }

            var frame = CharacterAnimator.FrameFor(_animation, Facing, _elapsedMs, sheet);
            sprite.Texture = texture;
            sprite.RegionRect = new Rect2(frame.SourceX, frame.SourceY, frame.Size, frame.Size);
            sprite.Position = new Vector2(
                frame.Offset - CharacterAnimator.FootAnchorX,
                frame.Offset - CharacterAnimator.FootAnchorY);
            sprite.Visible = true;
        }
    }
}
