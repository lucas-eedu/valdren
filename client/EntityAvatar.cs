using System.Collections.Generic;
using Godot;
using Valdren.Shared.Appearance;
using Valdren.Shared.Combat;
using Valdren.Shared.Messages;
using Valdren.Shared.Pvp;
using Valdren.Shared.Quests;

namespace Valdren.Client;

/// <summary>
/// Boneco de qualquer entidade, com o nome acima (e o nível, nos monstros), o
/// passo interpolado, o marcador de alvo e o esmaecer ao morrer. Jogadores
/// usam o boneco em camadas (<see cref="LayeredCharacter"/>, sprites LPC
/// provisórios montados pela aparência), com andar, ataque pela arma, skill,
/// reação ao dano e morte. NPCs <c>pessoa</c> com <c>appearance</c> em
/// <c>data/npcs.json</c> também usam o boneco em camadas, parados e virados
/// para baixo; o quadro de avisos é uma placa de madeira desenhada em código.
/// O jogador dono de uma loja aberta aparece sentado no chão, virado para o
/// sul (<see cref="SetSeated"/>, #272).
/// Monstros com <c>appearance</c> em <c>data/monsters.json</c> (#271) usam,
/// pela escolha de <see cref="MonsterVisuals.Resolve"/>, o boneco em camadas
/// (ataque pela animação da aparência, dano e morte) ou a criatura em folha
/// própria (<see cref="CreatureSprite"/>: andar, ataque, piscar e morte,
/// ancorada pelos pés). Monstros sem aparência ou sem arte, NPCs sem
/// aparência (ou cujo nome não está nos dados) e o item de coleta continuam
/// com o círculo de cor sólida desenhado em código, que pisca ao levar dano
/// e avança ao atacar. Acima do nome do NPC fica o marcador de
/// missão recebido do servidor ("!" ou "?", ver
/// <c>docs/tecnico/interface-de-missoes.md</c>). O nome e o marcador de missão
/// ficam com <see cref="NameZIndex"/>, por cima da camada <c>acima</c> da zona;
/// o boneco em si entra no Y-sort com as células da camada <c>objetos</c>.
/// Valores provisórios em
/// <c>docs/design/2026-12-02-valores-provisorios-interface-de-combate.md</c> e
/// <c>docs/design/2026-12-02-valores-provisorios-boneco.md</c> e
/// <c>docs/design/2026-12-02-valores-provisorios-interface-de-missoes.md</c> e
/// <c>docs/design/2026-12-04-valores-provisorios-sprites-dos-monstros.md</c>.
/// </summary>
public partial class EntityAvatar : Node2D
{
    /// <summary>Cor provisória dos outros jogadores (no minimapa e no círculo, sem uso hoje).</summary>
    public static readonly Color OtherColor = new(0.85f, 0.25f, 0.20f);

    /// <summary>Cor provisória do próprio jogador (marcador do minimapa).</summary>
    public static readonly Color SelfColor = new(0.20f, 0.45f, 0.90f);

    /// <summary>Cor do contorno do próprio jogador (marcador do minimapa e nome).</summary>
    public static readonly Color SelfOutlineColor = new(1f, 0.95f, 0.40f);

    /// <summary>Cor dos NPCs no minimapa e no círculo dos NPCs sem aparência. PROVISÓRIO: verde.</summary>
    public static readonly Color NpcColor = Color.FromHtml("#40a060");

    /// <summary>Cor do item de coleta de missão. PROVISÓRIO: azul claro.</summary>
    public static readonly Color GatherableColor = Color.FromHtml("#80c0f0");

    /// <summary>Cor do marcador de missão ("!" e "?") acima do NPC. PROVISÓRIO: amarelo.</summary>
    public static readonly Color QuestMarkerColor = Color.FromHtml("#f0d040");

    /// <summary>Tamanho da fonte do marcador de missão acima do NPC. PROVISÓRIO.</summary>
    public const int QuestMarkerFontSize = 20;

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

