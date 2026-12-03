using Valdren.Shared.Messages;

namespace Valdren.Shared;

/// <summary>
/// Texto em pt-BR mostrado ao jogador para cada <see cref="RejectReason"/>.
/// PROVISÓRIO: textos de interface (não de jogo), reunidos aqui para a
/// redação ser trocada num só lugar e para o teste garantir que todo motivo
/// tem texto. Ver a tabela de valores provisórios em
/// <c>docs/tecnico/personagens.md</c> e <c>docs/tecnico/contas.md</c>.
/// </summary>
public static class RejectReasonTexts
{
    /// <summary>Recusa por versão do protocolo diferente da do servidor.</summary>
    public const string VersionMismatch = "A versão do jogo é diferente da do servidor. Atualize o cliente.";

    /// <summary>Recusa por nome de personagem inválido.</summary>
    public const string InvalidName = "Nome de personagem inválido. Use de 3 a 16 letras ou números.";

    /// <summary>Recusa por nome de personagem já em uso.</summary>
    public const string NameInUse = "Esse nome de personagem já está em uso.";

    /// <summary>A conta já tem o máximo de personagens.</summary>
    public const string CharacterLimitReached = "Essa conta já tem o máximo de personagens.";

    /// <summary>Classe de personagem que não existe.</summary>
    public const string InvalidClass = "Classe inválida.";

    /// <summary>O personagem já está dentro do jogo em outra conexão.</summary>
    public const string CharacterInUse = "Esse personagem já está no jogo.";

    /// <summary>Personagem inexistente ou de outra conta.</summary>
    public const string CharacterNotFound = "Personagem não encontrado.";

    /// <summary>O nome de confirmação do apagar não confere com o do personagem.</summary>
    public const string DeleteConfirmationMismatch = "O nome digitado não confere com o do personagem.";

    /// <summary>Aparência da criação inexistente ou incompleta.</summary>
    public const string InvalidAppearance = "Aparência inválida.";

    /// <summary>Usuário ou senha inválidos (inclusive usuário inexistente).</summary>
    public const string InvalidCredentials = "Usuário ou senha inválidos.";

    /// <summary>Criação de conta com usuário que já existe.</summary>
    public const string UsernameTaken = "Esse usuário já existe. Escolha outro.";

    /// <summary>A conta já está dentro do jogo em outra conexão.</summary>
    public const string AccountInUse = "Essa conta já está conectada.";

    /// <summary>Senhas erradas demais na mesma conexão.</summary>
    public const string TooManyAttempts = "Muitas tentativas. Tente de novo mais tarde.";

    /// <summary>Recusa sem motivo conhecido (e qualquer valor fora do enum).</summary>
    public const string Unknown = "O servidor recusou a entrada.";

    /// <summary>
    /// Texto do motivo; valor sem texto explícito (fora do enum) cai no texto
    /// de <see cref="RejectReason.Unknown"/>.
    /// </summary>
    public static string For(RejectReason reason) => TryGet(reason, out var text) ? text : Unknown;

    /// <summary>
    /// Devolve <c>true</c> só para os motivos com texto explícito (todos os
    /// valores do enum); para valor fora do enum devolve <c>false</c>.
    /// </summary>
    public static bool TryGet(RejectReason reason, out string text)
    {
        string? found = reason switch
        {
            RejectReason.Unknown => Unknown,
            RejectReason.VersionMismatch => VersionMismatch,
            RejectReason.InvalidName => InvalidName,
            RejectReason.NameInUse => NameInUse,
            RejectReason.UsernameTaken => UsernameTaken,
            RejectReason.InvalidCredentials => InvalidCredentials,
            RejectReason.AccountInUse => AccountInUse,
            RejectReason.TooManyAttempts => TooManyAttempts,
            RejectReason.CharacterLimitReached => CharacterLimitReached,
            RejectReason.InvalidClass => InvalidClass,
            RejectReason.CharacterInUse => CharacterInUse,
            RejectReason.CharacterNotFound => CharacterNotFound,
            RejectReason.DeleteConfirmationMismatch => DeleteConfirmationMismatch,
            RejectReason.InvalidAppearance => InvalidAppearance,
            _ => null,
        };

        text = found ?? string.Empty;
        return found is not null;
    }
}
