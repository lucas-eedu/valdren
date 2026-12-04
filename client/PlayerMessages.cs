using Valdren.Shared;

namespace Valdren.Client;

/// <summary>
/// Textos de interface mostrados ao jogador, PROVISÓRIOS e reunidos aqui para
/// a redação ser trocada num só lugar. São avisos técnicos, não texto de jogo.
/// Os textos de recusa do servidor ficam em <see cref="RejectReasonTexts"/>
/// (em <c>Valdren.Shared</c>, com teste); a tabela dos provisórios está em
/// <c>docs/tecnico/personagens.md</c> e, para os textos da interface de
/// combate (HUD, quadro do alvo e tela de morte), em
/// <c>docs/design/2026-12-02-valores-provisorios-interface-de-combate.md</c>.
/// Os textos das telas de itens ficam em <c>Valdren.Shared.Items.ItemTexts</c>
/// e <c>ItemTooltip</c>; os títulos das janelas, aqui (ver
/// <c>docs/design/2026-12-02-valores-provisorios-telas-de-itens.md</c>).
/// Os textos da tela de entrada (login e criação de conta) estão resumidos em
/// <c>docs/design/2026-12-03-valores-provisorios-login-e-conta.md</c>; as dicas
/// ao vivo da criação ficam em <c>Valdren.Shared.AccountFormTexts</c>. Os textos
/// da seleção de personagem estão resumidos em
/// <c>docs/design/2026-12-03-valores-provisorios-selecao-de-personagem.md</c>, e
/// os da criação de personagem, em
/// <c>docs/design/2026-12-03-valores-provisorios-criacao-de-personagem.md</c>
/// (os rótulos dos atributos e o retorno do nome ficam em
/// <c>Valdren.Shared.Interface.ClassOverview</c> e <c>CharacterNameFeedback</c>).
/// </summary>
public static class PlayerMessages
{
    /// <summary>
    /// PROVISÓRIO: não foi possível conectar ao servidor. Sem endereço, porta
    /// nem detalhe técnico (o detalhe vai só para o log).
    /// </summary>
    public const string ConnectFailed =
        "Não foi possível conectar ao servidor. Ele pode estar fora do ar. Tente de novo em instantes.";

    /// <summary>
    /// PROVISÓRIO: a conta foi criada; a conexão é fechada e o login volta com
    /// o usuário preenchido e a senha vazia.
    /// </summary>
    public const string AccountCreated = "Conta criada. Digite a senha para entrar.";

    /// <summary>A conexão caiu durante o jogo.</summary>
    public const string ConnectionLost = "A conexão com o servidor caiu.";

    /// <summary>Porta fora de 1 a 65535 ou não numérica.</summary>
    public const string InvalidPort = "Porta inválida. Use um número de 1 a 65535.";

    /// <summary>Endereço do servidor vazio.</summary>
    public const string EmptyServer = "Informe o endereço do servidor.";

    /// <summary>Usuário que não passa nas regras, detectado antes de conectar.</summary>
    public static readonly string InvalidUsername =
        $"Usuário inválido. Use de {AccountRules.UsernameMinLength} a {AccountRules.UsernameMaxLength} letras, números ou _.";

    /// <summary>Senha que não passa nas regras, detectada antes de conectar.</summary>
    public static readonly string InvalidPassword =
        $"Senha inválida. Use de {AccountRules.PasswordMinLength} a {AccountRules.PasswordMaxLength} caracteres.";

    /// <summary>A zona indicada pelo servidor não pôde ser carregada.</summary>
    public const string ZoneLoadFailed = "Não foi possível carregar a zona.";

    /// <summary>PROVISÓRIO: aviso enquanto a conexão é aberta.</summary>
    public const string Connecting = "Conectando…";

    /// <summary>Tela de carregamento da troca de zona.</summary>
    public const string LoadingZone = "Carregando a zona...";

    /// <summary>
    /// PROVISÓRIO: os dados do jogo embutidos (<c>data/*.json</c>) não passaram
    /// na validação; a criação de personagem fica desabilitada.
    /// </summary>
    public const string GameDataUnavailable = "Não foi possível ler os dados do jogo.";

    /// <summary>Aviso curto enquanto um pedido de personagem está em curso.</summary>
    public const string Waiting = "Aguarde...";

    /// <summary>Lista de personagens vazia.</summary>
    public const string NoCharacters = "Esta conta ainda não tem personagens. Crie o primeiro.";

    /// <summary>A conta chegou ao limite de personagens (Criar personagem desabilitado).</summary>
    public static readonly string CharacterLimitInList =
        $"Limite de {CharacterNameRules.MaxCharactersPerAccount} personagens por conta atingido.";

    /// <summary>PROVISÓRIO: título da coluna de cartões da seleção.</summary>
    public const string CharactersTitle = "Personagens";

    /// <summary>PROVISÓRIO: aviso da seleção enquanto a lista não chega.</summary>
    public const string LoadingCharacters = "Carregando personagens…";

    /// <summary>PROVISÓRIO: segunda linha do cartão vazio, abaixo do "+".</summary>
    public const string FreeSlot = "Vaga livre";

    /// <summary>PROVISÓRIO: texto abaixo do "+" grande da conta sem personagens.</summary>
    public const string CreateCharacter = "Criar personagem";

    /// <summary>PROVISÓRIO: botão principal da seleção.</summary>
    public const string EnterWorld = "Entrar no mundo";

    /// <summary>PROVISÓRIO: botão de criar na seleção.</summary>
    public const string CreateButton = "Criar";

