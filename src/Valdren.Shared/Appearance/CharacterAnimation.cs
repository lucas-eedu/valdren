namespace Valdren.Shared.Appearance;

/// <summary>
/// Animação do boneco. Cada uma lê uma folha LPC (<see cref="LpcAnimation"/>):
/// parado e andar leem a <c>walk</c>; dano e morte leem a <c>hurt</c>; sentado
/// lê a <c>sit</c>.
/// </summary>
public enum CharacterAnimation
{
    /// <summary>Parado: quadro 0 da <c>walk</c>.</summary>
    Idle,

    /// <summary>Andar: quadros 1 a 8 da <c>walk</c>, em laço.</summary>
    Walk,

    /// <summary>Reação ao dano: começo da <c>hurt</c>, uma vez.</summary>
    Hurt,

    /// <summary>Morte: a <c>hurt</c> inteira, parada no último quadro.</summary>
    Die,

    /// <summary>Golpe (<c>slash</c>), uma vez.</summary>
    Slash,

    /// <summary>Estocada (<c>thrust</c>), uma vez.</summary>
    Thrust,

    /// <summary>Tiro (<c>shoot</c>), uma vez.</summary>
    Shoot,

    /// <summary>Magia (<c>spellcast</c>), uma vez.</summary>
    Spellcast,

    /// <summary>Sentado: quadro fixo da <c>sit</c> (<see cref="CharacterAnimations.SitFrame"/>).</summary>
    Sit,
}

/// <summary>
/// Folhas de animação do LPC que o boneco usa (nome do arquivo sem extensão
/// em <see cref="CharacterAnimations.SheetName"/>).
/// </summary>
public enum LpcAnimation
{
    /// <summary><c>walk</c>: 9 quadros, 4 linhas.</summary>
    Walk,

    /// <summary><c>hurt</c>: 6 quadros, 1 linha.</summary>
    Hurt,

    /// <summary><c>slash</c>: 6 quadros, 4 linhas.</summary>
    Slash,

    /// <summary><c>thrust</c>: 8 quadros, 4 linhas.</summary>
    Thrust,

    /// <summary><c>shoot</c>: 13 quadros, 4 linhas.</summary>
    Shoot,

    /// <summary><c>spellcast</c>: 7 quadros, 4 linhas.</summary>
    Spellcast,

    /// <summary><c>sit</c>: 3 quadros, 4 linhas (só nas peças que têm o arquivo).</summary>
    Sit,
}

/// <summary>
/// Tempos das animações e a folha de cada uma. Todos os tempos são
/// PROVISÓRIOS (ver <c>docs/design/2026-12-02-valores-provisorios-boneco.md</c>).
/// </summary>
public static class CharacterAnimations
{
    /// <summary>Duração de cada quadro do andar, em milissegundos. PROVISÓRIO.</summary>
    public const int WalkFrameMs = 100;

    /// <summary>Duração de cada quadro de ataque e de skill, em milissegundos. PROVISÓRIO.</summary>
    public const int AttackFrameMs = 70;

    /// <summary>Duração de cada quadro da reação ao dano e da morte, em milissegundos. PROVISÓRIO.</summary>
    public const int HurtFrameMs = 100;

    /// <summary>Quantos quadros do começo da <c>hurt</c> a reação ao dano mostra. PROVISÓRIO.</summary>
    public const int HurtReactionFrames = 2;

    /// <summary>
    /// Coluna da <c>sit</c> usada pelo boneco sentado. Na folha, 0 é sentado no
    /// chão, 1 é de pernas cruzadas e 2 é na cadeira (nomes de
    /// <c>docs/arte/licencas.md</c>). PROVISÓRIO.
    /// </summary>
    public const int SitFrame = 0;

    /// <summary>As 6 folhas que toda peça de roupa precisa ter.</summary>
    public static IReadOnlyList<LpcAnimation> All { get; } =
    [
        LpcAnimation.Walk,
        LpcAnimation.Hurt,
        LpcAnimation.Slash,
        LpcAnimation.Thrust,
        LpcAnimation.Shoot,
        LpcAnimation.Spellcast,
    ];