    /// <summary>
    /// Tempo que o boneco continua andando depois do fim de um passo, em
    /// segundos, para o próximo passo emendar sem voltar ao quadro parado.
    /// PROVISÓRIO: ajuste de interface.
    /// </summary>
    public const double WalkGraceSeconds = 0.06;

    /// <summary>
    /// <c>ZIndex</c> do nome e do marcador de missão: legíveis por cima da
    /// camada <c>acima</c> (<see cref="ZoneView.AboveZIndex"/>, 5) e da mira de
    /// área (6), abaixo dos números de dano (<see cref="FloatingNumber"/>, 10).
    /// PROVISÓRIO.
    /// </summary>
    public const int NameZIndex = 7;

    /// <summary>Cor da tábua do quadro de avisos. PROVISÓRIO: madeira clara.</summary>
    public static readonly Color BoardColor = Color.FromHtml("#8a6a40");

    /// <summary>Cor da borda da tábua e dos postes do quadro de avisos. PROVISÓRIO: madeira escura.</summary>
    public static readonly Color BoardEdgeColor = Color.FromHtml("#5a4028");

    /// <summary>Cor dos papéis pregados no quadro de avisos. PROVISÓRIO: creme.</summary>
    public static readonly Color BoardPaperColor = Color.FromHtml("#e8e0c0");

    /// <summary>Largura da tábua do quadro de avisos, em pixels. PROVISÓRIO.</summary>
    public const float BoardWidth = 24f;

    /// <summary>Altura da tábua do quadro de avisos, em pixels. PROVISÓRIO.</summary>
    public const float BoardHeight = 16f;

    /// <summary>Altura da base da tábua acima do centro do tile, em pixels. PROVISÓRIO.</summary>
    public const float BoardBaseAbove = 6f;

    /// <summary>Largura de cada poste do quadro de avisos, em pixels. PROVISÓRIO.</summary>
    public const float BoardPostWidth = 3f;

    /// <summary>Altura de cada poste do quadro de avisos, em pixels (da tábua até o centro do tile). PROVISÓRIO.</summary>
    public const float BoardPostHeight = 8f;

    /// <summary>Largura de cada papel do quadro de avisos, em pixels. PROVISÓRIO.</summary>
    public const float BoardPaperWidth = 6f;

    /// <summary>Altura de cada papel do quadro de avisos, em pixels. PROVISÓRIO.</summary>
    public const float BoardPaperHeight = 5f;

    /// <summary>Topo da placa acima do centro do tile (base do nome do quadro), em pixels. PROVISÓRIO.</summary>
    public const float BoardTopHeight = BoardBaseAbove + BoardHeight;

    /// <summary>Espaço entre o alto do desenho e a base do nome, em pixels. PROVISÓRIO.</summary>
    private const float NameGap = 28f;

    /// <summary>Espaço entre o topo do nome e o topo do marcador de missão, em pixels. PROVISÓRIO.</summary>
    private const float QuestMarkerGap = 28f;

    /// <summary>Cores provisórias dos monstros, pelo id de <c>data/monsters.json</c>.</summary>
    private static readonly Dictionary<string, Color> MonsterColors = new()
    {
        ["coelho-de-chifre"] = Color.FromHtml("#c8b080"),
        ["javali-do-campo"] = Color.FromHtml("#7a4a2a"),
        ["saqueador"] = Color.FromHtml("#6a3a8a"),
    };

    private Label? _nameLabel;
    private Label? _questMarkerLabel;
    private Color _textModulate = Colors.White;
    private LayeredCharacter? _character;
    private CreatureSprite? _creature;
    private Valdren.Shared.Data.MonsterData? _monster;
    private bool _isPlayerCharacter;
    private bool _isBoard;
    private Color _bodyColor = OtherColor;
    private Vector2 _from;
    private Vector2 _to;
    private double _stepElapsed;
    private double _stepDuration;
    private double _walkGrace;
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

