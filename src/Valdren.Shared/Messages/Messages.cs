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
[MemoryPackUnion(100, typeof(ServerWelcome))]
[MemoryPackUnion(101, typeof(ServerReject))]
[MemoryPackUnion(102, typeof(EntitySpawned))]
[MemoryPackUnion(103, typeof(EntityMoved))]
[MemoryPackUnion(104, typeof(EntityDespawned))]
[MemoryPackUnion(105, typeof(ZoneChange))]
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
/// Primeira mensagem do cliente: versão do protocolo e nome do personagem.
/// </summary>
/// <param name="ProtocolVersion">Versão do protocolo do cliente.</param>
/// <param name="CharacterName">Nome do personagem pedido.</param>
[MemoryPackable]
public sealed partial record ClientHello(int ProtocolVersion, string CharacterName) : IClientMessage;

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
}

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
