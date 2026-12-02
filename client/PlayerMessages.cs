using Valdren.Shared;

namespace Valdren.Client;

/// <summary>
/// Textos de interface mostrados ao jogador, PROVISÓRIOS e reunidos aqui para
/// a redação ser trocada num só lugar. São avisos técnicos, não texto de jogo.
/// Os textos de recusa do servidor ficam em <see cref="RejectReasonTexts"/>
/// (em <c>Valdren.Shared</c>, com teste); a tabela dos provisórios está em
/// <c>docs/tecnico/personagens.md</c>.
/// </summary>
public static class PlayerMessages
{
    /// <summary>Não foi possível conectar ao servidor.</summary>
    public const string ConnectFailed =
        "Não foi possível conectar ao servidor. Confira o endereço e a porta.";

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

    /// <summary>Aviso enquanto a conexão é aberta.</summary>
    public const string Connecting = "Conectando...";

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

    /// <summary>Nome de personagem que não passa nas regras, detectado antes de enviar.</summary>
    public static readonly string InvalidCharacterName =
        $"Nome inválido. Use de {CharacterNameRules.MinLength} a {CharacterNameRules.MaxLength} letras ou números.";

    /// <summary>Linha da lista de personagens: "Nome — Classe — Nível N — Zona".</summary>
    public static string CharacterLine(string name, string className, int level, string zoneName) =>
        $"{name} — {className} — Nível {level} — {zoneName}";

    /// <summary>Texto do botão de cada classe na criação: "Classe — Papel — Arma".</summary>
    public static string ClassOption(string className, string role, string weapon) =>
        $"{className} — {role} — {weapon}";
}
