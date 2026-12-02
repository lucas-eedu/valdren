namespace Valdren.Shared;

/// <summary>
/// Dados do protocolo compartilhados entre cliente e servidor.
/// </summary>
public static class Protocol
{
    /// <summary>
    /// Versão do protocolo. O login vai checar essa versão e recusar
    /// clientes com versão diferente da do servidor. Versão 2: o
    /// <c>ServerWelcome</c> passou a levar o id textual da zona. Versão 3:
    /// nova mensagem <c>ZoneChange</c> (tag 105), para a troca de zona pelas
    /// saídas. Versão 4: contas com usuário e senha; o <c>ClientHello</c> leva
    /// só a versão, e entram <c>CreateAccountRequest</c> (tag 2),
    /// <c>LoginRequest</c> (tag 3), <c>AccountResult</c> (tag 106) e os
    /// motivos de recusa 4 a 7. Versão 5: personagens; o login aceito leva à
    /// seleção, e entram <c>ListCharactersRequest</c> (tag 4),
    /// <c>CreateCharacterRequest</c> (tag 5), <c>EnterWorldRequest</c> (tag 6),
    /// <c>CharacterList</c> (tag 107), <c>CharacterResult</c> (tag 108) e os
    /// motivos de recusa 8 a 11. Versão 6: atributos, vida e mana; entra
    /// <c>PlayerStatus</c> (tag 109), enviado ao entrar no mundo e a cada
    /// mudança de vida ou mana. Versão 7: alvo e ataque básico; o
    /// <c>EntitySpawned</c> passa a levar o tipo da entidade (jogador, monstro,
    /// NPC) e o nível, e entram <c>SelectTarget</c> (tag 7), <c>ClearTarget</c>
    /// (tag 8) e <c>EntityDamaged</c> (tag 110).
    /// </summary>
    public const int Version = 7;

    /// <summary>
    /// Tamanho máximo, em bytes, do conteúdo de um quadro (64 KiB),
    /// sem contar os 4 bytes do prefixo de tamanho.
    /// </summary>
    public const int MaxFrameLength = 65536;
}