    /// <summary>PROVISÓRIO: botão de apagar na seleção e no diálogo.</summary>
    public const string DeleteButton = "Apagar";

    /// <summary>PROVISÓRIO: botão de cancelar o diálogo de apagar.</summary>
    public const string CancelButton = "Cancelar";

    /// <summary>PROVISÓRIO: botão que fecha a conexão e volta ao login.</summary>
    public const string BackToLogin = "Voltar ao login";

    /// <summary>PROVISÓRIO: título do diálogo de apagar.</summary>
    public const string DeleteTitle = "Apagar personagem";

    /// <summary>PROVISÓRIO: segunda linha do cartão de personagem, "Nível N · Classe".</summary>
    public static string LevelAndClass(int level, string className) => $"Nível {level} · {className}";

    /// <summary>PROVISÓRIO: texto do diálogo de apagar.</summary>
    public static string DeleteConfirmText(string name) =>
        $"Apagar {name} para sempre? Isto não tem volta. Digite o nome do personagem para confirmar.";

    /// <summary>PROVISÓRIO: aviso depois de apagar o personagem.</summary>
    public static string CharacterDeleted(string name) => $"{name} foi apagado.";

    /// <summary>PROVISÓRIO: título da tela de criação de personagem.</summary>
    public const string CreateTitle = "Criar personagem";

    /// <summary>PROVISÓRIO: rótulo do campo do nome na criação.</summary>
    public const string NameLabel = "Nome";

    /// <summary>PROVISÓRIO: botão de voltar da criação à seleção.</summary>
    public const string BackButton = "Voltar";

    /// <summary>PROVISÓRIO: título dos atributos no painel da classe.</summary>
    public const string ClassStatsTitle = "Atributos no nível 1";

    /// <summary>PROVISÓRIO: título das skills iniciais no painel da classe.</summary>
    public const string StartingSkillsTitle = "Skill inicial (já vem aprendida, no espaço 1 da barra)";

    /// <summary>PROVISÓRIO: linha da arma no painel da classe.</summary>
    public static string WeaponLine(string weapon) => $"Arma: {weapon}";

    /// <summary>PROVISÓRIO: rótulo da opção de gênero na criação.</summary>
    public const string GenderLabel = "Gênero";

    /// <summary>PROVISÓRIO: rótulo da opção de tom de pele na criação.</summary>
    public const string SkinToneLabel = "Tom de pele";

    /// <summary>PROVISÓRIO: rótulo da opção de penteado na criação.</summary>
    public const string HairstyleLabel = "Penteado";

    /// <summary>PROVISÓRIO: rótulo da opção de cor do cabelo na criação.</summary>
    public const string HairColorLabel = "Cor do cabelo";

    /// <summary>PROVISÓRIO: botão que sorteia a aparência.</summary>
    public const string RandomLookButton = "Aleatório";

    /// <summary>
    /// PROVISÓRIO: aviso da criação quando a aparência escolhida não é válida;
    /// ela volta ao padrão e o pedido não é enviado.
    /// </summary>
    public const string AppearanceReset = "Aparência inválida: voltou ao padrão. Confira e toque em Criar de novo.";

    /// <summary>PROVISÓRIO: seta para a opção ou a direção anterior.</summary>
    public const string PreviousArrow = "‹";

    /// <summary>PROVISÓRIO: seta para a opção ou a direção seguinte.</summary>
    public const string NextArrow = "›";

    /// <summary>PROVISÓRIO: título da tela de morte.</summary>
    public const string DeathTitle = "Você morreu.";

    /// <summary>PROVISÓRIO: botão da tela de morte, que envia o pedido de renascer.</summary>
    public const string RespawnButton = "Renascer na Vila de Tharn";

    /// <summary>PROVISÓRIO: experiência perdida na morte.</summary>
    public static string ExperienceLost(long amount) => $"Experiência perdida: {amount}.";

    /// <summary>PROVISÓRIO: aviso de subida de nível do próprio jogador.</summary>
    public static string LevelReached(int level) => $"Você alcançou o nível {level}.";

    /// <summary>PROVISÓRIO: rótulo acima do monstro, "Nome — Nv. N".</summary>
    public static string NameWithLevel(string name, int level) => $"{name} — Nv. {level}";

    /// <summary>PROVISÓRIO: segunda linha do quadro do alvo.</summary>
    public static string TargetLevel(int level) => $"Nível {level}";

    /// <summary>PROVISÓRIO: nível do próprio jogador no HUD.</summary>
    public static string PlayerLevel(int level) => $"Nível {level}";

    /// <summary>PROVISÓRIO: texto da barra de vida.</summary>
    public static string HpBar(long current, long max) => $"Vida {current} / {max}";

    /// <summary>PROVISÓRIO: texto da barra de mana.</summary>
    public static string MpBar(long current, long max) => $"Mana {current} / {max}";

    /// <summary>PROVISÓRIO: texto da barra de experiência do nível.</summary>
    public static string ExperienceBar(long current, long max) => $"Experiência {current} / {max}";

    /// <summary>PROVISÓRIO: texto da barra de experiência no nível 30 (teto).</summary>
    public const string ExperienceMax = "Experiência máxima";

    /// <summary>PROVISÓRIO: título da janela de inventário.</summary>
    public const string InventoryTitle = "Inventário";

    /// <summary>PROVISÓRIO: título da janela de equipamento.</summary>
    public const string EquipmentTitle = "Equipamento";

    /// <summary>PROVISÓRIO: título do painel de atributos da janela de equipamento.</summary>
    public const string AttributesTitle = "Atributos";
}
