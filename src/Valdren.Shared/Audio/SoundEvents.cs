namespace Valdren.Shared.Audio;

/// <summary>
/// Ids dos eventos de som (#273), as chaves de <c>efeitos</c> em
/// <c>data/sons.json</c>. Os arquivos de cada evento vêm dos dados; aqui só
/// ficam os nomes, para o código e o <see cref="SoundDataParser"/> conferirem
/// que todo evento tem som.
/// </summary>
public static class SoundEvents
{
    /// <summary>Golpe de corte (espada).</summary>
    public const string SlashHit = "golpe-corte";

    /// <summary>Golpe de impacto (maça, escudo, sem arma).</summary>
    public const string ImpactHit = "golpe-impacto";

    /// <summary>Flecha ou golpe de perfuração.</summary>
    public const string Arrow = "flecha";

    /// <summary>Lançar uma magia.</summary>
    public const string MagicCast = "magia-lancar";

    /// <summary>Magia acertando o alvo.</summary>
    public const string MagicHit = "magia-acertar";

    /// <summary>Cura.</summary>
    public const string Heal = "cura";

    /// <summary>O próprio jogador acertou um golpe físico.</summary>
    public const string TargetHit = "acerto-alvo";

    /// <summary>O próprio jogador levou dano.</summary>
    public const string DamageTaken = "dano-levado";

    /// <summary>Morte de monstro.</summary>
    public const string MonsterDeath = "morte-monstro";

    /// <summary>Morte de jogador.</summary>
    public const string PlayerDeath = "morte-jogador";

    /// <summary>Loot recolhido.</summary>
    public const string Loot = "loot";

    /// <summary>Ouro recolhido.</summary>
    public const string Gold = "ouro";

    /// <summary>Subida de nível.</summary>
    public const string LevelUp = "subir-nivel";

    /// <summary>Missão aceita.</summary>
    public const string QuestAccepted = "missao-aceita";

    /// <summary>Missão concluída.</summary>
    public const string QuestCompleted = "missao-concluida";

    /// <summary>Troca entre jogadores concluída.</summary>
    public const string TradeCompleted = "troca-concluida";

    /// <summary>Negócio feito numa loja de jogador.</summary>
    public const string ShopDeal = "negocio-loja";

    /// <summary>Passo do próprio jogador.</summary>
    public const string Step = "passo";

    /// <summary>Clique de botão.</summary>
    public const string Click = "interface-clique";

    /// <summary>Janela abrindo.</summary>
    public const string WindowOpen = "janela-abrir";

    /// <summary>Janela fechando.</summary>
    public const string WindowClose = "janela-fechar";

    /// <summary>Erro ou ação recusada.</summary>
    public const string Error = "erro";

    /// <summary>Todos os eventos, na ordem da issue.</summary>
    public static IReadOnlyList<string> All { get; } =
    [
        SlashHit, ImpactHit, Arrow, MagicCast, MagicHit, Heal, TargetHit, DamageTaken,
        MonsterDeath, PlayerDeath, Loot, Gold, LevelUp, QuestAccepted, QuestCompleted,
        TradeCompleted, ShopDeal, Step, Click, WindowOpen, WindowClose, Error,
    ];
}
