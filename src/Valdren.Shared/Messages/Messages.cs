using System.Text;
using MemoryPack;

namespace Valdren.Shared.Messages;

/// <summary>
/// Base de todas as mensagens do protocolo. A união do MemoryPack grava a tag
/// do tipo antes do conteúdo; as tags são fixas e não podem mudar nem ser
/// reaproveitadas, senão o formato quebra entre versões.
/// </summary>
[MemoryPackable]
[MemoryPackUnion(0, typeof(ClientHello))]
[MemoryPackUnion(1, typeof(MoveIntent))]
[MemoryPackUnion(2, typeof(CreateAccountRequest))]
[MemoryPackUnion(3, typeof(LoginRequest))]
[MemoryPackUnion(4, typeof(ListCharactersRequest))]
[MemoryPackUnion(5, typeof(CreateCharacterRequest))]
[MemoryPackUnion(6, typeof(EnterWorldRequest))]
[MemoryPackUnion(7, typeof(SelectTarget))]
[MemoryPackUnion(8, typeof(ClearTarget))]
[MemoryPackUnion(9, typeof(RespawnRequest))]
[MemoryPackUnion(100, typeof(ServerWelcome))]
[MemoryPackUnion(101, typeof(ServerReject))]
[MemoryPackUnion(102, typeof(EntitySpawned))]
[MemoryPackUnion(103, typeof(EntityMoved))]
[MemoryPackUnion(104, typeof(EntityDespawned))]
[MemoryPackUnion(105, typeof(ZoneChange))]
[MemoryPackUnion(106, typeof(AccountResult))]
[MemoryPackUnion(107, typeof(CharacterList))]
[MemoryPackUnion(108, typeof(CharacterResult))]
[MemoryPackUnion(109, typeof(PlayerStatus))]
[MemoryPackUnion(110, typeof(EntityDamaged))]
[MemoryPackUnion(111, typeof(ExperienceGained))]
[MemoryPackUnion(112, typeof(EntityLevelUp))]
[MemoryPackUnion(113, typeof(EntityDied))]
[MemoryPackUnion(114, typeof(ExperienceLost))]
public partial interface IMessage
{
}

/// <summary>Mensagem enviada do cliente para o servidor.</summary>
public interface IClientMessage : IMessage
{
}

/// <summary>Mensagem enviada do servidor para o cliente.</summary>
public interface IServerMessage : IMessage
{
}

/// <summary>
/// Primeira mensagem do cliente: só a versão do protocolo. Depois dela vem
/// <see cref="CreateAccountRequest"/> ou <see cref="LoginRequest"/>.
/// </summary>
/// <param name="ProtocolVersion">Versão do protocolo do cliente.</param>
[MemoryPackable]
public sealed partial record ClientHello(int ProtocolVersion) : IClientMessage;

/// <summary>
/// Pedido de criação de conta. Criar a conta não entra no jogo: o cliente
/// manda o <see cref="LoginRequest"/> em seguida. A senha nunca aparece no
/// <see cref="object.ToString"/> (impressa como <c>***</c>).
/// </summary>
/// <param name="Username">Usuário pedido, como o jogador digitou.</param>
/// <param name="Password">Senha, em texto puro (a conexão ainda não é cifrada).</param>
[MemoryPackable]
public sealed partial record CreateAccountRequest(string Username, string Password) : IClientMessage
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Username = ").Append(Username).Append(", Password = ***");
        return true;
    }
}

/// <summary>
/// Pedido de entrada com usuário e senha. A senha nunca aparece no
/// <see cref="object.ToString"/> (impressa como <c>***</c>).
/// </summary>
/// <param name="Username">Usuário, como o jogador digitou.</param>
/// <param name="Password">Senha, em texto puro (a conexão ainda não é cifrada).</param>
[MemoryPackable]
public sealed partial record LoginRequest(string Username, string Password) : IClientMessage
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Username = ").Append(Username).Append(", Password = ***");
        return true;
    }
}

/// <summary>
/// Intenção de movimento do jogador: uma das 8 direções ou parar.
/// </summary>
/// <param name="Direction">Direção pedida; <see cref="Messages.Direction.None"/> para parar.</param>
[MemoryPackable]
public sealed partial record MoveIntent(Direction Direction) : IClientMessage;

/// <summary>
/// Resposta do servidor aceitando o cliente.
/// </summary>
/// <param name="EntityId">Id da entidade do próprio jogador.</param>
/// <param name="ZoneId">
/// Id da zona em que o jogador entrou: o nome do arquivo da zona sem extensão
/// (por exemplo <c>vila-de-tharn</c> para <c>data/zones/vila-de-tharn.tmj</c>),
/// a mesma convenção de <c>destino_zona</c>. Quem recebe confere o formato
/// (<c>^[a-z0-9-]+$</c>) antes de usar.
/// </param>
[MemoryPackable]
public sealed partial record ServerWelcome(int EntityId, string ZoneId) : IServerMessage;

