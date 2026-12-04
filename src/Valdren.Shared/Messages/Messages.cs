using System.Text;
using MemoryPack;
using Valdren.Shared.ActionBar;
using Valdren.Shared.Data;
using Valdren.Shared.Items;
using Valdren.Shared.Shops;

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
[MemoryPackUnion(10, typeof(UseSkill))]
[MemoryPackUnion(11, typeof(UseSkillAtPoint))]
[MemoryPackUnion(12, typeof(MoveInventoryItem))]
[MemoryPackUnion(13, typeof(EquipItem))]
[MemoryPackUnion(14, typeof(UnequipItem))]
[MemoryPackUnion(15, typeof(InteractWithEntity))]
[MemoryPackUnion(16, typeof(ChooseDialogOption))]
[MemoryPackUnion(17, typeof(AbandonQuest))]
[MemoryPackUnion(18, typeof(PartyInvite))]
[MemoryPackUnion(19, typeof(PartyInviteResponse))]
[MemoryPackUnion(20, typeof(PartyLeave))]
[MemoryPackUnion(21, typeof(PartyKick))]
[MemoryPackUnion(22, typeof(PartyPromote))]
[MemoryPackUnion(23, typeof(SendChatMessage))]
[MemoryPackUnion(24, typeof(DeleteCharacterRequest))]
[MemoryPackUnion(25, typeof(StatusRequest))]
[MemoryPackUnion(26, typeof(SetAutoLoot))]
[MemoryPackUnion(27, typeof(SetActionBarSlot))]
[MemoryPackUnion(28, typeof(MoveActionBarSlot))]
[MemoryPackUnion(29, typeof(UseItem))]
[MemoryPackUnion(30, typeof(TradeRequest))]
[MemoryPackUnion(31, typeof(TradeRequestResponse))]
[MemoryPackUnion(32, typeof(TradeSetOffer))]
[MemoryPackUnion(33, typeof(TradeConfirm))]
[MemoryPackUnion(34, typeof(TradeCancel))]
[MemoryPackUnion(35, typeof(ShopOpen))]
[MemoryPackUnion(36, typeof(ShopClose))]
[MemoryPackUnion(37, typeof(ShopView))]
[MemoryPackUnion(38, typeof(ShopDeal))]
[MemoryPackUnion(39, typeof(ForceAttack))]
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
[MemoryPackUnion(115, typeof(SkillRejected))]
[MemoryPackUnion(116, typeof(SkillUsed))]
[MemoryPackUnion(117, typeof(EntityHealed))]
[MemoryPackUnion(118, typeof(EffectApplied))]
[MemoryPackUnion(119, typeof(EffectRemoved))]
[MemoryPackUnion(120, typeof(InventoryState))]
[MemoryPackUnion(121, typeof(InventorySlotChanged))]
[MemoryPackUnion(122, typeof(EntityAppearance))]
[MemoryPackUnion(123, typeof(EquipmentRejected))]
[MemoryPackUnion(124, typeof(DialogShown))]
[MemoryPackUnion(125, typeof(DialogClosed))]
[MemoryPackUnion(126, typeof(DialogRejected))]
[MemoryPackUnion(127, typeof(SkillLearned))]
[MemoryPackUnion(128, typeof(SkillLearnRejected))]
[MemoryPackUnion(129, typeof(LearnedSkills))]
[MemoryPackUnion(130, typeof(ActiveQuests))]
[MemoryPackUnion(131, typeof(QuestAccepted))]
[MemoryPackUnion(132, typeof(QuestProgress))]
[MemoryPackUnion(133, typeof(QuestCompleted))]
[MemoryPackUnion(134, typeof(QuestAbandoned))]
[MemoryPackUnion(135, typeof(QuestRejected))]
[MemoryPackUnion(136, typeof(NpcQuestMarker))]
[MemoryPackUnion(137, typeof(GatherRejected))]
[MemoryPackUnion(138, typeof(QuestRewarded))]
[MemoryPackUnion(139, typeof(PartyInviteReceived))]
[MemoryPackUnion(140, typeof(PartyInviteAnswered))]
[MemoryPackUnion(141, typeof(PartyRejected))]
[MemoryPackUnion(142, typeof(PartyState))]
[MemoryPackUnion(143, typeof(PartyLeft))]
[MemoryPackUnion(144, typeof(ChatMessageReceived))]
[MemoryPackUnion(145, typeof(ChatRejected))]
[MemoryPackUnion(146, typeof(ServerStatusReply))]
[MemoryPackUnion(147, typeof(AutoLootState))]
[MemoryPackUnion(148, typeof(ItemLooted))]
[MemoryPackUnion(149, typeof(ActionBarState))]
[MemoryPackUnion(150, typeof(ActionBarSlotChanged))]
[MemoryPackUnion(151, typeof(ItemUsed))]
[MemoryPackUnion(152, typeof(ItemUseRejected))]
[MemoryPackUnion(153, typeof(TradeRequestReceived))]
[MemoryPackUnion(154, typeof(TradeOpened))]
[MemoryPackUnion(155, typeof(TradeState))]
[MemoryPackUnion(156, typeof(TradeClosed))]
[MemoryPackUnion(157, typeof(TradeRejected))]
[MemoryPackUnion(158, typeof(ShopSign))]
[MemoryPackUnion(159, typeof(ShopContents))]
[MemoryPackUnion(160, typeof(ShopClosed))]
[MemoryPackUnion(161, typeof(ShopRejected))]
[MemoryPackUnion(162, typeof(ShopDealCompleted))]
[MemoryPackUnion(163, typeof(EntityPvpStatus))]
[MemoryPackUnion(164, typeof(KarmaChanged))]
[MemoryPackUnion(165, typeof(ItemDroppedOnDeath))]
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

    /// <summary>
    /// Pedido de apagar personagem em que o nome de confirmação não confere
    /// com o nome do personagem (sem diferença de caixa).
    /// </summary>
    DeleteConfirmationMismatch = 12,

    /// <summary>
    /// Aparência da criação nula, com id nulo ou com id que não existe em
    /// <c>data/appearance.json</c> na opção certa (comparação exata).
    /// </summary>
    InvalidAppearance = 13,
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
/// <param name="Look">Aparência escolhida (ids de <c>data/appearance.json</c>); fixa depois da criação.</param>
[MemoryPackable]
public sealed partial record CreateCharacterRequest(string Name, string ClassId, CharacterLook Look) : IClientMessage;

/// <summary>
/// Aparência de um personagem, escolhida na criação e fixa depois dela: os
/// ids de <c>data/appearance.json</c> de cada opção. Não é uma mensagem: não
/// entra na união.
/// </summary>
/// <param name="GenderId">Id do gênero (opção <c>genero</c>).</param>
/// <param name="SkinToneId">Id do tom de pele (opção <c>pele</c>).</param>
/// <param name="HairstyleId">Id do penteado (opção <c>penteado</c>).</param>
/// <param name="HairColorId">Id da cor do cabelo (opção <c>cor-do-cabelo</c>).</param>
[MemoryPackable]
public sealed partial record CharacterLook(string GenderId, string SkinToneId, string HairstyleId, string HairColorId);

/// <summary>
/// Pedido de entrada no mundo com um personagem da conta. A resposta é um
/// <see cref="CharacterResult"/> de <see cref="CharacterOperation.Enter"/> e,
/// se aceito, o <see cref="ServerWelcome"/> e os <see cref="EntitySpawned"/>.
/// </summary>
/// <param name="Name">Nome do personagem (sem diferença de caixa).</param>
[MemoryPackable]
public sealed partial record EnterWorldRequest(string Name) : IClientMessage;

/// <summary>
/// Pedido de apagar um personagem da conta, na seleção de personagem. A
/// resposta é um <see cref="CharacterResult"/> de
/// <see cref="CharacterOperation.Delete"/> e, se aceito, o
/// <see cref="CharacterList"/> atualizado. Apagar não tem volta.
/// </summary>
/// <param name="Name">Nome do personagem (sem diferença de caixa).</param>
/// <param name="ConfirmName">
/// Nome digitado de novo pelo jogador para confirmar; precisa conferir com
/// <paramref name="Name"/> (sem diferença de caixa).
/// </param>
[MemoryPackable]
public sealed partial record DeleteCharacterRequest(string Name, string ConfirmName) : IClientMessage;

/// <summary>
/// Resumo de um personagem na <see cref="CharacterList"/>. Não é uma
/// mensagem: não entra na união.
/// </summary>
/// <param name="Name">Nome do personagem, como foi criado.</param>
/// <param name="ClassId">Id da classe.</param>
/// <param name="Level">Nível.</param>
/// <param name="ZoneId">Id da zona em que o personagem está salvo.</param>
/// <param name="VisibleEquipment">
/// 8 ids de item, na ordem de <see cref="EquipmentSlot"/>, com o equipamento
/// visível no boneco; <c>""</c> no espaço vazio, com item inexistente ou com
/// item sem <c>visual</c>.
/// </param>
/// <param name="Look">Aparência do personagem, escolhida na criação.</param>
[MemoryPackable]
public sealed partial record CharacterSummary(
    string Name, string ClassId, int Level, string ZoneId, string[] VisibleEquipment, CharacterLook Look)
{
    /// <summary>Igualdade pelo conteúdo, inclusive o do equipamento visível (em ordem) e o da aparência.</summary>
    public bool Equals(CharacterSummary? other) =>
        other is not null
        && string.Equals(Name, other.Name, StringComparison.Ordinal)
        && string.Equals(ClassId, other.ClassId, StringComparison.Ordinal)
        && Level == other.Level
        && string.Equals(ZoneId, other.ZoneId, StringComparison.Ordinal)
        && (VisibleEquipment ?? []).SequenceEqual(other.VisibleEquipment ?? [], StringComparer.Ordinal)
        && Equals(Look, other.Look);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Name, StringComparer.Ordinal);
        hash.Add(ClassId, StringComparer.Ordinal);
        hash.Add(Level);
        hash.Add(ZoneId, StringComparer.Ordinal);
        foreach (var id in VisibleEquipment ?? [])
        {
            hash.Add(id, StringComparer.Ordinal);
        }

        hash.Add(Look);
        return hash.ToHashCode();
    }

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Name = ").Append(Name)
            .Append(", ClassId = ").Append(ClassId)
            .Append(", Level = ").Append(Level)
            .Append(", ZoneId = ").Append(ZoneId)
            .Append(", VisibleEquipment = [").AppendJoin(", ", VisibleEquipment ?? []).Append(']')
            .Append(", Look = ").Append(Look);
        return true;
    }
}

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

    /// <summary>Apagar personagem (<see cref="DeleteCharacterRequest"/>).</summary>
    Delete = 2,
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

    /// <summary>
    /// Item de coleta de missão (ponto <c>coleta</c> do mapa): parado, sem
    /// combate; pego com <see cref="InteractWithEntity"/>.
    /// </summary>
    Gatherable = 3,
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
/// Pedido de uso de skill com alvo (tipos <c>proprio</c>, <c>aliado</c> e
/// <c>inimigo</c>). O servidor valida tudo (ver <c>docs/tecnico/skills.md</c>);
/// recusa volta como <see cref="SkillRejected"/>, uso aceito como
/// <see cref="SkillUsed"/>. Pedido de jogador morto é ignorado sem resposta.
/// </summary>
/// <param name="SkillId">Id da skill em <c>data/skills.json</c>.</param>
/// <param name="TargetEntityId">Id da entidade alvo; ignorado em skill <c>proprio</c>.</param>
[MemoryPackable]
public sealed partial record UseSkill(string SkillId, int TargetEntityId) : IClientMessage;