    /// <summary>
    /// Tipo da arma na mão principal do boneco em camadas (só leitura, para o
    /// projétil do golpe e da skill); <c>null</c> sem arma e sempre no
    /// monstro, mesmo com arma desenhada, para o golpe da skill de monstro não
    /// mudar (ver <see cref="BasicProjectile"/>).
    /// </summary>
    public WeaponKind? Weapon =>
        Kind != EntityKind.Monster && _character?.Weapon is { Kind: LpcPieceKind.Weapon } weapon
            ? weapon.Weapon
            : null;

    /// <summary>
    /// Golpe do ataque básico a distância (#229): no monstro, o de
    /// <see cref="MonsterVisuals.ProjectileFor"/> (pela aparência e pelo tipo
    /// do ataque); nas outras entidades, o da arma
    /// (<see cref="ProjectileRules.ForBasicAttack(WeaponKind?)"/>).
    /// </summary>
    public ProjectileKind BasicProjectile =>
        Kind == EntityKind.Monster
            ? MonsterVisuals.ProjectileFor(_monster)
            : ProjectileRules.ForBasicAttack(Weapon);

    /// <summary>
    /// Altura do alto do desenho acima do centro do tile, em pixels: a cabeça
    /// do boneco em camadas, o topo da criatura, o topo da placa do quadro de
    /// avisos ou o raio do círculo. O nome, o marcador de missão e os números
    /// de dano ficam acima dela.
    /// </summary>
    public float TopHeight =>
        _character is not null ? CharacterAnimator.HeadTopAboveFeet
        : _creature is not null ? _creature.TopAboveFeet
        : _isBoard ? BoardTopHeight
        : Radius;

    /// <summary>Prepara o boneco antes de entrar na árvore.</summary>
    /// <param name="entityId">Id da entidade.</param>
    /// <param name="name">Nome exibido.</param>
    /// <param name="isSelf">Se é o próprio jogador.</param>
    /// <param name="tileX">Coluna do tile.</param>
    /// <param name="tileY">Linha do tile.</param>
    /// <param name="kind">Tipo da entidade.</param>
    /// <param name="level">Nível.</param>
    /// <param name="monster">
    /// Monstro de <c>data/monsters.json</c> achado pelo nome (para a aparência
    /// e a cor do círculo), ou <c>null</c>; só vale com <see cref="EntityKind.Monster"/>.
    /// </param>
    /// <param name="npc">
    /// NPC de <c>data/npcs.json</c> achado pelo nome (para a aparência), ou
    /// <c>null</c>; só vale com <see cref="EntityKind.Npc"/>.
    /// </param>
    public void Setup(
        int entityId,
        string name,
        bool isSelf,
        int tileX,
        int tileY,
        EntityKind kind,
        int level,
        Valdren.Shared.Data.MonsterData? monster,
        Valdren.Shared.Data.NpcData? npc = null)
    {
        EntityId = entityId;
        IsSelf = isSelf;
        Kind = kind;
        Level = level;
        DisplayName = name;
        Name = $"Avatar{entityId}";
        _monster = kind == EntityKind.Monster ? monster : null;
        _bodyColor = ColorFor(isSelf, kind, _monster?.Id);

        // Jogador: boneco em camadas, com só a base até chegar o EntityAppearance.
        // Vem antes do nome: a posição do nome depende do TopHeight.
        if (kind == EntityKind.Player)
        {
            _character = new LayeredCharacter { Name = "Character" };
            _isPlayerCharacter = true;
            AddChild(_character);
            _character.SetAppearance(null, null);
        }
        else if (kind == EntityKind.Npc && npc is not null)
        {
            if (npc.Kind == Valdren.Shared.Data.NpcKind.NoticeBoard)
            {
                // Quadro de avisos: placa desenhada no _Draw, sem boneco nem círculo.
                _isBoard = true;
            }
            else if (npc.Appearance is { } appearance)
            {
                // NPC pessoa com aparência: boneco parado, virado para baixo.
                _character = new LayeredCharacter { Name = "Character" };
                AddChild(_character);
                _character.SetNpcAppearance(appearance);
                _character.SetFacing(SpriteFacing.Down);
                _character.SetMoving(false);
            }
        }
        else if (kind == EntityKind.Monster)
        {
            SetupMonsterVisual();
        }

        _nameLabel = new Label
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            Size = new Vector2(ZoneView.TileSize * 6, 0),
            MouseFilter = Control.MouseFilterEnum.Ignore,
            ZIndex = NameZIndex,
        };
        _nameLabel.Position = new Vector2(-_nameLabel.Size.X / 2f, -TopHeight - NameGap);
        ApplyTextModulate(_nameLabel);
        if (isSelf)
        {
            _nameLabel.AddThemeColorOverride("font_color", SelfOutlineColor);
        }