/// <summary>
/// Código do motivo de uma recusa do servidor. O texto mostrado ao jogador
/// não é definido aqui.
/// </summary>
public enum RejectReason : byte
{
    /// <summary>Motivo não especificado.</summary>
    Unknown = 0,

    /// <summary>Versão do protocolo do cliente diferente da do servidor.</summary>
    VersionMismatch = 1,

    /// <summary>Nome de personagem fora das regras de <c>CharacterNameRules</c>.</summary>
    InvalidName = 2,

    /// <summary>
    /// Nome de personagem já em uso por outro personagem do servidor (sem
    /// diferença de caixa), de qualquer conta.
    /// </summary>
    NameInUse = 3,

    /// <summary>Criação de conta com um usuário que já existe (sem diferença de caixa).</summary>
    UsernameTaken = 4,

    /// <summary>
    /// Usuário ou senha inválidos: formato fora das regras, usuário inexistente
    /// ou senha errada, tudo com o mesmo código.
    /// </summary>
    InvalidCredentials = 5,

    /// <summary>A conta já está dentro do jogo em outra conexão.</summary>
    AccountInUse = 6,

    /// <summary>Senhas erradas demais na mesma conexão.</summary>
    TooManyAttempts = 7,

    /// <summary>A conta já tem o máximo de personagens.</summary>
    CharacterLimitReached = 8,

    /// <summary>Classe de personagem que não existe.</summary>
    InvalidClass = 9,

    /// <summary>O personagem já está dentro do jogo em outra sessão.</summary>
    CharacterInUse = 10,

    /// <summary>Personagem inexistente ou de outra conta.</summary>
    CharacterNotFound = 11,
}

/// <summary>Operação de conta a que um <see cref="AccountResult"/> responde.</summary>
public enum AccountOperation : byte
{
    /// <summary>Criação de conta (<see cref="CreateAccountRequest"/>).</summary>
    CreateAccount = 0,

    /// <summary>Entrada com usuário e senha (<see cref="LoginRequest"/>).</summary>
    Login = 1,
}

/// <summary>
/// Resposta do servidor a um pedido de conta.
/// </summary>
/// <param name="Operation">Operação respondida.</param>
/// <param name="Success">Se deu certo.</param>
/// <param name="Reason">
/// Motivo da falha; <see cref="RejectReason.Unknown"/> no sucesso ou em erro
/// interno do servidor.
/// </param>
[MemoryPackable]
public sealed partial record AccountResult(AccountOperation Operation, bool Success, RejectReason Reason) : IServerMessage;

/// <summary>
/// Pedido da lista de personagens da conta, depois do login aceito. A resposta
/// é um <see cref="CharacterList"/>.
/// </summary>
[MemoryPackable]
public sealed partial record ListCharactersRequest : IClientMessage;

/// <summary>
/// Pedido de criação de personagem na conta. A resposta é um
/// <see cref="CharacterResult"/> de <see cref="CharacterOperation.Create"/>;
/// criar não entra no mundo.
/// </summary>
/// <param name="Name">Nome pedido (regras de <c>CharacterNameRules</c>).</param>
/// <param name="ClassId">Id da classe (de <c>data/classes.json</c>).</param>
[MemoryPackable]
public sealed partial record CreateCharacterRequest(string Name, string ClassId) : IClientMessage;

/// <summary>
/// Pedido de entrada no mundo com um personagem da conta. A resposta é um
/// <see cref="CharacterResult"/> de <see cref="CharacterOperation.Enter"/> e,
/// se aceito, o <see cref="ServerWelcome"/> e os <see cref="EntitySpawned"/>.
/// </summary>
/// <param name="Name">Nome do personagem (sem diferença de caixa).</param>
[MemoryPackable]
public sealed partial record EnterWorldRequest(string Name) : IClientMessage;

/// <summary>
/// Resumo de um personagem na <see cref="CharacterList"/>. Não é uma
/// mensagem: não entra na união.
/// </summary>
/// <param name="Name">Nome do personagem, como foi criado.</param>
/// <param name="ClassId">Id da classe.</param>
/// <param name="Level">Nível.</param>
/// <param name="ZoneId">Id da zona em que o personagem está salvo.</param>
[MemoryPackable]
public sealed partial record CharacterSummary(string Name, string ClassId, int Level, string ZoneId);

/// <summary>
/// Personagens da conta, na ordem de criação, em resposta ao
/// <see cref="ListCharactersRequest"/>.
/// </summary>
/// <param name="Characters">Resumos; vazio se a conta não tem personagem.</param>
[MemoryPackable]
public sealed partial record CharacterList(CharacterSummary[] Characters) : IServerMessage
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Characters = [").AppendJoin<CharacterSummary>(", ", Characters ?? []).Append(']');
        return true;
    }
}