/// <summary>
/// Pedido de uso de skill de área (tipo <c>area_no_chao</c>) num tile do chão.
/// Mesma validação e respostas de <see cref="UseSkill"/>.
/// </summary>
/// <param name="SkillId">Id da skill em <c>data/skills.json</c>.</param>
/// <param name="X">Coluna do tile central.</param>
/// <param name="Y">Fileira do tile central.</param>
[MemoryPackable]
public sealed partial record UseSkillAtPoint(string SkillId, int X, int Y) : IClientMessage;

/// <summary>
/// Motivo da recusa de uma skill (<see cref="SkillRejected"/>). Separado do
/// <see cref="RejectReason"/>, que é do handshake.
/// </summary>
public enum SkillRejectReason : byte
{
    /// <summary>Motivo não especificado.</summary>
    Unknown = 0,

    /// <summary>Skill inexistente, de outra classe, acima do nível do personagem ou não aprendida.</summary>
    UnknownSkill = 1,

    /// <summary>Alvo, tile ou forma do pedido que não servem para a skill.</summary>
    InvalidTarget = 2,

    /// <summary>Skill ofensiva numa zona segura.</summary>
    SafeZone = 3,

    /// <summary>A recarga da skill ainda não venceu.</summary>
    OnCooldown = 4,

    /// <summary>Mana atual menor que o custo.</summary>
    NotEnoughMana = 5,

    /// <summary>Alvo ou ponto além do alcance (Chebyshev).</summary>
    OutOfRange = 6,

    /// <summary>Sem linha de visão até o alvo ou o ponto.</summary>
    NoLineOfSight = 7,
}

/// <summary>
/// O pedido de skill foi recusado. Só quem pediu recebe; nada foi gasto (nem
/// mana, nem recarga).
/// </summary>
/// <param name="SkillId">Id da skill pedida, como veio no pedido.</param>
/// <param name="Reason">Motivo.</param>
[MemoryPackable]
public sealed partial record SkillRejected(string SkillId, SkillRejectReason Reason) : IServerMessage;

/// <summary>
/// Uma entidade usou uma skill (uso aceito: mana gasta e recarga iniciada).
/// Enviado a quem vê quem usou e sempre a ele, antes das mensagens dos efeitos.
/// </summary>
/// <param name="CasterId">Id de quem usou.</param>
/// <param name="SkillId">Id da skill.</param>
/// <param name="TargetId">Id do alvo; 0 em skill de área.</param>
/// <param name="X">Coluna do alvo ou do tile central.</param>
/// <param name="Y">Fileira do alvo ou do tile central.</param>
[MemoryPackable]
public sealed partial record SkillUsed(int CasterId, string SkillId, int TargetId, int X, int Y) : IServerMessage;

/// <summary>
/// Uma entidade foi curada. Enviado a quem vê o alvo e sempre a quem curou e ao alvo.
/// </summary>
/// <param name="HealerId">Id de quem curou.</param>
/// <param name="TargetId">Id de quem foi curado.</param>
/// <param name="Amount">Vida recuperada de fato (até a máxima).</param>
/// <param name="TargetHpPermille">
/// Vida do alvo depois da cura, em milésimos da máxima (mesma regra do
/// <see cref="EntityDamaged.TargetHpPermille"/>).
/// </param>
[MemoryPackable]
public sealed partial record EntityHealed(int HealerId, int TargetId, int Amount, int TargetHpPermille) : IServerMessage;

/// <summary>
/// Um efeito com duração (<c>buff</c> ou <c>debuff</c>) passou a valer na
/// entidade, ou foi renovado. Enviado a quem vê a entidade e sempre a ela;
/// quem passa a ver a entidade depois recebe um por efeito ativo, logo depois
/// do <see cref="EntitySpawned"/>.
/// </summary>
/// <param name="EntityId">Id da entidade.</param>
/// <param name="SkillId">Id da skill que aplicou o efeito.</param>
/// <param name="EffectIndex">Posição do efeito na lista <c>effects</c> da skill.</param>
/// <param name="IsDebuff">Se é <c>debuff</c> (senão, <c>buff</c>).</param>
/// <param name="RemainingMs">Tempo restante, em milissegundos.</param>
[MemoryPackable]
public sealed partial record EffectApplied(int EntityId, string SkillId, int EffectIndex, bool IsDebuff, int RemainingMs) : IServerMessage;

/// <summary>
/// Um efeito com duração saiu da entidade (venceu ou ela morreu). Enviado a
/// quem vê a entidade e sempre a ela.
/// </summary>
/// <param name="EntityId">Id da entidade.</param>
/// <param name="SkillId">Id da skill que aplicou o efeito.</param>
/// <param name="EffectIndex">Posição do efeito na lista <c>effects</c> da skill.</param>
[MemoryPackable]
public sealed partial record EffectRemoved(int EntityId, string SkillId, int EffectIndex) : IServerMessage;

/// <summary>
/// Pedido do jogador para mover o conteúdo de um espaço do inventário para
/// outro (ver <c>docs/tecnico/inventario.md</c>). Destino vazio: passa para
/// lá; mesmo item empilhável: junta até a pilha máxima; outro item: troca.
/// Cada espaço mudado volta como <see cref="InventorySlotChanged"/>. Pedido
/// inválido (espaço fora do intervalo, origem vazia, origem igual ao
/// destino) é ignorado sem resposta.
/// </summary>
/// <param name="FromSlot">Espaço de origem (0 a 29).</param>
/// <param name="ToSlot">Espaço de destino (0 a 29).</param>
[MemoryPackable]
public sealed partial record MoveInventoryItem(int FromSlot, int ToSlot) : IClientMessage;

/// <summary>
/// Um espaço ocupado do inventário no <see cref="InventoryState"/>. Não é uma
/// mensagem: não entra na união.
/// </summary>
/// <param name="Slot">Espaço (0 a 29).</param>
/// <param name="ItemId">Id do item em <c>data/items.json</c>.</param>
/// <param name="Quantity">Quantidade (1 até a pilha máxima do item).</param>
[MemoryPackable]
public sealed partial record InventorySlotState(int Slot, string ItemId, int Quantity);

/// <summary>
/// Inventário inteiro do próprio personagem, enviado ao entrar no mundo logo
/// depois do <see cref="LearnedSkills"/> (que vem logo depois do <see cref="PlayerStatus"/>).
/// </summary>
/// <param name="SlotCount">Quantidade de espaços do inventário.</param>
/// <param name="Slots">Só os espaços ocupados, em ordem de espaço; vazio se não há item.</param>
[MemoryPackable]
public sealed partial record InventoryState(int SlotCount, InventorySlotState[] Slots) : IServerMessage
{
    /// <summary>Igualdade pelo conteúdo, inclusive o dos espaços (em ordem).</summary>
    public bool Equals(InventoryState? other) =>
        other is not null
        && SlotCount == other.SlotCount
        && (Slots ?? []).SequenceEqual(other.Slots ?? []);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(SlotCount);
        foreach (var slot in Slots ?? [])
        {
            hash.Add(slot);
        }

        return hash.ToHashCode();
    }

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("SlotCount = ").Append(SlotCount)
            .Append(", Slots = [").AppendJoin<InventorySlotState>(", ", Slots ?? []).Append(']');
        return true;
    }
}

/// <summary>
/// Um espaço do inventário do próprio personagem mudou. Espaço vazio:
/// <paramref name="ItemId"/> vazio (<c>""</c>) e <paramref name="Quantity"/> 0.
/// </summary>
/// <param name="Slot">Espaço (0 a 29).</param>
/// <param name="ItemId">Id do item; vazio se o espaço ficou vazio.</param>
/// <param name="Quantity">Quantidade; 0 se o espaço ficou vazio.</param>
[MemoryPackable]
public sealed partial record InventorySlotChanged(int Slot, string ItemId, int Quantity) : IServerMessage;

/// <summary>
/// Pedido do jogador para equipar o item de um espaço do inventário (ver
/// <c>docs/tecnico/equipamento.md</c>). Sucesso: um
/// <see cref="InventorySlotChanged"/> por espaço do inventário mudado, o
/// <see cref="EntityAppearance"/> novo a quem vê o jogador (inclusive ele) e o
/// <see cref="PlayerStatus"/> no fim do passo. Recusa: <see cref="EquipmentRejected"/>.
/// </summary>
/// <param name="InventorySlot">Espaço do inventário com o item (0 a 29).</param>
/// <param name="Slot">Espaço de equipamento pedido (o <c>slot</c> do item).</param>
[MemoryPackable]
public sealed partial record EquipItem(int InventorySlot, EquipmentSlot Slot) : IClientMessage;