        AddChild(_nameLabel);
        UpdateLabel();
        PlaceAt(tileX, tileY);
    }

    /// <summary>
    /// Desenho do monstro pela escolha de <see cref="MonsterVisuals.Resolve"/>:
    /// boneco em camadas, criatura ou círculo. Boneco ou criatura sem arte
    /// (textura ausente) são tirados, e fica o círculo.
    /// </summary>
    private void SetupMonsterVisual()
    {
        var visual = MonsterVisuals.Resolve(_monster);
        if (visual is { Kind: MonsterVisualKind.Layered, Composition: { } composition })
        {
            var character = new LayeredCharacter { Name = "Character" };
            AddChild(character);
            character.SetComposition(composition);
            character.SetFacing(SpriteFacing.Down);
            character.SetMoving(false);
            if (character.HasArt)
            {
                _character = character;
            }
            else
            {
                RemoveChild(character);
                character.QueueFree();
            }
        }
        else if (visual is { Kind: MonsterVisualKind.Creature, Creature: { } sheet })
        {
            var creature = new CreatureSprite { Name = "Creature" };
            AddChild(creature);
            var appearance = _monster?.Appearance;
            creature.SetSheet(sheet, appearance?.Modulate, appearance?.Grayscale ?? false);
            creature.SetFacing(SpriteFacing.Down);
            creature.SetMoving(false);
            if (creature.HasArt)
            {
                _creature = creature;
            }
            else
            {
                RemoveChild(creature);
                creature.QueueFree();
            }
        }
    }

    /// <summary>
    /// Multiplicador do nome e do marcador de missão que desfaz a luz
    /// ambiente da zona (<see cref="ZoneLighting.TextCompensation"/>), para
    /// continuarem legíveis no escuro; as luzes da zona não os afetam.
    /// </summary>
    /// <param name="modulate">Multiplicador; branco sem luz ambiente.</param>
    public void SetTextModulate(Color modulate)
    {
        _textModulate = modulate;
        if (_nameLabel is not null)
        {
            ApplyTextModulate(_nameLabel);
        }

        if (_questMarkerLabel is not null)
        {
            ApplyTextModulate(_questMarkerLabel);
        }
    }

    /// <summary>
    /// Troca as peças do boneco em camadas (só jogador; nas outras entidades,
    /// inclusive o NPC desenhado com boneco, não faz nada: a aparência do NPC
    /// vem dos dados, não do <c>EntityAppearance</c>).
    /// </summary>
    /// <param name="slots">8 ids na ordem de <c>EquipmentSlot</c>; <c>""</c> no espaço vazio.</param>
    /// <param name="look">Aparência do personagem (gênero, pele e cabelo), ou <c>null</c> (a padrão).</param>
    public void SetAppearance(IReadOnlyList<string>? slots, CharacterLook? look)
    {
        if (_isPlayerCharacter)
        {
            _character?.SetAppearance(slots, look);
        }
    }

    /// <summary>
    /// Senta ou levanta o boneco do dono de uma loja (#272). Só jogador; em
    /// NPC, monstro, placa e círculo não faz nada (só jogador abre loja, e as
    /// peças dos monstros não têm a folha <c>sit</c>). Ao sentar, vira para o sul.
    /// </summary>
    /// <param name="seated">Se o jogador está com a loja aberta.</param>
    public void SetSeated(bool seated)
    {
        if (!_isPlayerCharacter)
        {
            return;
        }

        _character?.SetSeated(seated);
        if (seated)
        {
            Face(SpriteFacing.Down);
        }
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
    /// linha reta, durante <paramref name="durationMs"/> milissegundos. O
    /// boneco em camadas vira para o lado do passo.
    /// </summary>
    public void MoveTo(int tileX, int tileY, int durationMs)
    {
        Face(tileX - TileX, tileY - TileY);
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

    /// <summary>
    /// Cor do nome pelo status de PvP (<c>EntityPvpStatus</c>, ver
    /// <c>docs/tecnico/pvp.md</c>): branco, roxo ou vermelho pelo
    /// <see cref="PvpNameColors"/>. No próprio personagem, o
    /// <see cref="PvpStatus.Normal"/> mantém a cor de sempre
    /// (<see cref="SelfOutlineColor"/>). A compensação de luz continua valendo.
    /// </summary>
    public void SetPvpStatus(PvpStatus status)
    {
        if (_nameLabel is null)
        {
            return;
        }

        Color color;
        if (IsSelf && status == PvpStatus.Normal)
        {
            color = SelfOutlineColor;
        }
        else
        {
            var (r, g, b) = PvpNameColors.Of(status);
            color = Color.Color8(r, g, b);
        }

        _nameLabel.AddThemeColorOverride("font_color", color);
        ApplyTextModulate(_nameLabel);
    }

    /// <summary>Troca o nível (e o rótulo, nos monstros).</summary>
    public void SetLevel(int level)
    {
        Level = level;
        UpdateLabel();
    }

    /// <summary>
    /// Marcador de missão acima do nome: "!" (disponível) ou "?" (pronta para
    /// entregar), escondido com <see cref="QuestMarker.None"/>. Vem sempre do
    /// último <c>NpcQuestMarker</c> do servidor; o boneco não deduz nada.
    /// </summary>
    public void SetQuestMarker(QuestMarker marker)
    {
        var text = QuestTexts.Marker(marker);
        if (text.Length == 0)
        {
            if (_questMarkerLabel is not null)
            {
                _questMarkerLabel.Visible = false;
            }

            return;
        }

        if (_questMarkerLabel is null)
        {
            _questMarkerLabel = new Label
            {
                Name = "QuestMarker",
                HorizontalAlignment = HorizontalAlignment.Center,
                Size = new Vector2(ZoneView.TileSize * 2, 0),
                MouseFilter = Control.MouseFilterEnum.Ignore,
                ZIndex = NameZIndex,
            };
            _questMarkerLabel.AddThemeColorOverride("font_color", QuestMarkerColor);
            _questMarkerLabel.AddThemeFontSizeOverride("font_size", QuestMarkerFontSize);
            _questMarkerLabel.Position = new Vector2(
                -_questMarkerLabel.Size.X / 2f, -TopHeight - NameGap - QuestMarkerGap);
            ApplyTextModulate(_questMarkerLabel);
            AddChild(_questMarkerLabel);
        }

        _questMarkerLabel.Text = text;
        _questMarkerLabel.Visible = true;
    }

    /// <summary>Liga ou desliga o marcador de alvo (anel em volta do centro do tile).</summary>
    public void SetTargeted(bool targeted)
    {
        if (_targeted != targeted)
        {
            _targeted = targeted;
            QueueRedraw();
        }
    }

    /// <summary>
    /// Ataque básico na direção de <paramref name="towards"/> (do centro do
    /// boneco até o alvo). Jogador: vira para o alvo e toca a animação da
    /// arma, se não estiver no meio de outro ataque ou de uma skill. Monstro
    /// em camadas: vira e toca a animação da aparência
    /// (<see cref="MonsterVisuals.AttackAnimation"/>); criatura: vira e toca
    /// o ataque da folha. Círculo (monstro sem arte e NPC): avanço curto.
    /// </summary>
    public void PlayBasicAttack(Vector2 towards)
    {
        if (_creature is not null)
        {
            if (!_creature.IsAttacking)
            {
                Face(towards.X, towards.Y);
                _creature.PlayAttack();
            }

            return;
        }

        if (_character is null)
        {
            Lunge(towards);
            return;
        }

        if (IsDead || _character.IsAttacking)
        {
            return;
        }

        Face(towards.X, towards.Y);
        _character.Play(AttackAnimationFor(isSkill: false));
    }

    /// <summary>
    /// Skill na direção de <paramref name="towards"/> (zero = sem virar).
    /// Jogador: vira e toca a animação de skill da arma. Monstro em camadas:
    /// a mesma animação do ataque básico da aparência; criatura: o ataque da
    /// folha. Círculo: avanço curto.
    /// </summary>
    public void PlaySkill(Vector2 towards)
    {
        if (_creature is not null)
        {
            Face(towards.X, towards.Y);
            _creature.PlayAttack();
            return;
        }

        if (_character is null)
        {
            Lunge(towards);
            return;
        }

        if (IsDead)
        {
            return;
        }

        Face(towards.X, towards.Y);
        _character.Play(AttackAnimationFor(isSkill: true));
    }

    /// <summary>
    /// Reação ao dano: pisca; o jogador vivo e o monstro em camadas também
    /// recuam (começo da queda), se não estiverem atacando. Monstro com vida
    /// 0: toca a morte (a queda do boneco ou a morte da criatura, quando a
    /// folha tem), antes do esmaecer.
    /// </summary>
    public void PlayHurt()
    {
        if (_creature is not null)
        {
            _creature.Flash();
            if (HpPermille <= 0)
            {
                _creature.PlayDeath();
            }

            return;
        }

        if (_character is null)
        {
            _flashRemaining = FlashSeconds;
            QueueRedraw();
            return;
        }

        if (IsDead)
        {
            return;
        }

        _character.Flash();
        if (Kind == EntityKind.Monster && HpPermille <= 0)
        {
            _character.PlayDeath();
        }
        else if (!_character.IsAttacking && HpPermille > 0)
        {
            _character.Play(CharacterAnimation.Hurt);
        }
    }

    /// <summary>
    /// Animação de ataque do boneco em camadas: no monstro, a da aparência;
    /// nas outras entidades, a da arma (<see cref="AttackAnimations"/>).
    /// </summary>
    private CharacterAnimation AttackAnimationFor(bool isSkill) =>
        Kind == EntityKind.Monster && _monster is not null
            ? MonsterVisuals.AttackAnimation(_monster)
            : AttackAnimations.For(_character?.Weapon, isSkill);

    /// <summary>Morte do jogador: a queda inteira e o esmaecer até a opacidade de jogador morto.</summary>
    public void MarkDead()
    {
        if (IsDead)
        {
            return;
        }

        IsDead = true;
        SetTargeted(false);
        _character?.PlayDeath();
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
            _walkGrace = WalkGraceSeconds;
            if (t >= 1.0)
            {
                _stepDuration = 0;
            }
        }
        else if (_walkGrace > 0)
        {
            _walkGrace -= delta;
        }

        _character?.SetMoving(_stepDuration > 0 || _walkGrace > 0);
        _creature?.SetMoving(_stepDuration > 0 || _walkGrace > 0);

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
        // O jogador, o NPC com aparência e o monstro em camadas são desenhados
        // pelo LayeredCharacter; a criatura, pelo CreatureSprite; o quadro de
        // avisos é uma placa; o círculo fica para monstro sem aparência ou sem
        // arte, item de coleta e NPC sem aparência.
        if (_isBoard)
        {
            DrawBoard(_flashRemaining > 0);
        }
        else if (_character is null && _creature is null)
        {
            DrawCircle(_drawOffset, Radius, _flashRemaining > 0 ? FlashColor : _bodyColor);
        }

        if (_targeted)
        {
            DrawArc(_drawOffset, Radius + TargetRingGap, 0f, Mathf.Tau, 40, TargetRingColor, TargetRingWidth);
        }
    }

    /// <summary>
    /// Placa de madeira do quadro de avisos: dois postes do centro do tile até
    /// a tábua, a tábua com borda e dois papéis. Valores provisórios em
    /// <c>docs/design/2026-12-03-valores-provisorios-aparencia-dos-npcs.md</c>.
    /// </summary>
    /// <param name="flash">Se está piscando com o dano (a tábua fica branca).</param>
    private void DrawBoard(bool flash)
    {
        var o = _drawOffset;
        var boardTop = -BoardTopHeight;
        var boardLeft = -BoardWidth / 2f;
        var postTop = -BoardPostHeight;
        var postInset = 3f;
        DrawRect(new Rect2(o.X + boardLeft + postInset, o.Y + postTop, BoardPostWidth, BoardPostHeight), BoardEdgeColor);
        DrawRect(
            new Rect2(o.X - boardLeft - postInset - BoardPostWidth, o.Y + postTop, BoardPostWidth, BoardPostHeight),
            BoardEdgeColor);
        DrawRect(new Rect2(o.X + boardLeft, o.Y + boardTop, BoardWidth, BoardHeight), BoardEdgeColor);
        DrawRect(
            new Rect2(o.X + boardLeft + 1f, o.Y + boardTop + 1f, BoardWidth - 2f, BoardHeight - 2f),
            flash ? FlashColor : BoardColor);
        DrawRect(new Rect2(o.X - 8f, o.Y + boardTop + 4f, BoardPaperWidth, BoardPaperHeight), BoardPaperColor);
        DrawRect(new Rect2(o.X + 2f, o.Y + boardTop + 5f, BoardPaperWidth, BoardPaperHeight), BoardPaperColor);
    }

    /// <summary>Avanço curto do círculo na direção indicada e volta, sem mexer na posição do passo.</summary>
    private void Lunge(Vector2 towards)
    {
        if (towards.LengthSquared() <= 0f)
        {
            return;
        }

        _lungeDirection = towards.Normalized();
        _lungeElapsed = 0;
    }

    /// <summary>
    /// Direção desenhada do boneco em camadas ou da criatura;
    /// <see cref="SpriteFacing.Down"/> nas entidades sem boneco.
    /// </summary>
    public SpriteFacing Facing => _character?.Facing ?? _creature?.Facing ?? SpriteFacing.Down;

    /// <summary>
    /// Fixa a direção do boneco em camadas ou da criatura, sem mexer na
    /// animação de movimento (o passo seguinte vira o boneco pelo lado do
    /// passo, como sempre). Nas entidades sem boneco, não faz nada.
    /// </summary>
    public void Face(SpriteFacing facing)
    {
        _character?.SetFacing(facing);
        _creature?.SetFacing(facing);
    }

    /// <summary>Vira o boneco em camadas ou a criatura pelo deslocamento (delta zero mantém a direção).</summary>
    private void Face(double dx, double dy)
    {
        if (_character is not null)
        {
            _character.SetFacing(SpriteFacingRules.FromDelta(dx, dy, _character.Facing));
        }

        if (_creature is not null)
        {
            _creature.SetFacing(SpriteFacingRules.FromDelta(dx, dy, _creature.Facing));
        }
    }

    /// <summary>
    /// Aplica a compensação da luz ambiente só no próprio rótulo
    /// (<c>SelfModulate</c>, sem mexer no <c>Modulate</c> do boneco) e o tira
    /// das luzes da zona (<c>LightMask</c> 0).
    /// </summary>
    private void ApplyTextModulate(Label label)
    {
        label.SelfModulate = _textModulate;
        label.LightMask = 0;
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
            EntityKind.Gatherable => GatherableColor,
            _ => OtherColor,
        };
    }

    private static Vector2 TileCenter(int tileX, int tileY) => new(
        (tileX * ZoneView.TileSize) + (ZoneView.TileSize / 2f),
        (tileY * ZoneView.TileSize) + (ZoneView.TileSize / 2f));
}