/// <summary>Operação de personagem a que um <see cref="CharacterResult"/> responde.</summary>
public enum CharacterOperation : byte
{
    /// <summary>Criação de personagem (<see cref="CreateCharacterRequest"/>).</summary>
    Create = 0,

    /// <summary>Entrada no mundo (<see cref="EnterWorldRequest"/>).</summary>
    Enter = 1,
}

/// <summary>Resposta do servidor a um pedido de personagem.</summary>
/// <param name="Operation">Operação respondida.</param>
/// <param name="Success">Se deu certo.</param>
/// <param name="Reason">
/// Motivo da falha; <see cref="RejectReason.Unknown"/> no sucesso ou em erro
/// interno do servidor.
/// </param>
[MemoryPackable]
public sealed partial record CharacterResult(CharacterOperation Operation, bool Success, RejectReason Reason) : IServerMessage;

/// <summary>
/// Resposta do servidor recusando o cliente.
/// </summary>
/// <param name="Reason">Código do motivo da recusa.</param>
/// <param name="Detail">Texto opcional com detalhes técnicos.</param>
[MemoryPackable]
public sealed partial record ServerReject(RejectReason Reason, string? Detail = null) : IServerMessage;

/// <summary>Tipo de uma entidade da zona.</summary>
public enum EntityKind : byte
{
    /// <summary>Personagem de um jogador.</summary>
    Player = 0,

    /// <summary>Monstro: pode ser atacado.</summary>
    Monster = 1,

    /// <summary>Personagem não jogador: pode ser escolhido como alvo, não atacado.</summary>
    Npc = 2,
}

/// <summary>
/// Uma entidade apareceu na área do jogador.
/// </summary>
/// <param name="EntityId">Id da entidade.</param>
/// <param name="Name">Nome exibido da entidade.</param>
/// <param name="X">Coluna do tile.</param>
/// <param name="Y">Linha do tile.</param>
/// <param name="Kind">Tipo da entidade; padrão jogador.</param>
/// <param name="Level">Nível da entidade; padrão 1.</param>
[MemoryPackable]
public sealed partial record EntitySpawned(
    int EntityId,
    string Name,
    int X,
    int Y,
    EntityKind Kind = EntityKind.Player,
    int Level = 1) : IServerMessage;

/// <summary>
/// Pedido do jogador para escolher uma entidade como alvo. Se o alvo for um
/// monstro vivo, o ataque básico acontece sozinho enquanto estiver no alcance
/// e à vista. O servidor ignora alvo inválido (inexistente, fora da área de
/// interesse, de outra zona ou o próprio jogador) sem responder.
/// </summary>
/// <param name="EntityId">Id da entidade escolhida.</param>
[MemoryPackable]
public sealed partial record SelectTarget(int EntityId) : IClientMessage;

/// <summary>Pedido do jogador para não ter mais alvo (o ataque básico para).</summary>
[MemoryPackable]
public sealed partial record ClearTarget : IClientMessage;

/// <summary>
/// Uma entidade recebeu dano. Enviado a todas as sessões que veem o tile do
/// alvo, inclusive a do atacante.
/// </summary>
/// <param name="AttackerId">Id da entidade que atacou.</param>
/// <param name="TargetId">Id da entidade atingida.</param>
/// <param name="Damage">Dano aplicado (pelo menos 1).</param>
/// <param name="TargetHpPermille">
/// Vida do alvo depois do dano, em milésimos da vida máxima (0 a 1000),
/// arredondada para cima enquanto houver vida: só a vida 0 dá 0.
/// </param>
[MemoryPackable]
public sealed partial record EntityDamaged(int AttackerId, int TargetId, int Damage, int TargetHpPermille) : IServerMessage;

/// <summary>
/// Uma entidade começou um passo para o tile indicado.
/// </summary>
/// <param name="EntityId">Id da entidade.</param>
/// <param name="X">Coluna do tile de destino.</param>
/// <param name="Y">Linha do tile de destino.</param>
/// <param name="StepDurationMs">Duração do passo, em milissegundos.</param>
[MemoryPackable]
public sealed partial record EntityMoved(int EntityId, int X, int Y, int StepDurationMs) : IServerMessage;

/// <summary>
/// Uma entidade saiu da área do jogador.
/// </summary>
/// <param name="EntityId">Id da entidade.</param>
[MemoryPackable]
public sealed partial record EntityDespawned(int EntityId) : IServerMessage;