/// <summary>
/// Pedido do jogador para tirar o item de um espaço de equipamento; o item vai
/// para o primeiro espaço vazio do inventário. Mesmas respostas de <see cref="EquipItem"/>.
/// </summary>
/// <param name="Slot">Espaço de equipamento.</param>
[MemoryPackable]
public sealed partial record UnequipItem(EquipmentSlot Slot) : IClientMessage;

/// <summary>
/// Aparência de um jogador: o id do item de cada espaço de equipamento e a
/// aparência escolhida na criação (<see cref="CharacterLook"/>).
/// Enviado logo depois do <see cref="EntitySpawned"/> de cada jogador (nunca
/// de criatura) e, a cada troca de equipamento, a quem vê o tile dele,
/// inclusive o próprio jogador, que o usa como estado do seu equipamento.
/// </summary>
/// <param name="EntityId">Id da entidade do jogador.</param>
/// <param name="Slots">8 ids, na ordem de <see cref="EquipmentSlot"/>; <c>""</c> no espaço vazio.</param>
/// <param name="Look">Aparência do personagem (gênero, pele, penteado e cor do cabelo).</param>
[MemoryPackable]
public sealed partial record EntityAppearance(int EntityId, string[] Slots, CharacterLook Look) : IServerMessage
{
    /// <summary>Igualdade pelo conteúdo, inclusive o dos espaços (em ordem) e o da aparência.</summary>
    public bool Equals(EntityAppearance? other) =>
        other is not null
        && EntityId == other.EntityId
        && (Slots ?? []).SequenceEqual(other.Slots ?? [], StringComparer.Ordinal)
        && Equals(Look, other.Look);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(EntityId);
        foreach (var slot in Slots ?? [])
        {
            hash.Add(slot, StringComparer.Ordinal);
        }

        hash.Add(Look);
        return hash.ToHashCode();
    }

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("EntityId = ").Append(EntityId)
            .Append(", Slots = [").AppendJoin(", ", Slots ?? []).Append(']')
            .Append(", Look = ").Append(Look);
        return true;
    }
}

/// <summary>
/// O pedido de equipar ou desequipar foi recusado. Só quem pediu recebe; nada
/// mudou (nem inventário, nem equipamento).
/// </summary>
/// <param name="Reason">Motivo.</param>
[MemoryPackable]
public sealed partial record EquipmentRejected(EquipmentRejectReason Reason) : IServerMessage;

/// <summary>
/// Pedido do jogador para falar com uma entidade (hoje só NPC; ver
/// <c>docs/tecnico/npcs-e-dialogos.md</c>). Aceito: <see cref="DialogShown"/>
/// com o nó inicial do NPC. Recusa: <see cref="DialogRejected"/>.
/// </summary>
/// <param name="EntityId">Id da entidade.</param>
[MemoryPackable]
public sealed partial record InteractWithEntity(int EntityId) : IClientMessage;

/// <summary>
/// Escolha do jogador no diálogo aberto. Com <c>next</c>, o servidor responde
/// <see cref="DialogShown"/> com o nó seguinte; com a ação <c>fechar</c>,
/// <see cref="DialogClosed"/>. Recusa: <see cref="DialogRejected"/>.
/// </summary>
/// <param name="ChoiceIndex">Índice na lista <see cref="DialogShown.Choices"/> do último <see cref="DialogShown"/>.</param>
[MemoryPackable]
public sealed partial record ChooseDialogOption(int ChoiceIndex) : IClientMessage;

/// <summary>
/// Um nó de diálogo aberto para o jogador: a fala do NPC e as escolhas
/// visíveis para ele (nível e classe). Só o próprio jogador recebe.
/// </summary>
/// <param name="NpcEntityId">Id da entidade do NPC.</param>
/// <param name="NpcName">Nome de exibição do NPC.</param>
/// <param name="Text">Fala do NPC.</param>
/// <param name="Choices">Textos das escolhas visíveis, na ordem; o índice é o de <see cref="ChooseDialogOption"/>.</param>
[MemoryPackable]
public sealed partial record DialogShown(int NpcEntityId, string NpcName, string Text, string[] Choices) : IServerMessage
{
    /// <summary>Igualdade pelo conteúdo, inclusive o das escolhas (em ordem).</summary>
    public bool Equals(DialogShown? other) =>
        other is not null
        && NpcEntityId == other.NpcEntityId
        && string.Equals(NpcName, other.NpcName, StringComparison.Ordinal)
        && string.Equals(Text, other.Text, StringComparison.Ordinal)
        && (Choices ?? []).SequenceEqual(other.Choices ?? [], StringComparer.Ordinal);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(NpcEntityId);
        hash.Add(NpcName, StringComparer.Ordinal);
        hash.Add(Text, StringComparer.Ordinal);
        foreach (var choice in Choices ?? [])
        {
            hash.Add(choice, StringComparer.Ordinal);
        }

        return hash.ToHashCode();
    }

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("NpcEntityId = ").Append(NpcEntityId)
            .Append(", NpcName = ").Append(NpcName)
            .Append(", Text = ").Append(Text)
            .Append(", Choices = [").AppendJoin(", ", Choices ?? []).Append(']');
        return true;
    }
}

/// <summary>
/// O diálogo com o NPC fechou: ação <c>fechar</c>, o jogador se afastou
/// demais ou morreu. Só o próprio jogador recebe.
/// </summary>
/// <param name="NpcEntityId">Id da entidade do NPC.</param>
[MemoryPackable]
public sealed partial record DialogClosed(int NpcEntityId) : IServerMessage;

/// <summary>Motivo da recusa de <see cref="InteractWithEntity"/> ou <see cref="ChooseDialogOption"/>.</summary>
public enum DialogRejectReason : byte
{
    /// <summary>Motivo desconhecido (valor padrão, nunca enviado de propósito).</summary>
    Unknown = 0,

    /// <summary>Entidade inexistente, fora da área de interesse, o próprio jogador ou que não é NPC.</summary>
    InvalidTarget = 1,

    /// <summary>NPC longe demais para conversar.</summary>
    OutOfRange = 2,

    /// <summary>Escolha sem diálogo aberto.</summary>
    NoDialogOpen = 3,

    /// <summary>Índice fora da lista de escolhas visíveis; o diálogo continua aberto.</summary>
    InvalidChoice = 4,

    /// <summary>Ação recusada porque o jogador está em combate; o diálogo continua aberto.</summary>
    InCombat = 5,

    /// <summary>
    /// O jogador tem karma: os NPCs não o atendem e o diálogo não abre (ver
    /// <c>docs/tecnico/pvp.md</c>).
    /// </summary>
    Karma = 6,
}

/// <summary>
/// O pedido de diálogo foi recusado. Só quem pediu recebe; nada mudou.
/// </summary>
/// <param name="Reason">Motivo.</param>
[MemoryPackable]
public sealed partial record DialogRejected(DialogRejectReason Reason) : IServerMessage;

/// <summary>
/// Motivo da recusa de aprender uma skill com o mestre (<see cref="SkillLearnRejected"/>).
/// </summary>
public enum SkillLearnRejectReason : byte
{
    /// <summary>Motivo não especificado.</summary>
    Unknown = 0,

    /// <summary>Skill inexistente em <c>data/skills.json</c>.</summary>
    UnknownSkill = 1,

    /// <summary>Mestre longe demais (mesmo alcance da conversa).</summary>
    OutOfRange = 2,

    /// <summary>Skill de outra classe.</summary>
    WrongClass = 3,

    /// <summary>Nível do personagem abaixo do exigido pela skill.</summary>
    LevelTooLow = 4,

    /// <summary>O personagem já conhece a skill.</summary>
    AlreadyKnown = 5,
}

/// <summary>
/// O próprio jogador aprendeu uma skill com o mestre. Só ele recebe; o
/// diálogo fecha em seguida (<see cref="DialogClosed"/>).
/// </summary>
/// <param name="SkillId">Id da skill em <c>data/skills.json</c>.</param>
[MemoryPackable]
public sealed partial record SkillLearned(string SkillId) : IServerMessage;

/// <summary>
/// O pedido de aprender a skill foi recusado. Só quem pediu recebe; nada
/// mudou e o diálogo continua aberto no mesmo nó.
/// </summary>
/// <param name="SkillId">Id da skill pedida.</param>
/// <param name="Reason">Motivo.</param>
[MemoryPackable]
public sealed partial record SkillLearnRejected(string SkillId, SkillLearnRejectReason Reason) : IServerMessage;

/// <summary>
/// Skills aprendidas do próprio personagem, enviadas ao entrar no mundo logo
/// depois do primeiro <see cref="PlayerStatus"/>.
/// </summary>
/// <param name="SkillIds">Ids das skills aprendidas, em ordem ordinal; vazio se nenhuma.</param>
[MemoryPackable]
public sealed partial record LearnedSkills(string[] SkillIds) : IServerMessage
{
    /// <summary>Igualdade pelo conteúdo (em ordem).</summary>
    public bool Equals(LearnedSkills? other) =>
        other is not null && (SkillIds ?? []).SequenceEqual(other.SkillIds ?? [], StringComparer.Ordinal);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (var id in SkillIds ?? [])
        {
            hash.Add(id, StringComparer.Ordinal);
        }

        return hash.ToHashCode();
    }

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("SkillIds = [").AppendJoin(", ", SkillIds ?? []).Append(']');
        return true;
    }
}

/// <summary>
/// Pedido do jogador para abandonar uma missão ativa (ver
/// <c>docs/tecnico/missoes.md</c>). Aceito: <see cref="QuestAbandoned"/>;
/// missão não ativa: <see cref="QuestRejected"/> com
/// <see cref="QuestRejectReason.NotActive"/>. Jogador morto: ignorado.
/// </summary>
/// <param name="QuestId">Id da missão em <c>data/quests.json</c>.</param>
[MemoryPackable]
public sealed partial record AbandonQuest(string QuestId) : IClientMessage;

