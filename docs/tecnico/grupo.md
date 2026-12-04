# Grupo

Data: 2026-12-02

Status: regras da tarefa 7.2 (issue #70), marco 7 de `docs/tecnico/2026-12-01-plano-primeiro-entregavel.md`. O grupo de até 5 jogadores com experiência e progresso de missão compartilhados é **decidido** no design da base (`docs/design/2026-11-30-base-do-jogo.md`, Multijogador) e no plano técnico. Os números e as escolhas de regra são **provisórios**: ver `docs/design/2026-12-02-valores-provisorios-grupo.md`. A interface do grupo no cliente (quadro do grupo e minimapa) é da tarefa 7.3.

## Onde está o código

| Parte | Arquivo |
| --- | --- |
| Regras puras (constantes, divisão da experiência, milésimos) | `src/Valdren.Shared/Parties/PartyRules.cs` |
| Mensagens e versão do protocolo | `src/Valdren.Shared/Messages/Messages.cs`, `src/Valdren.Shared/Protocol.cs` |
| Grupos, convites, líder, saída, desconexão e estado | `src/Valdren.Server/Parties/PartyManager.cs` |
| Consulta de membros (zona) e diretório dos jogadores (gerenciador) | `src/Valdren.Server/Parties/IPartyLookup.cs` |
| Índice por nome dos personagens em jogo | `src/Valdren.Server/Characters/OnlineCharacters.cs` (`TryGetByName`) |
| Elegíveis no abate e um `MonsterKill` por elegível | `src/Valdren.Server/World/Zone.Monsters.cs`, `MonsterKill.cs` (`PartySize`) |
| `derrotar`, `chefe` e quedas para cada elegível (o `chefe` de chefe e a queda de item de missão dele vão também para a tabela de dano, ver `docs/tecnico/chefes.md`) | `src/Valdren.Server/World/Zone.Quests.cs`, `Zone.Bosses.cs` |
| Consulta de grupos nas zonas, jogador por entidade | `src/Valdren.Server/World/Zone.cs`, `World.cs` |
| Comandos, desconexão, expiração e estado periódico | `src/Valdren.Server/GameStep.cs` |

O grupo vive só na memória, na thread do ciclo: **sem banco, sem migração** e sem mudança no `CharacterSnapshot`. A última migração continua `20261202190000_AddCharacterQuests`. Desconectar tira o jogador do grupo.

## Grupo

- Um grupo tem de 2 a 5 membros (`PartyRules.MaxMembers`), em **ordem de entrada**, e um líder. A ordem nunca muda, nem na passagem de liderança.
- O grupo vale entre zonas e não muda na troca de zona, na morte nem no renascimento.
- Membros e alvos de expulsão e liderança são apontados pelo **id de entidade** (o mundo usa um alocador único, e o id se mantém na troca de zona e no renascimento).

## Convidar (`PartyInvite`)

O convidado é, com `EntityId > 0`, o jogador com esse id de entidade na **mesma zona** de quem convida (entidade que não é jogador conta como não achada); com `EntityId = 0`, o personagem em jogo cujo nome normalizado (`CharacterNameRules.Normalize`, a regra da unicidade no banco) é igual ao `Name`, em **qualquer zona**.

Recusas, nesta ordem, com `PartyRejected(motivo)` só a quem convidou, sem mudar nada:

1. convidado inexistente ou fora do jogo → `TargetNotFound`;
2. o próprio → `CannotInviteSelf`;
3. quem convida está num grupo e não é o líder → `NotLeader`;
4. o convidado já está num grupo → `TargetInParty`;
5. o convidado já tem um convite pendente → `TargetHasInvite`;
6. o grupo de quem convida já tem 5 membros → `PartyFull`.

Aceito: o convite fica pendente por 30 s (`PartyRules.InviteTimeout`) e o convidado recebe `PartyInviteReceived(entidade de quem convidou, nome, 30)`. Quem convida não recebe nada no envio. Cada convidado tem no máximo um convite pendente; quem convida pode ter vários (um por convidado).

## Responder (`PartyInviteResponse`)

- Sem convite pendente → `PartyRejected(NoInvite)`.
- Recusa: o convite some e quem convidou recebe `PartyInviteAnswered(nome do convidado, Declined)`.
- Aceite: o convite some e tudo é conferido de novo. Quem convidou saiu do jogo ou entrou num grupo como membro comum → `InviterUnavailable`; o convidado entrou num grupo enquanto esperava → `TargetInParty`; o grupo encheu → `PartyFull` (as três só ao convidado). Senão, se quem convidou não tinha grupo, nasce o grupo `[quem convidou, convidado]` com quem convidou de líder; se tinha, o convidado entra no fim. Todos os membros recebem o `PartyState` na hora.

## Expirar

A cada passo, convite com `agora ≥ prazo` some (na ordem de criação) e os dois lados recebem `PartyInviteAnswered(nome do outro, Expired)`, primeiro quem convidou. Responder depois dá `NoInvite`.

## Sair, expulsar e passar a liderança

- **Sair** (`PartyLeave`): fora de grupo → `NotInParty`. Quem sai recebe `PartyLeft(Left)`.
- **Expulsar** (`PartyKick`): recusas, nesta ordem, `NotInParty`, `NotLeader` e `NotMember` (alvo fora do grupo ou o próprio líder). Aceito: o expulso recebe `PartyLeft(Kicked)`.
- **Passar a liderança** (`PartyPromote`): mesmas recusas da expulsão. Aceito: o alvo vira líder e todos recebem o `PartyState`.
- Depois de uma saída ou expulsão: se quem saiu era o líder, o membro **mais antigo** que fica vira líder; se sobra um só, o grupo se desfaz e ele recebe `PartyLeft(Disbanded)`; senão, quem fica recebe o `PartyState`.

## Desconexão

No `Disconnected`, depois do salvamento da cópia e antes de tirar a sessão do mundo, o `PartyManager.Remove` tira o jogador do grupo **no mesmo passo**, como na saída, mas sem mensagem para ele (a sessão já fechou): quem fica recebe o `PartyState` sem ele (ou `Disbanded`, se sobrar um). Os convites pendentes dele, enviados e recebidos, somem em silêncio; quem tinha um convite dele e responder depois recebe `NoInvite`.

Comando de grupo de sessão fora do jogo é ignorado sem resposta.

## Estado do grupo (`PartyState`)

`PartyState(LeaderEntityId, Members)` com um `PartyMemberState(EntityId, Name, ClassId, Level, HpPermille, MpPermille, ZoneId, X, Y)` por membro, em ordem de entrada (o próprio jogador incluído). Nome, classe e nível vêm do personagem em jogo; vida e mana em milésimos (`PartyRules.Permille`: 0 a 1000, arredondado para cima enquanto houver valor, máximo 0 dá 0); zona e tile vêm do mundo.

Vai a **todos os membros**, fora da área de interesse (membro em outra zona também aparece):

- uma vez por segundo (`PartyRules.StateInterval`), no `GameStep`, depois da regeneração do passo;
- na hora, a cada mudança de membros (aceite, saída, expulsão, desconexão) ou de líder.

## Experiência do abate em grupo

A regra de quem recebe o abate não muda (`docs/tecnico/progressao.md`: mais dano efetivo, vivo, na zona). Depois dela, a zona junta os **elegíveis** (`Zone.FindKillSharers`):

1. quem recebe, sempre primeiro;
2. os outros membros do grupo dele, **na ordem do grupo**, que estão **nesta zona**, **vivos** e a até **30 tiles** (`PartyRules.ShareRangeTiles`, Chebyshev, `TileDistance.Chebyshev`) do tile do monstro no momento da morte.

Com `n` elegíveis, cada um ganha um `MonsterKill` com `BaseExperience = PartyRules.ShareBaseExperience(base, n)` e `PartySize = n`:

- `total = ⌊base × (100 + 10 × (n − 1)) / 100⌋` (bônus de 10 % por membro além do primeiro);
- `parte = ⌊total / n⌋`, com mínimo 1 quando a base é maior que 0;
- com `n = 1` (sem grupo, ou ninguém perto) a base fica igual: o jogo solo é o de antes.

O `GameStep.ApplyKill` não mudou: para cada `MonsterKill` aplica a redução por diferença de nível **do membro** (`ExperienceRules.KillExperience`), envia o `ExperienceGained` a ele e salva quem subiu. Membro no nível 30 conta na divisão, mas não ganha. Membro longe, em outra zona ou morto não recebe nada e não conta em `n`.

Exemplo: base 100, dois elegíveis → total 110, parte 55 para cada; cinco elegíveis → total 140, parte 28.

### Bônus de grupo da zona (#239)

**Decidido por delegação, a revisar** (2026-12-04, #239). Uma zona pode ter bônus de grupo, pelas propriedades de mapa `bonus_grupo_xp` e `bonus_grupo_loot` (tipo `int`, de 0 a 500, ver `docs/tecnico/formato-de-zona.md`), lidas em `ZoneMap.PartyBonus` e guardadas pela zona (`Zone.PartyBonus`). Ausentes são 0. Hoje só a Guarnição Caída tem bônus (+30 de experiência, +50 % de loot; valores **provisórios** em `docs/design/2026-12-04-valores-provisorios-pontos-de-caca.md`).

O bônus só vale com **2 ou mais elegíveis**; solo, nada muda em zona nenhuma.

- **Experiência:** `PartyRules.ShareBaseExperience(base, n, bônus_xp)` soma o bônus da zona ao bônus por membro: `total = ⌊base × (100 + 10 × (n − 1) + bônus_xp) / 100⌋`, `parte = ⌊total / n⌋` (mínimo 1). Na Guarnição, dois elegíveis ficam com 140 % da base no total (70 % cada); cinco, com 170 % (34 % cada).
- **Loot:** a chance de cada item de `drops` do monstro vira `PartyRules.BonusedDropChance(chance, n, bônus_loot)` = min(100, ⌊chance × (100 + bônus_loot) / 100⌋), sorteada por cada elegível (ver "Loot dos monstros" em `docs/tecnico/monstros.md`).
- **Ouro:** sem bônus. O ouro do abate segue a regra da #237 (`EconomyRules.GoldShare`, dividido entre os elegíveis), em qualquer zona.

A zona recebe a consulta de grupos por `Zone.SetParties(IPartyLookup?)`; nulo (o padrão, e o caso dos testes de zona antigos) é todo mundo solo. O `GameStep` cria o `PartyManager` com o relógio do ciclo e o entrega ao `GameWorld.SetParties`, que o repassa a todas as zonas.

## Missões em grupo

`Zone.OnMonsterKilled` roda para cada elegível, na mesma ordem:

- `derrotar` avança para quem tem a missão ativa (inclusive uma `repetivel`, que enquanto ativa é uma missão como as outras; o conteúdo atual é só `principal` desde a #222, mas o motor aceita as três categorias); o `chefe` de monstro que não é chefe avança junto;
- em monstro que não é chefe, cada um sorteia as **próprias** quedas de item de missão (só objetivo `coletar` incompleto de missão ativa), pelo sorteio injetável da zona, na ordem dos elegíveis.

Logo depois das missões de cada elegível vêm o ouro dele (#237) e os `drops` do monstro dele (#239), nessa ordem.

O `chefe` de um chefe (tarefa 8.7, **provisório**) vem antes e por outro caminho (`Zone.OnBossCredited`): avança, uma vez por jogador, para cada jogador da **tabela de dano** do chefe ainda na zona (vivo ou morto), mesmo sem grupo com quem recebeu, e para os elegíveis do grupo que não bateram. Logo depois do `chefe` de cada um, sai para ele a queda de item de missão do chefe, uma vez só (**decidido** pelo dono, #132); os elegíveis não a sorteiam de novo no `OnMonsterKilled`. Ver `docs/tecnico/chefes.md`.

`falar`, `ir_ate`, `coletar` no chão e a entrega (com a recompensa) não mudam: cada um entrega a própria missão. Ver `docs/tecnico/missoes.md`.

## Protocolo, versão 16

`Protocol.Version` subiu de 15 para **16**. Nenhuma tag antiga mudou. O `HandshakeGate` já deixa passar as mensagens de jogo dentro do jogo, sem mudança.

| Mensagem | Tag | Direção | Conteúdo |
| --- | --- | --- | --- |
| `PartyInvite` | 18 | cliente → servidor | `EntityId` (`int`, 0 = usar o nome), `Name` (`string?`) |
| `PartyInviteResponse` | 19 | cliente → servidor | `Accept` (`bool`) |
| `PartyLeave` | 20 | cliente → servidor | — |
| `PartyKick` | 21 | cliente → servidor | `MemberEntityId` |
| `PartyPromote` | 22 | cliente → servidor | `MemberEntityId` |
| `PartyInviteReceived` | 139 | servidor → só o convidado | `InviterEntityId`, `InviterName`, `ExpiresInSeconds` |
| `PartyInviteAnswered` | 140 | servidor → só o jogador | `Name` (o outro lado do convite), `Outcome` (`PartyInviteOutcome : byte`: `Unknown = 0`, `Declined = 1`, `Expired = 2`) |
| `PartyRejected` | 141 | servidor → só quem pediu | `Reason` (`PartyRejectReason : byte`: `Unknown = 0`, `TargetNotFound = 1`, `CannotInviteSelf = 2`, `NotLeader = 3`, `TargetInParty = 4`, `TargetHasInvite = 5`, `PartyFull = 6`, `NoInvite = 7`, `InviterUnavailable = 8`, `NotInParty = 9`, `NotMember = 10`) |
| `PartyState` | 142 | servidor → cada membro | `LeaderEntityId`, `Members`: lista de `PartyMemberState(EntityId, Name, ClassId, Level, HpPermille, MpPermille, ZoneId, X, Y)` em ordem de entrada; igualdade pelo conteúdo, como o `ActiveQuests` |
| `PartyLeft` | 143 | servidor → só quem deixou o grupo | `Reason` (`PartyLeftReason : byte`: `Unknown = 0`, `Left = 1`, `Kicked = 2`, `Disbanded = 3`) |

## Ordem no passo

Os cinco comandos de grupo são tratados com os outros comandos, antes do passo do mundo. Depois da fila: `PartyManager.Expire` (convites vencidos), o handshake e o passo do mundo. Depois do passo do mundo, na ordem de `docs/tecnico/progressao.md`, com o `PartyState` periódico logo depois da regeneração e antes do salvamento periódico.

## Testes

- `tests/Valdren.Tests/PartyRulesTests.cs`: divisão (1 membro igual à base, 2, 3 e 5 membros, arredondamento, mínimo 1, base 0, `n` inválido), bônus de grupo da zona na divisão e na chance de loot (#239) e milésimos.
- `tests/Valdren.Tests/PartyManagerTests.cs` (`PartyManager` com `FakeClock` e diretório falso): convite por entidade e por nome, cada recusa e a ordem delas, aceite criando o grupo e entrando no fim, recusa, expiração em 30 s, `NoInvite`, `PartyFull` no aceite atrasado, `InviterUnavailable`, saída do líder e do membro, grupo de dois se desfazendo, expulsão, passar a liderança, desconexão (com os convites somindo) e o estado de todos os grupos.
- `tests/Valdren.Tests/PartyStepTests.cs` (zona e `GameStep` sem rede): divisão só com membros vivos, na zona e a até 30 tiles (30 entra, 31 não), abate solo igual ao de antes, `derrotar` e queda de item para cada elegível com a missão, comandos pelas mensagens, convite por nome entre zonas, estado a cada segundo com membros em zonas diferentes, expiração, desconexão no mesmo passo, o `derrotar` de uma missão real avançando para dois membros (a `coelhos-dos-pastos`; era a repetível `javalis-nas-cercas`, que saiu dos dados na #222), o grupo intacto depois de morte e renascimento (com troca de zona), vida e mana em milésimos e, desde a #239, o abate em grupo numa zona com bônus (e solo nela, sem bônus). O loot com bônus está em `MonsterDropTests.cs`.
- `MessageCodecTests` (tags 18 a 22 e 139 a 143, ida e volta, enums, igualdade do `PartyState`) e `ProtocolTests` (versão 16).
- Sem mudança e passando: `ProgressionTests`, `SkillTests` (constroem `MonsterKill` com seis argumentos; `PartySize` tem padrão 1), `QuestTests` e `QuestPersistenceTests` (inclusive os de repetição).

## O que fica fora

- A interface do grupo no cliente (quadro do grupo, convite na tela e membros no minimapa): entrou com a tarefa 7.3 (issue #71), ver `docs/tecnico/interface-de-chat-e-grupo.md`.
- Grupo salvo no banco ou reconstituído depois de desconectar.
- Troca de zona em grupo (todos juntos por uma saída).
- Divisão de saque e de recompensa de missão (a recompensa continua individual).

O chat de grupo entrou com a tarefa 7.1 (issue #69): ver `docs/tecnico/chat.md`.

## Mensagens de sistema no chat de grupo

Desde a tarefa 7.1, depois do `PartyState` ou do `PartyLeft` de cada mudança, o `PartyManager` envia um `ChatMessageReceived(Party, IsSystem = true, 0, "", texto)` (textos em `src/Valdren.Shared/Chat/ChatTexts.cs`, provisórios):

- aceite: "<nome> entrou no grupo." a todos os membros, inclusive quem entrou;
- saída e desconexão: "<nome> saiu do grupo." a quem fica (inclusive o último, depois do `PartyLeft(Disbanded)`); quem saiu não recebe;
- expulsão: "<nome> foi expulso do grupo." a quem fica; o expulso só recebe o `PartyLeft(Kicked)`;
- nova liderança (`PartyPromote`, ou o líder saiu e o mais antigo assumiu, com o grupo ainda existindo): "<nome> agora lidera o grupo." a todos os membros que ficam, depois do texto de saída;
- grupo desfeito: sem texto de liderança.

O nome de cada membro é guardado no grupo na entrada, para o texto sair mesmo quando o jogador já não está no diretório (desconexão). O envio periódico do `PartyState` não gera texto. As regras e as mensagens `Party*` acima não mudaram.
