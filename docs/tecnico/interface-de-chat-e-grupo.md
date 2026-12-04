# Interface de chat e grupo no cliente

Data: 2026-12-02

Status: tarefa 7.3 (issue #71), que fecha o marco 7 de `docs/tecnico/2026-12-01-plano-primeiro-entregavel.md`. Chat local e de grupo e grupo de até 5 jogadores são **decididos** no design da base (`docs/design/2026-11-30-base-do-jogo.md`, Multijogador). Posições, cores, teclas e textos são **provisórios**: ver `docs/design/2026-12-02-valores-provisorios-interface-de-chat-e-grupo.md`.

O servidor e o protocolo **não mudaram** nesta tarefa (o protocolo estava na versão 17; hoje está na 20): o cliente usa só o que as tarefas 7.1 (`docs/tecnico/chat.md`) e 7.2 (`docs/tecnico/grupo.md`) já enviam. Regra herdada da interface de missões: **o cliente não deduz**, só mostra o que o servidor mandou. A lógica testável fica em `Valdren.Shared` (sem Godot, com testes); as cenas do Godot só desenham e avisam a cena principal (`client/Main.cs`) por eventos.

## Peças

| Peça | Onde | O que faz |
| --- | --- | --- |
| `ChatCommandParser` | `src/Valdren.Shared/Chat/ChatCommandParser.cs` | Interpreta a linha digitada. |
| `ChatLine`, `ChatLog` | `src/Valdren.Shared/Chat/ChatLine.cs`, `ChatLog.cs` | Linha do histórico (local, grupo, sistema, aviso) e as últimas 100 linhas. |
| `ChatDisplay` | `src/Valdren.Shared/Chat/ChatDisplay.cs` | Limpeza só de exibição e o texto de cada linha. |
| `ChatClientTexts` | `src/Valdren.Shared/Chat/ChatClientTexts.cs` | Textos do cliente (recusas, convites, comandos, rótulos). `ChatTexts`, do servidor, não muda. |
| `ClientPartyState` | `src/Valdren.Shared/Parties/ClientPartyState.cs` | Grupo e convite pendente como o servidor mandou. |
| `PartyMapPoints` | `src/Valdren.Shared/Parties/PartyMapPoints.cs` | Quais membros vão ao minimapa. |
| `ChatWindow` | `client/Screens/ChatWindow.tscn` e `.cs` | Histórico e caixa de digitação. |
| `PartyFrame` | `client/Screens/PartyFrame.tscn` e `.cs` | Quadro do grupo. |
| `PartyInviteDialog` | `client/Screens/PartyInviteDialog.tscn` e `.cs` | Convite recebido. |

O chat e o quadro ficam na camada do HUD; o convite, na camada das janelas. As três cenas são carregadas no `_Ready` do `Main`, sem mudar o `Main.tscn`.

## Chat

**Abrir e digitar.** Em jogo, sem a tela de carregamento e sem outro campo de texto em foco, Enter (ou o Enter do teclado numérico) abre a caixa. Enquanto ela está aberta, a própria janela trata as teclas no `_Input`, antes do resto do jogo: Enter envia (a caixa limpa, fecha e devolve o foco ao jogo), Esc cancela (limpa e fecha) e Tab é ignorado; as três são marcadas como tratadas, para o Esc não descer à cadeia do `Main` (mira, diálogo, diário, janelas, alvo). Nenhum atalho do jogo (1 a 5, I, C, L, M, F, Tab, Esc) age durante a digitação. O movimento: `MovementInput.TryGetChange(blocked, ...)` recebe `IsTyping`; bloqueado, a direção tratada é `None`, então quem andava manda `MoveIntent(None)` uma vez e WASD não move; ao fechar a caixa, a direção segurada volta a ser enviada.

**Comandos.** A linha passa pelo `ChatCommandParser`. Comando só no início da linha (depois de espaços), sem diferenciar maiúsculas e seguido de espaço ou do fim da linha (`/grupo` é desconhecido, não `/g`):

| Linha | Resultado |
| --- | --- |
| Vazia ou só espaços | Nada. |
| Texto sem barra | `SendChatMessage(Local, texto)`, texto já limpo por `ChatRules.Clean`. |
| `/g <texto>` | `SendChatMessage(Party, texto)`. Sem grupo, o servidor responde `NotInParty`. |
| `/convidar <nome>` | `PartyInvite(0, nome)` com a primeira palavra; o cliente não valida o nome (o servidor responde `TargetNotFound`). Aviso "Convite enviado para <nome>." |
| `/sair` | `PartyLeave`; o resto da linha é ignorado. |
| `/recolher` | `SetAutoLoot` com o contrário do estado atual (auto-loot, #231); o resto da linha é ignorado. A linha de aviso vem com o `AutoLootState` do servidor. Ver `docs/tecnico/2026-12-04-auto-loot.md`. |
| `/cacar` ou `/caçar` | Liga o macro de caça, ou o desliga se já está ligado (#232); o comando não vai ao servidor, e o macro manda só os pedidos normais das teclas. O resto da linha é ignorado. Ver `docs/tecnico/macro-de-caca.md`. |
| `/trocar <nome>` | `TradeRequest(0, nome)` com a primeira palavra (troca entre jogadores, #236); o cliente não valida o nome. Aviso "Pedido de troca enviado a <nome>." Ver `docs/tecnico/2026-12-04-troca-entre-jogadores.md`. |
| `/loja` | Abre a montagem da própria loja de jogador, ou, com a loja já aberta, pede o conteúdo dela e abre a janela do dono (#237); o resto da linha é ignorado. Ver `docs/tecnico/2026-12-04-lojas-de-jogador.md`. |
| `/g`, `/convidar` ou `/trocar` sem argumento | Só aviso no chat (`/trocar`: "Use /trocar <nome>."). |
| Outra palavra com `/` | Só aviso de comando desconhecido. |
| Texto local ou de grupo com mais de 200 caracteres depois da limpeza | Só aviso de mensagem longa. |

**O que vira linha.** `ChatMessageReceived` (local, grupo ou sistema, pelo `ChatLine.FromMessage`; canal desconhecido vira local); `ChatRejected`, `PartyRejected`, `PartyInviteAnswered` e `PartyLeft` como aviso, com os textos de `ChatClientTexts`; `AutoLootState` e `ItemLooted` como aviso, com os textos de `LootTexts` (#231); `TradeClosed` e `TradeRejected` como aviso e o pedido de troca recebido como linha de sistema, com os textos de `TradeTexts` (#236); `ShopRejected`, `ShopClosed`, `ShopDealCompleted` e o fechamento da loja vista como aviso, com os textos de `ShopTexts` (#237); o convite recebido como linha de sistema; os avisos dos comandos, do convite enviado e do membro longe. Cada tipo tem a sua cor.

**Sem BBCode e sem quebra.** O histórico é um `RichTextLabel` com `BbcodeEnabled` falso, e o texto entra só com `PushColor`, `AddText`, `Pop` e `Newline`, nunca com `AppendText`: nome ou texto de jogador nunca vira formatação. Antes de entrar, nome e texto passam por `ChatDisplay.Sanitize`, que troca por espaço todo `char.IsControl` e os separadores U+2028 e U+2029, para nenhuma linha quebrar. Essa limpeza é só de exibição; nada mais é removido. Desde a #130, o servidor (`ChatRules.Clean`) já remove os caracteres invisíveis e de direção (controles bidirecionais, como U+202E, largura zero e os separadores U+2028 e U+2029; lista em `docs/tecnico/chat.md`); a exibição continua trocando os controles e U+2028/U+2029 por espaço, como defesa.

**Histórico.** `ChatLog` guarda as últimas 100 linhas; a 101.ª tira a mais antiga. A janela se refaz a cada linha nova e rola até o fim. O histórico não pega o clique do mundo.

## Grupo

**Estado.** `ClientPartyState.Apply(PartyState)` troca líder e membros, na ordem recebida; `PartyLeft` limpa. O quadro e o minimapa são refeitos a cada `PartyState` (o servidor manda um por segundo e na hora de cada mudança).

**Quadro.** No canto superior esquerdo, escondido sem grupo. Título "Grupo", uma linha por membro na ordem do grupo (o próprio incluído, marcado "(você)"), com nome, "(líder)" no líder, classe (`ClientGameData.ClassDisplayName`), nível e barras de vida e mana em milésimos; membro em outra zona mostra "em <zona>" e fica esmaecido. Botão "Sair do grupo" manda `PartyLeave`. Clique esquerdo na linha de outro membro: com boneco na zona atual (na área de interesse), vira o alvo (`SelectTarget`); sem boneco, aviso "Esse membro está longe demais."; clique no próprio não faz nada. Botão direito na linha de outro membro, só quando o último `PartyState` diz que o próprio é o líder, abre o menu "Passar a liderança" (`PartyPromote`) e "Expulsar do grupo" (`PartyKick`), sem confirmação.

**Convite recebido.** `PartyInviteReceived` guarda o convite, mostra o painel com Aceitar e Recusar (`PartyInviteResponse(true/false)`) e a linha de sistema. O painel some ao responder; ao receber `PartyInviteAnswered` com o nome de quem convidou; com um `PartyState` que traz o próprio; com `PartyRejected` de `NoInvite` ou `InviterUnavailable`; e sozinho quando passa o `ExpiresInSeconds`. Esc não o fecha.

**Convite pelo mundo.** Botão direito no mundo usa o mesmo `EntityPicking.PickAt` do clique esquerdo. Sobre outro jogador (`EntityKind.Player`, não o próprio), abre o menu com "Convidar para o grupo", que manda `PartyInvite(entityId, null)` e o aviso "Convite enviado para <nome>.", e, desde a #236, "Propor troca", que manda `TradeRequest(entityId, null)` e o aviso "Pedido de troca enviado a <nome>." (ver `docs/tecnico/2026-12-04-troca-entre-jogadores.md`), e, desde a #237, "Ver loja", ativo só quando o jogador tem placa de loja, que manda `ShopView(entityId)` (ver `docs/tecnico/2026-12-04-lojas-de-jogador.md`), e, desde a #238, "Atacar", sempre ativo, que manda `ForceAttack(entityId)` e marca o alvo local (ver `docs/tecnico/pvp.md`). Em monstro, NPC, item de coleta, no próprio boneco ou no chão, nenhum menu.

**Minimapa.** `PartyMapPoints.MembersToShow` escolhe os outros membros (sem o próprio) cuja zona é igual à atual (comparação ordinal). A posição é a do boneco quando ele está na área de interesse (suave) e, senão, o tile do último `PartyState`. O `Minimap` desenha cada um como ponto azul claro com contorno, por baixo do marcador do próprio jogador; refeito a cada quadro, a cada `PartyState` e na troca de zona. Membros em outra zona não aparecem.

## Sessão e zona

- Volta ao login: histórico, grupo e convite são limpos e as três cenas somem.
- Troca de zona: histórico e grupo ficam; o quadro (zona de cada membro) e o minimapa são refeitos.

## Testes

- `tests/Valdren.Tests/ChatCommandParserTests.cs`: vazio, texto local limpo, `/g` (maiúsculas, sem texto, `/grupo`), `/convidar` (primeira palavra, sem nome), `/sair` com ou sem resto, `/recolher` (maiúsculas, espaços antes, resto ignorado), `/cacar` e `/caçar` (maiúsculas, resto ignorado), `/trocar` (primeira palavra, maiúsculas, espaços antes, sem nome), `/loja` (maiúsculas, espaços antes, resto ignorado), desconhecido, 200 aceitos e 201 recusados (local e grupo, depois da limpeza), controles removidos.
- `tests/Valdren.Tests/ChatLogTests.cs`: ordem, limite de 100, `Clear`, `FromMessage` para local, grupo, sistema e canal desconhecido.
- `tests/Valdren.Tests/ChatDisplayTests.cs`: U+2028, U+2029, controles viram espaço; U+202E e U+200B continuam; formato de cada tipo.
- `tests/Valdren.Tests/ChatClientTextsTests.cs`: texto para todo valor dos enums (inclusive fora deles), nomes nos textos e os textos provisórios exatos.
- `tests/Valdren.Tests/ClientPartyStateTests.cs`: troca completa, ordem e líder, `PartyLeft`, `IsLeader`, `TryGetMember`, convite e `Clear`.
- `tests/Valdren.Tests/PartyMapPointsTests.cs`: só outros membros da zona atual, na ordem do grupo; zona nula ou sem grupo, vazio.

As cenas do Godot não têm teste automático: o roteiro manual está no PR da tarefa.

## O que fica fora

- Abas e filtros de canal, rolagem do histórico com o mouse e redimensionar a janela.
- Emojis, links de item no chat e sussurro (e outros canais: global, guilda, comércio).
- Confirmação antes de expulsar ou sair do grupo.