/// <summary>
/// Progresso de uma missão ativa no <see cref="ActiveQuests"/>. Não é uma
/// mensagem: não entra na união.
/// </summary>
/// <param name="QuestId">Id da missão.</param>
/// <param name="Progress">Valor de cada objetivo, na ordem de <c>objectives</c>.</param>
[MemoryPackable]
public sealed partial record QuestProgressState(string QuestId, int[] Progress)
{
    /// <summary>Igualdade pelo conteúdo, inclusive o do progresso (em ordem).</summary>
    public bool Equals(QuestProgressState? other) =>
        other is not null
        && string.Equals(QuestId, other.QuestId, StringComparison.Ordinal)
        && (Progress ?? []).SequenceEqual(other.Progress ?? []);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(QuestId, StringComparer.Ordinal);
        foreach (var value in Progress ?? [])
        {
            hash.Add(value);
        }

        return hash.ToHashCode();
    }

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("QuestId = ").Append(QuestId)
            .Append(", Progress = [").AppendJoin(", ", Progress ?? []).Append(']');
        return true;
    }
}

/// <summary>
/// Missões ativas do próprio personagem, enviadas ao entrar no mundo logo
/// depois do <see cref="InventoryState"/> (sempre, vazia sem missão).
/// </summary>
/// <param name="Quests">Missões ativas com o progresso, em ordem ordinal de id.</param>
[MemoryPackable]
public sealed partial record ActiveQuests(QuestProgressState[] Quests) : IServerMessage
{
    /// <summary>Igualdade pelo conteúdo (em ordem).</summary>
    public bool Equals(ActiveQuests? other) =>
        other is not null && (Quests ?? []).SequenceEqual(other.Quests ?? []);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (var quest in Quests ?? [])
        {
            hash.Add(quest);
        }

        return hash.ToHashCode();
    }

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Quests = [").AppendJoin<QuestProgressState>(", ", Quests ?? []).Append(']');
        return true;
    }
}

/// <summary>
/// O próprio jogador aceitou uma missão. Só ele recebe; o diálogo fecha em
/// seguida (<see cref="DialogClosed"/>).
/// </summary>
/// <param name="QuestId">Id da missão.</param>
/// <param name="Progress">Progresso inicial de cada objetivo (o de <c>coletar</c> vem do inventário).</param>
[MemoryPackable]
public sealed partial record QuestAccepted(string QuestId, int[] Progress) : IServerMessage
{
    /// <summary>Igualdade pelo conteúdo, inclusive o do progresso (em ordem).</summary>
    public bool Equals(QuestAccepted? other) =>
        other is not null
        && string.Equals(QuestId, other.QuestId, StringComparison.Ordinal)
        && (Progress ?? []).SequenceEqual(other.Progress ?? []);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(QuestId, StringComparer.Ordinal);
        foreach (var value in Progress ?? [])
        {
            hash.Add(value);
        }

        return hash.ToHashCode();
    }

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("QuestId = ").Append(QuestId)
            .Append(", Progress = [").AppendJoin(", ", Progress ?? []).Append(']');
        return true;
    }
}

/// <summary>
/// O valor de um objetivo de uma missão ativa do próprio jogador mudou. Só ele recebe.
/// </summary>
/// <param name="QuestId">Id da missão.</param>
/// <param name="ObjectiveIndex">Posição do objetivo em <c>objectives</c>.</param>
/// <param name="Value">Valor novo (0 até a quantidade pedida).</param>
[MemoryPackable]
public sealed partial record QuestProgress(string QuestId, int ObjectiveIndex, int Value) : IServerMessage;

/// <summary>
/// O próprio jogador entregou a missão: ela saiu das ativas e entrou nas
/// concluídas. Só ele recebe; o diálogo fecha em seguida.
/// </summary>
/// <param name="QuestId">Id da missão.</param>
[MemoryPackable]
public sealed partial record QuestCompleted(string QuestId) : IServerMessage;

/// <summary>O próprio jogador abandonou a missão (o progresso some). Só ele recebe.</summary>
/// <param name="QuestId">Id da missão.</param>
[MemoryPackable]
public sealed partial record QuestAbandoned(string QuestId) : IServerMessage;

/// <summary>
/// Um item de recompensa no <see cref="QuestRewarded"/>. Não é uma mensagem:
/// não entra na união.
/// </summary>
/// <param name="ItemId">Id do item em <c>data/items.json</c>.</param>
/// <param name="Quantity">Quantidade entregue.</param>
[MemoryPackable]
public sealed partial record QuestRewardItemState(string ItemId, int Quantity);

/// <summary>
/// Recompensa da missão entregue pelo próprio jogador, enviada no mesmo passo
/// do <see cref="QuestCompleted"/>. Só ele recebe. Os itens já chegaram ao
/// inventário pelos <see cref="InventorySlotChanged"/>; a experiência já está
/// somada (o <see cref="PlayerStatus"/> do fim do passo traz o total).
/// </summary>
/// <param name="QuestId">Id da missão.</param>
/// <param name="Experience">Experiência efetivamente ganha (0 no nível 30).</param>
/// <param name="Items">Itens da recompensa, na ordem do arquivo; vazia sem itens.</param>
[MemoryPackable]
public sealed partial record QuestRewarded(string QuestId, long Experience, QuestRewardItemState[] Items) : IServerMessage
{
    /// <summary>Igualdade pelo conteúdo, inclusive o dos itens (em ordem).</summary>
    public bool Equals(QuestRewarded? other) =>
        other is not null
        && string.Equals(QuestId, other.QuestId, StringComparison.Ordinal)
        && Experience == other.Experience
        && (Items ?? []).SequenceEqual(other.Items ?? []);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(QuestId, StringComparer.Ordinal);
        hash.Add(Experience);
        foreach (var item in Items ?? [])
        {
            hash.Add(item);
        }

        return hash.ToHashCode();
    }

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("QuestId = ").Append(QuestId)
            .Append(", Experience = ").Append(Experience)
            .Append(", Items = [").AppendJoin<QuestRewardItemState>(", ", Items ?? []).Append(']');
        return true;
    }
}

/// <summary>Motivo da recusa de aceitar, entregar ou abandonar uma missão.</summary>
public enum QuestRejectReason : byte
{
    /// <summary>Motivo não especificado.</summary>
    Unknown = 0,

    /// <summary>Missão inexistente em <c>data/quests.json</c>.</summary>
    UnknownQuest = 1,

    /// <summary>NPC longe demais (mesmo alcance da conversa).</summary>
    OutOfRange = 2,

    /// <summary>O NPC não dá (ou não recebe) esta missão.</summary>
    WrongNpc = 3,

    /// <summary>A missão já está ativa.</summary>
    AlreadyActive = 4,

    /// <summary>A missão já foi entregue e não é repetível.</summary>
    AlreadyCompleted = 5,

    /// <summary>Nível do personagem abaixo do mínimo da missão.</summary>
    LevelTooLow = 6,

    /// <summary>Alguma missão exigida ainda não foi entregue.</summary>
    MissingPrerequisite = 7,

    /// <summary>O personagem já tem o máximo de missões ativas.</summary>
    TooManyActive = 8,

    /// <summary>A missão não está ativa.</summary>
    NotActive = 9,

    /// <summary>Algum objetivo da missão ainda não foi cumprido.</summary>
    ObjectivesIncomplete = 10,

    /// <summary>
    /// O inventário não comporta o resultado da entrega (itens de
    /// <c>coletar</c> saindo e itens de recompensa entrando).
    /// </summary>
    InventoryFull = 11,
}

/// <summary>
/// O pedido de missão foi recusado. Só quem pediu recebe; nada mudou e, se
/// veio de um diálogo, ele continua aberto no mesmo nó.
/// </summary>
/// <param name="QuestId">Id da missão pedida.</param>
/// <param name="Reason">Motivo.</param>
[MemoryPackable]
public sealed partial record QuestRejected(string QuestId, QuestRejectReason Reason) : IServerMessage;

/// <summary>Marcador de missão de um NPC, para o próprio jogador.</summary>
public enum QuestMarker : byte
{
    /// <summary>Nada a mostrar.</summary>
    None = 0,

    /// <summary>O NPC tem missão que o jogador pode aceitar.</summary>
    Available = 1,

    /// <summary>O NPC recebe missão do jogador com todos os objetivos cumpridos (vence o <see cref="Available"/>).</summary>
    Deliverable = 2,
}

/// <summary>
/// Marcador de missão de um NPC à vista do próprio jogador. Enviado logo
/// depois do <see cref="EntitySpawned"/> do NPC quando não é
/// <see cref="QuestMarker.None"/>, e a cada mudança (inclusive para
/// <see cref="QuestMarker.None"/>). Só o próprio jogador recebe.
/// </summary>
/// <param name="NpcEntityId">Id da entidade do NPC.</param>
/// <param name="Marker">Marcador.</param>
[MemoryPackable]
public sealed partial record NpcQuestMarker(int NpcEntityId, QuestMarker Marker) : IServerMessage;

/// <summary>Motivo da recusa de pegar um item de coleta.</summary>
public enum GatherRejectReason : byte
{
    /// <summary>Motivo não especificado.</summary>
    Unknown = 0,

    /// <summary>Item longe demais (mesmo alcance da conversa com NPC).</summary>
    OutOfRange = 1,

    /// <summary>Nenhuma missão ativa precisa do item.</summary>
    NotNeeded = 2,

    /// <summary>O item não cabe no inventário; o ponto (ou o item no chão) não some.</summary>
    InventoryFull = 3,

    /// <summary>O item no chão é de outro jogador; só o dono pega.</summary>
    NotYours = 4,
}

/// <summary>
/// O pedido de pegar o item de coleta (ou o item no chão) foi recusado. Só
/// quem pediu recebe; nada mudou.
/// </summary>
/// <param name="EntityId">Id da entidade do item de coleta ou do item no chão.</param>
/// <param name="Reason">Motivo.</param>
[MemoryPackable]
public sealed partial record GatherRejected(int EntityId, GatherRejectReason Reason) : IServerMessage;

/// <summary>
/// Estado do próprio personagem: nível, experiência, vida e mana e os demais
/// atributos (efetivos, com os efeitos de skill). Enviado logo depois do
/// <see cref="ServerWelcome"/>, na entrada, e no fim de cada passo em que algo
/// mudou: regeneração, dano de monstro, ganho de experiência, subida de nível,
/// morte, renascimento, mana gasta, cura e efeitos de skill. A troca de zona
/// por saída não reenvia.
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

