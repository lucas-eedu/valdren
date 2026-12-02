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
[MemoryPackUnion(100, typeof(ServerWelcome))]
[MemoryPackUnion(101, typeof(ServerReject))]
[MemoryPackUnion(102, typeof(EntitySpawned))]
[MemoryPackUnion(103, typeof(EntityMoved))]
[MemoryPackUnion(104, typeof(EntityDespawned))]
[MemoryPackUnion(105, typeof(ZoneChange))]
[MemoryPackUnion(106, typeof(AccountResult))]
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

    /// <summary>Nome de personagem inválido.</summary>
    InvalidName = 2,

    /// <summary>Nome de personagem já em uso por outro jogador conectado.</summary>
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
/// Resposta do servidor recusando o cliente.
/// </summary>
/// <param name="Reason">Código do motivo da recusa.</param>
/// <param name="Detail">Texto opcional com detalhes técnicos.</param>
[MemoryPackable]
public sealed partial record ServerReject(RejectReason Reason, string? Detail = null) : IServerMessage;

/// <summary>
/// Uma entidade apareceu na área do jogador.
/// </summary>
/// <param name="EntityId">Id da entidade.</param>
/// <param name="Name">Nome exibido da entidade.</param>
/// <param name="X">Coluna do tile.</param>
/// <param name="Y">Linha do tile.</param>
[MemoryPackable]
public sealed partial record EntitySpawned(int EntityId, string Name, int X, int Y) : IServerMessage;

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