    /// <summary>Nome da folha no LPC (o do arquivo, sem extensão).</summary>
    public static string SheetName(LpcAnimation animation) => animation switch
    {
        LpcAnimation.Walk => "walk",
        LpcAnimation.Hurt => "hurt",
        LpcAnimation.Slash => "slash",
        LpcAnimation.Thrust => "thrust",
        LpcAnimation.Shoot => "shoot",
        LpcAnimation.Spellcast => "spellcast",
        LpcAnimation.Sit => "sit",
        _ => throw new ArgumentOutOfRangeException(nameof(animation), animation, null),
    };

    /// <summary>Quadros por linha das folhas LPC de 64 px.</summary>
    public static int StandardFrames(LpcAnimation animation) => animation switch
    {
        LpcAnimation.Walk => 9,
        LpcAnimation.Hurt => 6,
        LpcAnimation.Slash => 6,
        LpcAnimation.Thrust => 8,
        LpcAnimation.Shoot => 13,
        LpcAnimation.Spellcast => 7,
        LpcAnimation.Sit => 3,
        _ => throw new ArgumentOutOfRangeException(nameof(animation), animation, null),
    };

    /// <summary>Linhas das folhas LPC: 1 na <c>hurt</c>, 4 (uma por direção) nas outras.</summary>
    public static int StandardRows(LpcAnimation animation) => animation == LpcAnimation.Hurt ? 1 : 4;

    /// <summary>A folha que a animação lê.</summary>
    public static LpcAnimation SheetFor(CharacterAnimation animation) => animation switch
    {
        CharacterAnimation.Idle or CharacterAnimation.Walk => LpcAnimation.Walk,
        CharacterAnimation.Hurt or CharacterAnimation.Die => LpcAnimation.Hurt,
        CharacterAnimation.Slash => LpcAnimation.Slash,
        CharacterAnimation.Thrust => LpcAnimation.Thrust,
        CharacterAnimation.Shoot => LpcAnimation.Shoot,
        CharacterAnimation.Spellcast => LpcAnimation.Spellcast,
        CharacterAnimation.Sit => LpcAnimation.Sit,
        _ => throw new ArgumentOutOfRangeException(nameof(animation), animation, null),
    };

    /// <summary>Se a animação toca uma vez (ataques, skill e reação ao dano).</summary>
    public static bool IsOneShot(CharacterAnimation animation) =>
        animation is CharacterAnimation.Hurt
            or CharacterAnimation.Slash
            or CharacterAnimation.Thrust
            or CharacterAnimation.Shoot
            or CharacterAnimation.Spellcast;

    /// <summary>Se é animação de ataque ou de skill.</summary>
    public static bool IsAttack(CharacterAnimation animation) =>
        animation is CharacterAnimation.Slash
            or CharacterAnimation.Thrust
            or CharacterAnimation.Shoot
            or CharacterAnimation.Spellcast;

    /// <summary>
    /// Duração de uma animação que toca uma vez, em milissegundos; <c>null</c>
    /// nas que não terminam (parado, andar, sentado e morte, que para no último quadro).
    /// </summary>
    public static int? DurationMs(CharacterAnimation animation) => animation switch
    {
        CharacterAnimation.Hurt => HurtReactionFrames * HurtFrameMs,
        CharacterAnimation.Slash or CharacterAnimation.Thrust or CharacterAnimation.Shoot or CharacterAnimation.Spellcast =>
            StandardFrames(SheetFor(animation)) * AttackFrameMs,
        _ => null,
    };

    /// <summary>
    /// A animação de repouso: andar se <paramref name="moving"/>; senão sentado
    /// se <paramref name="seated"/>; senão parado. Andar ganha de sentado, para a
    /// previsão de movimento do cliente não deslizar o boneco sentado antes de a
    /// placa da loja sair.
    /// </summary>
    /// <param name="moving">Se o boneco está andando.</param>
    /// <param name="seated">Se o boneco está sentado (dono de loja aberta).</param>
    public static CharacterAnimation Resting(bool moving, bool seated) =>
        moving ? CharacterAnimation.Walk : seated ? CharacterAnimation.Sit : CharacterAnimation.Idle;
}