/// <summary>
/// Pedido de convidar um jogador para o grupo (ver <c>docs/tecnico/grupo.md</c>).
/// Com <paramref name="EntityId"/> maior que 0, vale o jogador com esse id de
/// entidade na mesma zona de quem convida; senão, o personagem em jogo com o
/// nome (sem diferença de caixa), em qualquer zona. Aceito: o convidado recebe
/// <see cref="PartyInviteReceived"/>; recusado: <see cref="PartyRejected"/> só
/// a quem convidou.
/// </summary>
/// <param name="EntityId">Id da entidade do convidado; 0 para usar o nome.</param>
/// <param name="Name">Nome do personagem convidado; usado só com <paramref name="EntityId"/> 0.</param>
[MemoryPackable]
public sealed partial record PartyInvite(int EntityId, string? Name) : IClientMessage;

/// <summary>
/// Resposta ao convite pendente do próprio jogador (só há um por vez). Sem
/// convite: <see cref="PartyRejected"/> com <see cref="PartyRejectReason.NoInvite"/>.
/// </summary>
/// <param name="Accept"><c>true</c> aceita; <c>false</c> recusa.</param>
[MemoryPackable]
public sealed partial record PartyInviteResponse(bool Accept) : IClientMessage;

/// <summary>
/// Pedido de sair do grupo. Aceito: <see cref="PartyLeft"/> com
/// <see cref="PartyLeftReason.Left"/>; fora de grupo: <see cref="PartyRejected"/>
/// com <see cref="PartyRejectReason.NotInParty"/>.
/// </summary>
[MemoryPackable]
public sealed partial record PartyLeave : IClientMessage;

/// <summary>Pedido do líder para expulsar um membro do grupo.</summary>
/// <param name="MemberEntityId">Id da entidade do membro.</param>
[MemoryPackable]
public sealed partial record PartyKick(int MemberEntityId) : IClientMessage;

/// <summary>Pedido do líder para passar a liderança a outro membro.</summary>
/// <param name="MemberEntityId">Id da entidade do membro.</param>
[MemoryPackable]
public sealed partial record PartyPromote(int MemberEntityId) : IClientMessage;

/// <summary>O próprio jogador recebeu um convite para o grupo. Só o convidado recebe.</summary>
/// <param name="InviterEntityId">Id da entidade de quem convidou.</param>
/// <param name="InviterName">Nome de quem convidou.</param>
/// <param name="ExpiresInSeconds">Segundos até o convite expirar.</param>
[MemoryPackable]
public sealed partial record PartyInviteReceived(int InviterEntityId, string InviterName, int ExpiresInSeconds) : IServerMessage;

/// <summary>Como um convite terminou sem virar grupo.</summary>
public enum PartyInviteOutcome : byte
{
    /// <summary>Desfecho não especificado.</summary>
    Unknown = 0,

    /// <summary>O convidado recusou.</summary>
    Declined = 1,

    /// <summary>O convite expirou sem resposta.</summary>
    Expired = 2,
}

/// <summary>
/// Um convite do próprio jogador (enviado ou recebido) terminou: recusa (só
/// quem convidou recebe) ou expiração (os dois recebem).
/// </summary>
/// <param name="Name">Nome do outro lado do convite.</param>
/// <param name="Outcome">Desfecho.</param>
[MemoryPackable]
public sealed partial record PartyInviteAnswered(string Name, PartyInviteOutcome Outcome) : IServerMessage;

/// <summary>Motivo da recusa de um pedido de grupo.</summary>
public enum PartyRejectReason : byte
{
    /// <summary>Motivo não especificado.</summary>
    Unknown = 0,

    /// <summary>Convidado inexistente, fora do jogo, em outra zona (por entidade) ou que não é jogador.</summary>
    TargetNotFound = 1,

    /// <summary>O jogador tentou convidar a si mesmo.</summary>
    CannotInviteSelf = 2,

    /// <summary>O pedido é só do líder.</summary>
    NotLeader = 3,

    /// <summary>O convidado já está num grupo.</summary>
    TargetInParty = 4,

    /// <summary>O convidado já tem um convite pendente.</summary>
    TargetHasInvite = 5,

    /// <summary>O grupo já tem o máximo de membros.</summary>
    PartyFull = 6,

    /// <summary>Não há convite pendente para responder.</summary>
    NoInvite = 7,

    /// <summary>Quem convidou saiu do jogo ou entrou num grupo como membro comum.</summary>
    InviterUnavailable = 8,

    /// <summary>O jogador não está num grupo.</summary>
    NotInParty = 9,

    /// <summary>O alvo não é outro membro do grupo.</summary>
    NotMember = 10,
}

/// <summary>O pedido de grupo foi recusado. Só quem pediu recebe; nada mudou.</summary>
/// <param name="Reason">Motivo.</param>
[MemoryPackable]
public sealed partial record PartyRejected(PartyRejectReason Reason) : IServerMessage;

/// <summary>
/// Um membro no <see cref="PartyState"/>. Não é uma mensagem: não entra na união.
/// </summary>
/// <param name="EntityId">Id da entidade do membro.</param>
/// <param name="Name">Nome.</param>
/// <param name="ClassId">Id da classe.</param>
/// <param name="Level">Nível.</param>
/// <param name="HpPermille">Vida em milésimos da máxima (0 a 1000).</param>
/// <param name="MpPermille">Mana em milésimos da máxima (0 a 1000).</param>
/// <param name="ZoneId">Id da zona em que o membro está.</param>
/// <param name="X">Coluna do tile.</param>
/// <param name="Y">Fileira do tile.</param>
[MemoryPackable]
public sealed partial record PartyMemberState(
    int EntityId,
    string Name,
    string ClassId,
    int Level,
    int HpPermille,
    int MpPermille,
    string ZoneId,
    int X,
    int Y);

/// <summary>
/// Estado do grupo do próprio jogador, enviado a cada membro uma vez por
/// segundo e na hora a cada mudança de membros ou de líder, fora da área de
/// interesse (membros em outras zonas também aparecem).
/// </summary>
/// <param name="LeaderEntityId">Id da entidade do líder.</param>
/// <param name="Members">Membros em ordem de entrada (o próprio jogador incluído).</param>
[MemoryPackable]
public sealed partial record PartyState(int LeaderEntityId, PartyMemberState[] Members) : IServerMessage
{
    /// <summary>Igualdade pelo conteúdo, inclusive o dos membros (em ordem).</summary>
    public bool Equals(PartyState? other) =>
        other is not null
        && LeaderEntityId == other.LeaderEntityId
        && (Members ?? []).SequenceEqual(other.Members ?? []);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(LeaderEntityId);
        foreach (var member in Members ?? [])
        {
            hash.Add(member);
        }

        return hash.ToHashCode();
    }

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("LeaderEntityId = ").Append(LeaderEntityId)
            .Append(", Members = [").AppendJoin<PartyMemberState>(", ", Members ?? []).Append(']');
        return true;
    }
}

/// <summary>Por que o próprio jogador deixou o grupo.</summary>
public enum PartyLeftReason : byte
{
    /// <summary>Motivo não especificado.</summary>
    Unknown = 0,

    /// <summary>Saiu por pedido próprio.</summary>
    Left = 1,

    /// <summary>Foi expulso pelo líder.</summary>
    Kicked = 2,

    /// <summary>O grupo se desfez (sobrou só ele).</summary>
    Disbanded = 3,
}

/// <summary>O próprio jogador deixou o grupo. Só ele recebe.</summary>
/// <param name="Reason">Motivo.</param>
[MemoryPackable]
public sealed partial record PartyLeft(PartyLeftReason Reason) : IServerMessage;

/// <summary>Canal de uma mensagem de chat (ver <c>docs/tecnico/chat.md</c>).</summary>
public enum ChatChannel : byte
{
    /// <summary>Canal não especificado (recusado).</summary>
    Unknown = 0,

    /// <summary>Chat local: mesma zona, até o alcance em tiles de quem falou.</summary>
    Local = 1,

    /// <summary>Chat de grupo: todos os membros do grupo, em qualquer zona.</summary>
    Party = 2,
}

/// <summary>Motivo da recusa de uma mensagem de chat.</summary>
public enum ChatRejectReason : byte
{
    /// <summary>Motivo não especificado.</summary>
    Unknown = 0,

    /// <summary>Canal desconhecido ou fora do enum.</summary>
    InvalidChannel = 1,

    /// <summary>Texto, depois da limpeza, maior que o tamanho máximo.</summary>
    TooLong = 2,

    /// <summary>Mensagens demais na janela do limite.</summary>
    RateLimited = 3,

    /// <summary>Chat de grupo sem estar num grupo.</summary>
    NotInParty = 4,
}

/// <summary>
/// Pedido de mandar uma mensagem de chat. Não leva nome: o servidor carimba
/// o nome e o id de entidade de quem falou. O texto é limpo no servidor
/// (caracteres de controle removidos, pontas aparadas); vazio é ignorado sem
/// resposta. Recusa: <see cref="ChatRejected"/> só a quem mandou.
/// </summary>
/// <param name="Channel">Canal.</param>
/// <param name="Text">Texto.</param>
[MemoryPackable]
public sealed partial record SendChatMessage(ChatChannel Channel, string? Text) : IClientMessage;

/// <summary>
/// Uma mensagem de chat chegou: de um jogador (com nome e id de entidade
/// carimbados pelo servidor) ou do sistema (por exemplo, alguém entrou no
/// grupo), com <paramref name="IsSystem"/> verdadeiro, id 0 e nome vazio.
/// </summary>
/// <param name="Channel">Canal.</param>
/// <param name="IsSystem">Mensagem do sistema, não de um jogador.</param>
/// <param name="SenderEntityId">Id da entidade de quem falou; 0 no sistema.</param>
/// <param name="SenderName">Nome de quem falou; vazio no sistema.</param>
/// <param name="Text">Texto já limpo.</param>
[MemoryPackable]
public sealed partial record ChatMessageReceived(
    ChatChannel Channel,
    bool IsSystem,
    int SenderEntityId,
    string SenderName,
    string Text) : IServerMessage;