/// <summary>
/// O jogador trocou de zona por uma saída. O id da entidade não muda (é o do
/// <see cref="ServerWelcome"/>); depois desta mensagem vêm os
/// <see cref="EntitySpawned"/> de cada entidade da nova zona, incluindo a dele.
/// </summary>
/// <param name="ZoneId">
/// Id da zona de destino, na mesma convenção do <see cref="ServerWelcome"/>
/// (<c>^[a-z0-9-]+$</c>); quem recebe confere o formato antes de usar.
/// </param>
/// <param name="X">Coluna do tile de chegada.</param>
/// <param name="Y">Linha do tile de chegada.</param>
[MemoryPackable]
public sealed partial record ZoneChange(string ZoneId, int X, int Y) : IServerMessage;

/// <summary>
/// Pedido do jogador morto para renascer no ponto de renascimento da cidade
/// da região, com vida e mana cheias. A resposta é a troca de zona
/// (<see cref="ZoneChange"/> e os <see cref="EntitySpawned"/>) seguida do
/// <see cref="PlayerStatus"/>. Jogador vivo: o servidor ignora sem responder.
/// </summary>
[MemoryPackable]
public sealed partial record RespawnRequest : IClientMessage;

/// <summary>
/// O próprio jogador ganhou experiência por um abate. Só ele recebe; o
/// <see cref="PlayerStatus"/> com a experiência nova sai no fim do mesmo passo.
/// </summary>
/// <param name="Amount">Experiência ganha, já com a redução por diferença de nível.</param>
/// <param name="SourceEntityId">Id da entidade do monstro abatido.</param>
[MemoryPackable]
public sealed partial record ExperienceGained(long Amount, int SourceEntityId) : IServerMessage;

/// <summary>
/// Uma entidade subiu de nível. Enviado a todas as sessões que veem o tile
/// dela, inclusive a própria.
/// </summary>
/// <param name="EntityId">Id da entidade.</param>
/// <param name="Level">Nível novo.</param>
[MemoryPackable]
public sealed partial record EntityLevelUp(int EntityId, int Level) : IServerMessage;

/// <summary>
/// Uma entidade de jogador morreu (vida 0): para de agir até renascer.
/// Enviado a todas as sessões que veem o tile dela, inclusive a própria; quem
/// passa a ver um jogador morto depois recebe o <see cref="EntitySpawned"/>
/// dele seguido desta mensagem.
/// </summary>
/// <param name="EntityId">Id da entidade.</param>
[MemoryPackable]
public sealed partial record EntityDied(int EntityId) : IServerMessage;

/// <summary>
/// O próprio jogador perdeu experiência ao morrer. Só ele recebe, mesmo com
/// perda 0; o <see cref="PlayerStatus"/> sai no fim do mesmo passo.
/// </summary>
/// <param name="Amount">Experiência perdida (0 ou mais).</param>
[MemoryPackable]
public sealed partial record ExperienceLost(long Amount) : IServerMessage;

/// <summary>
/// Estado do próprio personagem: nível, experiência, vida e mana e os demais
/// atributos. Enviado logo depois do <see cref="ServerWelcome"/>, na entrada,
/// e no fim de cada passo em que algo mudou: regeneração, dano de monstro,
/// ganho de experiência, subida de nível, morte e renascimento. A troca de
/// zona por saída não reenvia.
/// </summary>
/// <param name="Level">Nível.</param>
/// <param name="Experience">
/// Experiência dentro do nível atual, de 0 até a experiência para o próximo
/// nível menos 1; 0 no nível 30 (teto).
/// </param>
/// <param name="CurrentHp">Vida atual.</param>
/// <param name="MaxHp">Vida máxima.</param>
/// <param name="CurrentMp">Mana atual.</param>
/// <param name="MaxMp">Mana máxima.</param>
/// <param name="PhysicalAttack">Ataque físico.</param>
/// <param name="MagicAttack">Ataque mágico.</param>
/// <param name="PhysicalDefense">Defesa física.</param>
/// <param name="MagicDefense">Defesa mágica.</param>
/// <param name="AttackIntervalMs">Intervalo do ataque básico, em milissegundos.</param>
/// <param name="AttackRangeTiles">Alcance do ataque básico, em tiles.</param>
/// <param name="HpRegenTenths">Regeneração de vida, em décimos de ponto por segundo.</param>
/// <param name="MpRegenTenths">Regeneração de mana, em décimos de ponto por segundo.</param>
[MemoryPackable]
public sealed partial record PlayerStatus(
    int Level,
    long Experience,
    int CurrentHp,
    int MaxHp,
    int CurrentMp,
    int MaxMp,
    int PhysicalAttack,
    int MagicAttack,
    int PhysicalDefense,
    int MagicDefense,
    int AttackIntervalMs,
    int AttackRangeTiles,
    int HpRegenTenths,
    int MpRegenTenths) : IServerMessage;
