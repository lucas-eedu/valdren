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
    /// (tag 8) e <c>EntityDamaged</c> (tag 110). Versão 8: experiência, nível,
    /// morte e renascimento; o <c>PlayerStatus</c> passa a levar a experiência
    /// dentro do nível atual, e entram <c>RespawnRequest</c> (tag 9),
    /// <c>ExperienceGained</c> (tag 111), <c>EntityLevelUp</c> (tag 112),
    /// <c>EntityDied</c> (tag 113) e <c>ExperienceLost</c> (tag 114). Versão 9:
    /// sistema de skills; entram <c>UseSkill</c> (tag 10),
    /// <c>UseSkillAtPoint</c> (tag 11), <c>SkillRejected</c> (tag 115),
    /// <c>SkillUsed</c> (tag 116), <c>EntityHealed</c> (tag 117),
    /// <c>EffectApplied</c> (tag 118) e <c>EffectRemoved</c> (tag 119), e o
    /// <c>PlayerStatus</c> passa a levar os atributos efetivos (com os efeitos).
    /// Versão 10: itens e inventário; entram <c>MoveInventoryItem</c> (tag 12),
    /// <c>InventoryState</c> (tag 120), enviado ao entrar no mundo logo depois
    /// do <c>PlayerStatus</c>, e <c>InventorySlotChanged</c> (tag 121).
    /// Versão 11: equipamento; entram <c>EquipItem</c> (tag 13),
    /// <c>UnequipItem</c> (tag 14), <c>EntityAppearance</c> (tag 122), enviado
    /// logo depois do <c>EntitySpawned</c> de cada jogador e a cada troca de
    /// equipamento, e <c>EquipmentRejected</c> (tag 123). Versão 12: NPCs e
    /// diálogo; entram <c>InteractWithEntity</c> (tag 15),
    /// <c>ChooseDialogOption</c> (tag 16), <c>DialogShown</c> (tag 124),
    /// <c>DialogClosed</c> (tag 125) e <c>DialogRejected</c> (tag 126).
    /// Versão 13: mestres de classe e skills aprendidas; entram
    /// <c>SkillLearned</c> (tag 127), <c>SkillLearnRejected</c> (tag 128) e
    /// <c>LearnedSkills</c> (tag 129), enviado ao entrar no mundo logo depois
    /// do <c>PlayerStatus</c> (o <c>InventoryState</c> vem logo depois dele);
    /// o <c>UseSkill</c> passa a exigir skill aprendida. Versão 14: missões;
    /// entram <c>AbandonQuest</c> (tag 17), <c>ActiveQuests</c> (tag 130),
    /// enviado ao entrar no mundo logo depois do <c>InventoryState</c>,
    /// <c>QuestAccepted</c> (131), <c>QuestProgress</c> (132),
    /// <c>QuestCompleted</c> (133), <c>QuestAbandoned</c> (134),
    /// <c>QuestRejected</c> (135), <c>NpcQuestMarker</c> (136), enviado logo
    /// depois do <c>EntitySpawned</c> de cada NPC com marcador, e
    /// <c>GatherRejected</c> (137); <c>EntityKind</c> ganha <c>Gatherable</c> (3).
    /// Versão 15: recompensas de missão; entra <c>QuestRewarded</c> (tag 138),
    /// enviado só ao jogador no passo da entrega, e <c>QuestRejectReason</c>
    /// ganha <c>InventoryFull</c> (11).
    /// Versão 16: grupo; entram <c>PartyInvite</c> (tag 18),
    /// <c>PartyInviteResponse</c> (19), <c>PartyLeave</c> (20),
    /// <c>PartyKick</c> (21), <c>PartyPromote</c> (22),
    /// <c>PartyInviteReceived</c> (139), <c>PartyInviteAnswered</c> (140),
    /// <c>PartyRejected</c> (141), <c>PartyState</c> (142), enviado a cada
    /// membro uma vez por segundo e a cada mudança de membros ou de líder, e
    /// <c>PartyLeft</c> (143).
    /// Versão 17: chat; entram <c>SendChatMessage</c> (tag 23),
    /// <c>ChatMessageReceived</c> (144), entregue no canal local, no de grupo
    /// e nas mensagens de sistema do grupo, e <c>ChatRejected</c> (145), só a
    /// quem mandou.
    /// Versão 18: <c>DialogRejectReason</c> ganha <c>InCombat</c> (5), usado
    /// pela ação de diálogo <c>curar</c>.
    /// Versão 19: entra <c>DeleteCharacterRequest</c> (tag 24),
    /// <c>CharacterOperation</c> ganha <c>Delete</c> (2), <c>RejectReason</c>
    /// ganha <c>DeleteConfirmationMismatch</c> (12) e <c>CharacterSummary</c>
    /// passa a levar o equipamento visível.
    /// Versão 20: entra o <c>CharacterLook</c> na criação
    /// (<c>CreateCharacterRequest</c>), no <c>CharacterSummary</c> e no
    /// <c>EntityAppearance</c>, e <c>RejectReason</c> ganha
    /// <c>InvalidAppearance</c> (13).
    /// Versão 21: entram <c>StatusRequest</c> (tag 25) e <c>ServerStatusReply</c>
    /// (146), consulta do launcher.
    /// Versão 22: auto-loot; entram <c>SetAutoLoot</c> (tag 26),
    /// <c>AutoLootState</c> (147), só a quem pediu, e <c>ItemLooted</c> (148),
    /// só ao dono do loot, com o enum <c>LootDestination</c>; o
    /// <c>GatherRejectReason</c> ganha <c>NotYours</c> (4), para o item no
    /// chão de outro jogador.
    /// Versão 23: barra de ação e consumíveis; entram <c>SetActionBarSlot</c>
    /// (tag 27), <c>MoveActionBarSlot</c> (28), <c>UseItem</c> (29),
    /// <c>ActionBarState</c> (149), enviado ao entrar no mundo logo depois do
    /// <c>InventoryState</c>, <c>ActionBarSlotChanged</c> (150),
    /// <c>ItemUsed</c> (151) e <c>ItemUseRejected</c> (152), com os enums
    /// <c>ActionBarSlotKind</c> e <c>ItemUseRejectReason</c>.
    /// Versão 24: troca direta entre jogadores; entram <c>TradeRequest</c>
    /// (tag 30), <c>TradeRequestResponse</c> (31), <c>TradeSetOffer</c> (32),
    /// <c>TradeConfirm</c> (33), <c>TradeCancel</c> (34),
    /// <c>TradeRequestReceived</c> (153), só ao alvo, <c>TradeOpened</c>
    /// (154), <c>TradeState</c> (155), cada lado com a própria visão,
    /// <c>TradeClosed</c> (156) e <c>TradeRejected</c> (157), só a quem pediu,
    /// com o registro <c>TradeOfferItem</c> e os enums <c>TradeCloseReason</c>
    /// e <c>TradeRejectReason</c>.
    /// Versão 25: lojas de jogador e ouro; entram <c>ShopOpen</c> (tag 35),
    /// <c>ShopClose</c> (36), <c>ShopView</c> (37), <c>ShopDeal</c> (38),
    /// <c>ShopSign</c> (158), a quem vê o tile e logo depois do
    /// <c>EntityAppearance</c> de quem tem loja, <c>ShopContents</c> (159),
    /// <c>ShopClosed</c> (160), só ao dono, <c>ShopRejected</c> (161), só a quem
    /// pediu, e <c>ShopDealCompleted</c> (162), aos dois lados do negócio, com o
    /// registro <c>ShopListing</c> e os enums <c>PlayerShopKind</c>,
    /// <c>ShopRejectReason</c> e <c>ShopCloseReason</c>; os itens ganham o
    /// tipo <c>moeda</c> (o item <c>ouro</c>).
    /// Versão 26: PvP com marcação e karma (ver <c>docs/tecnico/pvp.md</c>);
    /// entram <c>ForceAttack</c> (tag 39), <c>EntityPvpStatus</c> (163), a quem
    /// vê o tile, inclusive o próprio, e logo depois do <c>EntityAppearance</c>
    /// e do <c>ShopSign</c> de quem está marcado ou com karma,
    /// <c>KarmaChanged</c> (164) e <c>ItemDroppedOnDeath</c> (165), só ao
    /// próprio, com o enum <c>PvpStatus</c>; <c>DialogRejectReason</c> ganha
    /// <c>Karma</c> (6).
    /// </summary>
    public const int Version = 26;

    /// <summary>
    /// Tamanho máximo, em bytes, do conteúdo de um quadro (64 KiB),
    /// sem contar os 4 bytes do prefixo de tamanho.
    /// </summary>
    public const int MaxFrameLength = 65536;
}
