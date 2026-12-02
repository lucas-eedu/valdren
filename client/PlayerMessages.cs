using Valdren.Shared;
using Valdren.Shared.Messages;

namespace Valdren.Client;

/// <summary>
/// Textos de interface mostrados ao jogador, PROVISÓRIOS e reunidos aqui para
/// a redação ser trocada num só lugar. São avisos técnicos, não texto de jogo
/// (os de personagem estão em <c>docs/tecnico/personagens.md</c>; a 2.4 refaz as telas).
/// </summary>
public static class PlayerMessages
{
    /// <summary>Recusa por versão do protocolo diferente da do servidor.</summary>
    public const string RejectVersionMismatch =
        "A versão do jogo é diferente da do servidor. Atualize o cliente.";

    /// <summary>Recusa por nome de personagem inválido.</summary>
    public const string RejectInvalidName = "Nome de personagem inválido. Use de 3 a 16 letras ou números.";

    /// <summary>Recusa por nome de personagem já em uso.</summary>
    public const string RejectNameInUse = "Esse nome de personagem já está em uso.";

    /// <summary>A conta já tem o máximo de personagens.</summary>
    public const string RejectCharacterLimitReached = "Essa conta já tem o máximo de personagens.";

    /// <summary>Classe de personagem que não existe.</summary>
    public const string RejectInvalidClass = "Classe inválida.";

    /// <summary>O personagem já está dentro do jogo em outra conexão.</summary>
    public const string RejectCharacterInUse = "Esse personagem já está no jogo.";

    /// <summary>Personagem inexistente ou de outra conta.</summary>
    public const string RejectCharacterNotFound = "Personagem não encontrado.";

    /// <summary>Usuário ou senha inválidos (inclusive usuário inexistente).</summary>
    public const string RejectInvalidCredentials = "Usuário ou senha inválidos.";

    /// <summary>Criação de conta com usuário que já existe.</summary>
    public const string RejectUsernameTaken = "Esse usuário já existe. Escolha outro.";

    /// <summary>A conta já está dentro do jogo em outra conexão.</summary>
    public const string RejectAccountInUse = "Essa conta já está conectada.";

    /// <summary>Senhas erradas demais na mesma conexão.</summary>
    public const string RejectTooManyAttempts = "Muitas tentativas. Tente de novo mais tarde.";

    /// <summary>Recusa sem motivo conhecido.</summary>
    public const string RejectUnknown = "O servidor recusou a entrada.";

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

    /// <summary>Texto de cada motivo de recusa do servidor.</summary>
    public static string ForReject(RejectReason reason) => reason switch
    {
        RejectReason.VersionMismatch => RejectVersionMismatch,
        RejectReason.InvalidName => RejectInvalidName,
        RejectReason.NameInUse => RejectNameInUse,
        RejectReason.UsernameTaken => RejectUsernameTaken,
        RejectReason.InvalidCredentials => RejectInvalidCredentials,
        RejectReason.AccountInUse => RejectAccountInUse,
        RejectReason.TooManyAttempts => RejectTooManyAttempts,
        RejectReason.CharacterLimitReached => RejectCharacterLimitReached,
        RejectReason.InvalidClass => RejectInvalidClass,
        RejectReason.CharacterInUse => RejectCharacterInUse,
        RejectReason.CharacterNotFound => RejectCharacterNotFound,
        _ => RejectUnknown,
    };
}