/// <summary>A mensagem de chat foi recusada. Só quem mandou recebe; nada foi entregue.</summary>
/// <param name="Reason">Motivo.</param>
[MemoryPackable]
public sealed partial record ChatRejected(ChatRejectReason Reason) : IServerMessage;

/// <summary>
/// Consulta leve do launcher: mandada como primeira e única mensagem de uma
/// conexão nova, sem <see cref="ClientHello"/> e sem login. A resposta é um
/// <see cref="ServerStatusReply"/>, e o servidor encerra a sessão em seguida.
/// </summary>
/// <remarks>
/// CONGELADA: a tag (25) e os campos (nenhum) nunca mudam, porque um launcher
/// de uma versão precisa consultar um servidor de outra.
/// </remarks>
[MemoryPackable]
public sealed partial record StatusRequest : IClientMessage;

/// <summary>
/// Resposta ao <see cref="StatusRequest"/>: o servidor está no ar e fala a
/// versão de protocolo indicada.
/// </summary>
/// <remarks>
/// CONGELADA: a tag (146) e os campos nunca mudam, porque um launcher de uma
/// versão precisa ler a resposta de um servidor de outra.
/// </remarks>
/// <param name="ProtocolVersion">Versão do protocolo do servidor.</param>
[MemoryPackable]
public sealed partial record ServerStatusReply(int ProtocolVersion) : IServerMessage;

/// <summary>
/// Liga ou desliga o recolhimento automático do loot (auto-loot) do próprio
/// personagem. Vale para a sessão: a cada entrada no mundo volta a ligado.
/// A resposta é um <see cref="AutoLootState"/>, só a quem pediu.
/// </summary>
/// <param name="Enabled"><c>true</c> liga; <c>false</c> desliga.</param>
[MemoryPackable]
public sealed partial record SetAutoLoot(bool Enabled) : IClientMessage;

/// <summary>Estado do recolhimento automático depois de um <see cref="SetAutoLoot"/>. Só quem pediu recebe.</summary>
/// <param name="Enabled">Se o auto-loot ficou ligado.</param>
[MemoryPackable]
public sealed partial record AutoLootState(bool Enabled) : IServerMessage;

/// <summary>Para onde foi o loot de um monstro (ver <see cref="ItemLooted"/>).</summary>
public enum LootDestination : byte
{
    /// <summary>Destino não especificado.</summary>
    Unknown = 0,

    /// <summary>Foi direto ao inventário (auto-loot ligado).</summary>
    Inventory = 1,

    /// <summary>Não coube no inventário e caiu no chão, como item do dono.</summary>
    GroundInventoryFull = 2,

    /// <summary>O auto-loot está desligado: caiu no chão, como item do dono.</summary>
    GroundAutoLootOff = 3,
}

/// <summary>
/// Loot de monstro entregue ao jogador: foi ao inventário ou caiu no chão,
/// como item dele, no tile do monstro. Só o dono recebe; os espaços mudados
/// do inventário vêm nos <see cref="InventorySlotChanged"/> de antes.
/// </summary>
/// <param name="ItemId">Id do item (de <c>data/items.json</c>).</param>
/// <param name="Quantity">Quantidade.</param>
/// <param name="Destination">Para onde foi.</param>
[MemoryPackable]
public sealed partial record ItemLooted(string ItemId, int Quantity, LootDestination Destination) : IServerMessage;

/// <summary>
/// Pedido do jogador para trocar o conteúdo de um espaço da barra de ação
/// (ver <c>docs/tecnico/barra-de-acao.md</c>). Espaço fora de 0 a 23:
/// ignorado sem resposta. Aceito: um <see cref="ActionBarSlotChanged"/> por
/// espaço mudado (a mesma skill ou o mesmo item em outro espaço sai de lá).
/// Recusado: o <see cref="ActionBarSlotChanged"/> com o valor atual do espaço.
/// </summary>
/// <param name="Slot">Espaço da barra (0 a 23).</param>
/// <param name="Kind">Tipo do conteúdo; <see cref="ActionBarSlotKind.Empty"/> esvazia.</param>
/// <param name="RefId">Id da skill ou do item; <c>""</c> no vazio.</param>
/// <param name="AutoUse">Marca de uso automático.</param>
[MemoryPackable]
public sealed partial record SetActionBarSlot(int Slot, ActionBarSlotKind Kind, string RefId, bool AutoUse) : IClientMessage;

/// <summary>
/// Pedido do jogador para trocar o conteúdo de dois espaços da barra (com a
/// marca de uso automático). Com os dois espaços válidos e diferentes, saem
/// os dois <see cref="ActionBarSlotChanged"/>; em qualquer outro caso, nada.
/// </summary>
/// <param name="FromSlot">Espaço de origem (0 a 23).</param>
/// <param name="ToSlot">Espaço de destino (0 a 23).</param>
[MemoryPackable]
public sealed partial record MoveActionBarSlot(int FromSlot, int ToSlot) : IClientMessage;

/// <summary>
/// Pedido do jogador para usar um consumível do inventário (pelo clique
/// duplo ou pela barra). Aceito: os <see cref="InventorySlotChanged"/>, o
/// <see cref="PlayerStatus"/> e o <see cref="ItemUsed"/>. Recusado:
/// <see cref="ItemUseRejected"/>. Jogador morto: ignorado sem resposta.
/// </summary>
/// <param name="ItemId">Id do item em <c>data/items.json</c>.</param>
[MemoryPackable]
public sealed partial record UseItem(string ItemId) : IClientMessage;

/// <summary>
/// Barra de ação inteira do próprio personagem, enviada ao entrar no mundo
/// logo depois do <see cref="InventoryState"/>.
/// </summary>
/// <param name="Slots">Só os espaços ocupados, em ordem de espaço; vazio se a barra está vazia.</param>
[MemoryPackable]
public sealed partial record ActionBarState(ActionBarEntry[] Slots) : IServerMessage
{
    /// <summary>Igualdade pelo conteúdo (em ordem).</summary>
    public bool Equals(ActionBarState? other) =>
        other is not null && (Slots ?? []).SequenceEqual(other.Slots ?? []);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (var slot in Slots ?? [])
        {
            hash.Add(slot);
        }

        return hash.ToHashCode();
    }

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Slots = [").AppendJoin<ActionBarEntry>(", ", Slots ?? []).Append(']');
        return true;
    }
}

/// <summary>
/// Um espaço da barra de ação do próprio personagem mudou (ou foi confirmado
/// depois de uma recusa). Espaço vazio: <see cref="ActionBarSlotKind.Empty"/>,
/// <c>""</c> e sem uso automático.
/// </summary>
/// <param name="Slot">Espaço (0 a 23).</param>
/// <param name="Kind">Tipo do conteúdo.</param>
/// <param name="RefId">Id da skill ou do item; <c>""</c> no vazio.</param>
/// <param name="AutoUse">Marca de uso automático.</param>
[MemoryPackable]
public sealed partial record ActionBarSlotChanged(int Slot, ActionBarSlotKind Kind, string RefId, bool AutoUse) : IServerMessage;

/// <summary>
/// O próprio jogador usou um consumível (uso aceito: uma unidade gasta). Só
/// ele recebe; a recarga do item começa agora.
/// </summary>
/// <param name="ItemId">Id do item.</param>
/// <param name="CooldownMs">Recarga do item, em milissegundos.</param>
[MemoryPackable]
public sealed partial record ItemUsed(string ItemId, int CooldownMs) : IServerMessage;

/// <summary>O pedido de usar um item foi recusado. Só quem pediu recebe; nada foi gasto.</summary>
/// <param name="ItemId">Id do item pedido, como veio no pedido.</param>
/// <param name="Reason">Motivo.</param>
[MemoryPackable]
public sealed partial record ItemUseRejected(string ItemId, ItemUseRejectReason Reason) : IServerMessage;

/// <summary>
/// Um item numa oferta de troca (<see cref="TradeSetOffer"/> e
/// <see cref="TradeState"/>). Não é uma mensagem: não entra na união.
/// </summary>
/// <param name="ItemId">Id do item em <c>data/items.json</c>.</param>
/// <param name="Quantity">Quantidade oferecida (1 ou mais).</param>
[MemoryPackable]
public sealed partial record TradeOfferItem(string ItemId, int Quantity);

/// <summary>
/// Pedido de troca direta com outro jogador (ver
/// <c>docs/tecnico/2026-12-04-troca-entre-jogadores.md</c>). Com
/// <paramref name="EntityId"/> maior que 0, vale o jogador com esse id de
/// entidade na mesma zona; senão, o personagem em jogo com o nome (sem
/// diferença de caixa). Aceito: o alvo recebe <see cref="TradeRequestReceived"/>;
/// recusado: <see cref="TradeRejected"/> só a quem pediu.
/// </summary>
/// <param name="EntityId">Id da entidade do alvo; 0 para usar o nome.</param>
/// <param name="Name">Nome do personagem alvo; usado só com <paramref name="EntityId"/> 0.</param>
[MemoryPackable]
public sealed partial record TradeRequest(int EntityId, string? Name) : IClientMessage;

/// <summary>
/// Resposta ao pedido de troca pendente do próprio jogador. Sem pedido:
/// <see cref="TradeRejected"/> com <see cref="TradeRejectReason.NoRequest"/>.
/// </summary>
/// <param name="Accept"><c>true</c> aceita; <c>false</c> recusa.</param>
[MemoryPackable]
public sealed partial record TradeRequestResponse(bool Accept) : IClientMessage;

/// <summary>
/// Troca a oferta inteira do próprio jogador na troca aberta. Aceita: a
/// revisão sobe, as duas confirmações caem e os dois recebem o
/// <see cref="TradeState"/>. Recusada: <see cref="TradeRejected"/>, e a
/// oferta anterior fica.
/// </summary>
/// <param name="Items">Itens oferecidos (só do inventário).</param>
[MemoryPackable]
public sealed partial record TradeSetOffer(TradeOfferItem[] Items) : IClientMessage
{
    /// <summary>Igualdade pelo conteúdo (em ordem).</summary>
    public bool Equals(TradeSetOffer? other) =>
        other is not null && (Items ?? []).SequenceEqual(other.Items ?? []);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (var item in Items ?? [])
        {
            hash.Add(item);
        }

        return hash.ToHashCode();
    }

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Items = [").AppendJoin<TradeOfferItem>(", ", Items ?? []).Append(']');
        return true;
    }
}

/// <summary>
/// Confirmação do próprio jogador para a troca na revisão vista. Revisão
/// diferente da atual: <see cref="TradeRejected"/> com
/// <see cref="TradeRejectReason.StaleRevision"/>.
/// </summary>
/// <param name="Revision">Revisão do último <see cref="TradeState"/> visto.</param>
[MemoryPackable]
public sealed partial record TradeConfirm(int Revision) : IClientMessage;

/// <summary>
/// Cancela a troca aberta do próprio jogador (botão "Cancelar" ou Esc), ou
/// o pedido que ele fez. Os dois recebem <see cref="TradeClosed"/>.
/// </summary>
[MemoryPackable]
public sealed partial record TradeCancel : IClientMessage;

/// <summary>O próprio jogador recebeu um pedido de troca. Só o alvo recebe.</summary>
/// <param name="RequesterEntityId">Id da entidade de quem pediu.</param>
/// <param name="RequesterName">Nome de quem pediu.</param>
/// <param name="ExpiresInSeconds">Segundos até o pedido expirar.</param>
[MemoryPackable]
public sealed partial record TradeRequestReceived(int RequesterEntityId, string RequesterName, int ExpiresInSeconds) : IServerMessage;

/// <summary>A troca abriu. Os dois recebem, cada um com o outro como parceiro.</summary>
/// <param name="PartnerEntityId">Id da entidade do parceiro.</param>
/// <param name="PartnerName">Nome do parceiro.</param>
[MemoryPackable]
public sealed partial record TradeOpened(int PartnerEntityId, string PartnerName) : IServerMessage;

/// <summary>
/// Estado da troca aberta, na visão de quem recebe. Enviado aos dois na
/// abertura (revisão 1, ofertas vazias) e a cada oferta ou confirmação aceita.
/// </summary>
/// <param name="Revision">Revisão atual das ofertas (sobe a cada oferta aceita).</param>
/// <param name="MyOffer">Oferta de quem recebe, em ordem ordinal de id.</param>
/// <param name="PartnerOffer">Oferta do parceiro, em ordem ordinal de id.</param>
/// <param name="MyConfirmed">Se quem recebe confirmou esta revisão.</param>
/// <param name="PartnerConfirmed">Se o parceiro confirmou esta revisão.</param>
[MemoryPackable]
public sealed partial record TradeState(
    int Revision,
    TradeOfferItem[] MyOffer,
    TradeOfferItem[] PartnerOffer,
    bool MyConfirmed,
    bool PartnerConfirmed) : IServerMessage
{
    /// <summary>Igualdade pelo conteúdo, inclusive o das ofertas (em ordem).</summary>
    public bool Equals(TradeState? other) =>
        other is not null
        && Revision == other.Revision
        && (MyOffer ?? []).SequenceEqual(other.MyOffer ?? [])
        && (PartnerOffer ?? []).SequenceEqual(other.PartnerOffer ?? [])
        && MyConfirmed == other.MyConfirmed
        && PartnerConfirmed == other.PartnerConfirmed;

    /// <inheritdoc />
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Revision);
        foreach (var item in MyOffer ?? [])
        {
            hash.Add(item);
        }

        hash.Add(-1);
        foreach (var item in PartnerOffer ?? [])
        {
            hash.Add(item);
        }

        hash.Add(MyConfirmed);
        hash.Add(PartnerConfirmed);
        return hash.ToHashCode();
    }

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Revision = ").Append(Revision)
            .Append(", MyOffer = [").AppendJoin<TradeOfferItem>(", ", MyOffer ?? []).Append(']')
            .Append(", PartnerOffer = [").AppendJoin<TradeOfferItem>(", ", PartnerOffer ?? []).Append(']')
            .Append(", MyConfirmed = ").Append(MyConfirmed)
            .Append(", PartnerConfirmed = ").Append(PartnerConfirmed);
        return true;
    }
}

/// <summary>Por que uma troca (ou um pedido de troca) terminou.</summary>
public enum TradeCloseReason : byte
{
    /// <summary>Motivo não especificado.</summary>
    Unknown = 0,

    /// <summary>A troca foi feita.</summary>
    Completed = 1,

    /// <summary>O próprio jogador cancelou.</summary>
    Cancelled = 2,

    /// <summary>O parceiro cancelou.</summary>
    PartnerCancelled = 3,

    /// <summary>O alvo recusou o pedido.</summary>
    Declined = 4,

    /// <summary>O pedido expirou sem resposta.</summary>
    Expired = 5,

    /// <summary>Os dois ficaram longe demais ou em zonas diferentes.</summary>
    TooFar = 6,

    /// <summary>Um dos dois morreu.</summary>
    Died = 7,

    /// <summary>Um dos dois entrou em combate.</summary>
    InCombat = 8,

    /// <summary>O parceiro saiu do jogo.</summary>
    Disconnected = 9,

    /// <summary>A troca não coube no inventário de um dos dois; nada mudou.</summary>
    InventoryFull = 10,

    /// <summary>Um item oferecido não estava mais no inventário; nada mudou.</summary>
    OfferUnavailable = 11,
}

/// <summary>
/// A troca (ou o pedido) do próprio jogador terminou. Na troca aberta, os
/// dois recebem, cada um com o seu motivo.
/// </summary>
/// <param name="PartnerName">Nome do outro lado.</param>
/// <param name="Reason">Motivo.</param>
[MemoryPackable]
public sealed partial record TradeClosed(string PartnerName, TradeCloseReason Reason) : IServerMessage;

/// <summary>Motivo da recusa de um pedido de troca.</summary>
public enum TradeRejectReason : byte
{
    /// <summary>Motivo não especificado.</summary>
    Unknown = 0,

    /// <summary>Alvo inexistente, fora do jogo ou que não é jogador.</summary>
    TargetNotFound = 1,

    /// <summary>O jogador tentou trocar consigo mesmo.</summary>
    CannotTradeSelf = 2,

    /// <summary>Alvo em outra zona ou longe demais.</summary>
    TooFar = 3,

    /// <summary>O alvo já está numa troca.</summary>
    TargetBusy = 4,

    /// <summary>O próprio jogador já está numa troca ou tem um pedido pendente.</summary>
    AlreadyTrading = 5,

    /// <summary>O próprio jogador está em combate.</summary>
    InCombat = 6,

    /// <summary>O próprio jogador está morto.</summary>
    Dead = 7,

    /// <summary>O alvo já tem um pedido de troca pendente.</summary>
    TargetHasRequest = 8,

    /// <summary>Não há pedido pendente para responder.</summary>
    NoRequest = 9,

    /// <summary>O jogador não está numa troca.</summary>
    NotTrading = 10,

    /// <summary>Item inexistente ou que não pode ser trocado (de missão).</summary>
    ItemNotTradable = 11,

    /// <summary>O inventário não tem a quantidade oferecida.</summary>
    NotEnough = 12,

    /// <summary>Entradas distintas demais na oferta.</summary>
    OfferTooLarge = 13,

    /// <summary>Quantidade menor que 1.</summary>
    InvalidQuantity = 14,

    /// <summary>A confirmação veio com uma revisão que não é a atual.</summary>
    StaleRevision = 15,

    /// <summary>O alvo está em combate.</summary>
    TargetInCombat = 16,

    /// <summary>O alvo está morto.</summary>
    TargetDead = 17,
}

/// <summary>O pedido de troca foi recusado. Só quem pediu recebe; nada mudou.</summary>
/// <param name="Reason">Motivo.</param>
[MemoryPackable]
public sealed partial record TradeRejected(TradeRejectReason Reason) : IServerMessage;

/// <summary>
/// Uma entrada de loja de jogador (<see cref="ShopOpen"/> e
/// <see cref="ShopContents"/>). Não é uma mensagem: não entra na união.
/// </summary>
/// <param name="ItemId">Id do item em <c>data/items.json</c>.</param>
/// <param name="Quantity">
/// Quantidade: na abertura, a listada; no <see cref="ShopContents"/>, o que
/// resta (0 quando esgotada).
/// </param>
/// <param name="UnitPrice">Preço unitário em ouro.</param>
[MemoryPackable]
public sealed partial record ShopListing(string ItemId, int Quantity, int UnitPrice);

/// <summary>
/// Abre a loja de jogador do próprio jogador (ver
/// <c>docs/tecnico/2026-12-04-lojas-de-jogador.md</c>). Aceita: o dono recebe
/// <see cref="ShopContents"/> e quem vê o tile recebe <see cref="ShopSign"/>.
/// Recusada: <see cref="ShopRejected"/> só a quem pediu.
/// </summary>
/// <param name="Kind">Venda ou compra.</param>
/// <param name="Title">Título mostrado sobre a cabeça.</param>
/// <param name="Listings">Entradas: item, quantidade e preço unitário.</param>
[MemoryPackable]
public sealed partial record ShopOpen(PlayerShopKind Kind, string Title, ShopListing[] Listings) : IClientMessage
{
    /// <summary>Igualdade pelo conteúdo, inclusive o das entradas (em ordem).</summary>
    public bool Equals(ShopOpen? other) =>
        other is not null
        && Kind == other.Kind
        && string.Equals(Title, other.Title, StringComparison.Ordinal)
        && (Listings ?? []).SequenceEqual(other.Listings ?? []);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Kind);
        hash.Add(Title, StringComparer.Ordinal);
        foreach (var listing in Listings ?? [])
        {
            hash.Add(listing);
        }

        return hash.ToHashCode();
    }

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Kind = ").Append(Kind)
            .Append(", Title = ").Append(Title)
            .Append(", Listings = [").AppendJoin<ShopListing>(", ", Listings ?? []).Append(']');
        return true;
    }
}

/// <summary>
/// Fecha a loja do próprio jogador. Sem loja: <see cref="ShopRejected"/> com
/// <see cref="ShopRejectReason.ShopNotFound"/>.
/// </summary>
[MemoryPackable]
public sealed partial record ShopClose : IClientMessage;

/// <summary>
/// Pede o conteúdo da loja de um jogador. Responde com
/// <see cref="ShopContents"/> ou <see cref="ShopRejected"/>.
/// </summary>
/// <param name="OwnerEntityId">Id da entidade do dono da loja.</param>
[MemoryPackable]
public sealed partial record ShopView(int OwnerEntityId) : IClientMessage;

/// <summary>
/// Negócio numa loja de jogador: compra (loja de venda) ou venda (loja de
/// compra) de uma entrada. Leva o id da loja e o preço vistos; mudança de
/// qualquer um é <see cref="ShopRejectReason.ShopChanged"/>.
/// </summary>
/// <param name="OwnerEntityId">Id da entidade do dono da loja.</param>
/// <param name="ShopId">Id da loja vista.</param>
/// <param name="ListingIndex">Índice da entrada na lista vista.</param>
/// <param name="Quantity">Quantidade a negociar.</param>
/// <param name="UnitPrice">Preço unitário visto.</param>
[MemoryPackable]
public sealed partial record ShopDeal(
    int OwnerEntityId, int ShopId, int ListingIndex, int Quantity, int UnitPrice) : IClientMessage;

/// <summary>
/// Placa de loja sobre um jogador, a quem vê o tile (inclusive o dono).
/// Título vazio: a loja fechou.
/// </summary>
/// <param name="EntityId">Id da entidade do dono.</param>
/// <param name="Kind">Venda ou compra; <see cref="PlayerShopKind.Unknown"/> com título vazio.</param>
/// <param name="Title">Título da loja; vazio quando ela fechou.</param>
[MemoryPackable]
public sealed partial record ShopSign(int EntityId, PlayerShopKind Kind, string Title) : IServerMessage;

/// <summary>
/// Conteúdo de uma loja de jogador, a quem pediu para ver, ao dono na
/// abertura e aos dois lados depois de cada negócio.
/// </summary>
/// <param name="OwnerEntityId">Id da entidade do dono.</param>
/// <param name="ShopId">Id da loja (muda a cada abertura).</param>
/// <param name="Kind">Venda ou compra.</param>
/// <param name="Title">Título da loja.</param>
/// <param name="OwnerName">Nome do dono.</param>
/// <param name="Listings">Entradas com o que resta de cada uma (0 quando esgotada), na ordem da abertura.</param>
[MemoryPackable]
public sealed partial record ShopContents(
    int OwnerEntityId,
    int ShopId,
    PlayerShopKind Kind,
    string Title,
    string OwnerName,
    ShopListing[] Listings) : IServerMessage
{
    /// <summary>Igualdade pelo conteúdo, inclusive o das entradas (em ordem).</summary>
    public bool Equals(ShopContents? other) =>
        other is not null
        && OwnerEntityId == other.OwnerEntityId
        && ShopId == other.ShopId
        && Kind == other.Kind
        && string.Equals(Title, other.Title, StringComparison.Ordinal)
        && string.Equals(OwnerName, other.OwnerName, StringComparison.Ordinal)
        && (Listings ?? []).SequenceEqual(other.Listings ?? []);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(OwnerEntityId);
        hash.Add(ShopId);
        hash.Add(Kind);
        hash.Add(Title, StringComparer.Ordinal);
        hash.Add(OwnerName, StringComparer.Ordinal);
        foreach (var listing in Listings ?? [])
        {
            hash.Add(listing);
        }

        return hash.ToHashCode();
    }

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("OwnerEntityId = ").Append(OwnerEntityId)
            .Append(", ShopId = ").Append(ShopId)
            .Append(", Kind = ").Append(Kind)
            .Append(", Title = ").Append(Title)
            .Append(", OwnerName = ").Append(OwnerName)
            .Append(", Listings = [").AppendJoin<ShopListing>(", ", Listings ?? []).Append(']');
        return true;
    }
}

/// <summary>Por que a loja do próprio jogador fechou.</summary>
public enum ShopCloseReason : byte
{
    /// <summary>Motivo não especificado.</summary>
    Unknown = 0,

    /// <summary>O dono fechou.</summary>
    Closed = 1,

    /// <summary>O dono se moveu (ou saiu da zona).</summary>
    Moved = 2,

    /// <summary>O dono morreu.</summary>
    Died = 3,

    /// <summary>Todas as entradas foram negociadas.</summary>
    Completed = 4,
}

/// <summary>A loja do próprio jogador fechou. Só o dono recebe.</summary>
/// <param name="Reason">Motivo.</param>
[MemoryPackable]
public sealed partial record ShopClosed(ShopCloseReason Reason) : IServerMessage;

/// <summary>Motivo da recusa de um pedido de loja de jogador.</summary>
public enum ShopRejectReason : byte
{
    /// <summary>Motivo não especificado.</summary>
    Unknown = 0,

    /// <summary>Tipo de loja inválido.</summary>
    InvalidKind = 1,

    /// <summary>O próprio jogador está morto.</summary>
    Dead = 2,

    /// <summary>Fora de zona segura.</summary>
    NotInSafeZone = 3,

    /// <summary>O próprio jogador está em combate.</summary>
    InCombat = 4,

    /// <summary>O jogador já tem loja aberta.</summary>
    AlreadyOpen = 5,

    /// <summary>O jogador está numa troca ou tem pedido de troca pendente.</summary>
    Busy = 6,

    /// <summary>Título vazio, longo demais ou com caractere de controle.</summary>
    InvalidTitle = 7,

    /// <summary>Nenhuma entrada.</summary>
    NoListings = 8,

    /// <summary>Entradas demais.</summary>
    TooManyListings = 9,

    /// <summary>Quantidade menor que 1.</summary>
    InvalidQuantity = 10,

    /// <summary>Preço unitário fora do intervalo.</summary>
    InvalidPrice = 11,

    /// <summary>Preço × quantidade de uma entrada alto demais.</summary>
    TotalTooHigh = 12,

    /// <summary>Item inexistente, de missão ou o próprio ouro.</summary>
    ItemNotTradable = 13,

    /// <summary>O mesmo item em duas entradas.</summary>
    DuplicateItem = 14,

    /// <summary>O inventário não tem a quantidade.</summary>
    NotEnough = 15,

    /// <summary>Ouro insuficiente.</summary>
    NotEnoughGold = 16,

    /// <summary>A entidade não tem loja aberta.</summary>
    ShopNotFound = 17,

    /// <summary>Outra zona ou longe demais.</summary>
    TooFar = 18,

    /// <summary>A loja mudou (id, índice ou preço); confira de novo.</summary>
    ShopChanged = 19,

    /// <summary>O jogador tentou negociar na própria loja.</summary>
    OwnShop = 20,

    /// <summary>A entrada não tem tantas unidades.</summary>
    SoldOut = 21,

    /// <summary>O dono não tem mais o item ou o ouro.</summary>
    OwnerUnavailable = 22,

    /// <summary>O inventário de quem pediu está cheio.</summary>
    InventoryFull = 23,

    /// <summary>O inventário do dono está cheio.</summary>
    OwnerInventoryFull = 24,
}

/// <summary>O pedido de loja foi recusado. Só quem pediu recebe; nada mudou.</summary>
/// <param name="Reason">Motivo.</param>
[MemoryPackable]
public sealed partial record ShopRejected(ShopRejectReason Reason) : IServerMessage;

/// <summary>Um negócio numa loja de jogador foi feito. Os dois lados recebem.</summary>
/// <param name="OwnerEntityId">Id da entidade do dono da loja.</param>
/// <param name="ItemId">Id do item negociado.</param>
/// <param name="Quantity">Quantidade negociada.</param>
/// <param name="Total">Preço × quantidade, em ouro.</param>
/// <param name="Tax">Taxa descontada de quem recebeu o ouro.</param>
/// <param name="OtherName">Nome do outro lado.</param>
/// <param name="IsOwner">Se quem recebe é o dono da loja.</param>
[MemoryPackable]
public sealed partial record ShopDealCompleted(
    int OwnerEntityId,
    string ItemId,
    int Quantity,
    int Total,
    int Tax,
    string OtherName,
    bool IsOwner) : IServerMessage;

/// <summary>
/// Pedido de atacar um jogador de propósito (o item "Atacar" do menu do
/// botão direito; ver <c>docs/tecnico/pvp.md</c>). Escolhe o alvo como o
/// <see cref="SelectTarget"/> e o marca como forçado: o ataque básico e as
/// skills de alvo único passam a valer contra ele mesmo sem marcação nem
/// karma, enquanto o alvo não mudar. Vale só para jogador visível na zona;
/// alvo inválido é ignorado sem resposta.
/// </summary>
/// <param name="EntityId">Id da entidade do jogador.</param>
[MemoryPackable]
public sealed partial record ForceAttack(int EntityId) : IClientMessage;

/// <summary>
/// Status de PvP de um jogador (cor do nome), a quem vê o tile, inclusive o
/// próprio. Sai quando o status muda e, para quem passa a ver um jogador
/// marcado ou com karma, logo depois do <see cref="EntityAppearance"/> e do
/// <see cref="ShopSign"/> dele.
/// </summary>
/// <param name="EntityId">Id da entidade do jogador.</param>
/// <param name="Status">Status novo.</param>
[MemoryPackable]
public sealed partial record EntityPvpStatus(int EntityId, Valdren.Shared.Pvp.PvpStatus Status) : IServerMessage;

/// <summary>O karma do jogador, só a ele: na entrada no jogo e a cada mudança.</summary>
/// <param name="Karma">Karma atual (0 é sem karma).</param>
[MemoryPackable]
public sealed partial record KarmaChanged(int Karma) : IServerMessage;

/// <summary>
/// O jogador com karma derrubou um item ao morrer; o item ficou no chão, no
/// tile da morte, sem dono. Só o próprio recebe.
/// </summary>
/// <param name="ItemId">Id do item (de <c>data/items.json</c>).</param>
/// <param name="Quantity">Quantidade (a pilha inteira do espaço).</param>
[MemoryPackable]
public sealed partial record ItemDroppedOnDeath(string ItemId, int Quantity) : IServerMessage;
