# Chat

Data: 2026-12-02

Status: regras da tarefa 7.1 (issue #69), marco 7 de `docs/tecnico/2026-12-01-plano-primeiro-entregavel.md`. "Chat local e chat de grupo" é **decidido** no design da base (`docs/design/2026-11-30-base-do-jogo.md`, Multijogador). Os números, os textos e as escolhas de regra são **provisórios**: ver `docs/design/2026-12-02-valores-provisorios-chat.md`. A caixa de chat no cliente é da tarefa 7.3.

## Onde está o código

| Parte | Arquivo |
| --- | --- |
| Regras puras (constantes, limpeza, validação) | `src/Valdren.Shared/Chat/ChatRules.cs` |
| Limite de mensagens (janela deslizante, puro) | `src/Valdren.Shared/Chat/ChatRateLimiter.cs` |
| Textos das mensagens de sistema do grupo | `src/Valdren.Shared/Chat/ChatTexts.cs` |
| Mensagens e versão do protocolo | `src/Valdren.Shared/Messages/Messages.cs`, `src/Valdren.Shared/Protocol.cs` |
| Envio local e de grupo, recusas e limite | `src/Valdren.Server/Chat/ChatManager.cs` |
| Consulta de quem fala e de quem está perto | `src/Valdren.Server/Chat/IChatDirectory.cs` |
| Jogadores a até N tiles | `src/Valdren.Server/World/Zone.cs` (`PlayerSessionsNear`), `World.cs` (repasse pela zona da sessão) |
| Mensagens de sistema do grupo | `src/Valdren.Server/Parties/PartyManager.cs` |
| Comando, desconexão e o diretório do chat | `src/Valdren.Server/GameStep.cs` |

O chat vive só na memória, na thread do ciclo: **sem banco, sem migração**, sem histórico. A última migração continua `20261202190000_AddCharacterQuests`.

## Canais

- **Local** (`ChatChannel.Local`): todo jogador na **mesma zona** a até **20 tiles** (`ChatRules.LocalRangeTiles`, Chebyshev, `TileDistance.Chebyshev`) do tile atual de quem falou, ele incluído, em ordem crescente de id de entidade. É a distância, não a área de interesse: quem está fora dos setores visíveis mas a até 20 tiles recebe.
- **Grupo** (`ChatChannel.Party`): todos os membros do grupo de quem falou (`IPartyLookup.MembersOf`), na ordem do grupo, **em qualquer zona**, ele incluído.

Quem falou recebe a própria mensagem nos dois canais. Morto fala e ouve.

## Envio (`SendChatMessage`)

O cliente manda só o canal e o texto: o servidor carimba o nome e o id de entidade de quem falou. O `ChatManager.Send` segue esta ordem:

1. sessão sem personagem em jogo numa zona → ignorada sem resposta;
2. limpeza do texto (`ChatRules.Clean`): nulo vira vazio, todo caractere com `char.IsControl` (C0, DEL e C1, inclusive `\n`, `\r` e `\t`) é removido, e também os caracteres invisíveis e de direção (controles bidirecionais U+200E, U+200F, U+202A a U+202E e U+2066 a U+2069; largura zero U+200B a U+200D, U+2060 e U+FEFF; separadores U+2028 e U+2029; só esses, não toda a categoria `Format`), tudo sem virar espaço, e depois as pontas são aparadas (decisão do dono em 2026-12-02, issue #130); vazio → ignorado sem resposta e sem contar no limite;
3. canal diferente de `Local` e `Party` → `ChatRejected(InvalidChannel)`;
4. mais de 200 caracteres (`ChatRules.MaxLength`, em `char`, depois da limpeza) → `ChatRejected(TooLong)`; o texto não é cortado;
5. canal `Party` sem grupo → `ChatRejected(NotInParty)` (antes do limite: a recusa não gasta mensagens);
6. limite estourado → `ChatRejected(RateLimited)`;
7. entrega do `ChatMessageReceived(canal, IsSystem = false, entidade, nome, texto limpo)` a cada destinatário.

As recusas vão **só a quem mandou**, e nada é entregue a ninguém.

## Limite de mensagens

No máximo **5 mensagens entregues** (`ChatRules.RateLimitCount`) numa **janela deslizante de 5 s** (`ChatRules.RateLimitWindow`) por jogador, os dois canais somados. O `ChatRateLimiter` guarda os instantes (relógio do ciclo) das mensagens aceitas; uma nova passa se há menos de 5 instantes `t` com `agora − t < 5 s` (um instante exatamente 5 s antes já não conta). Só a entrega registra o instante: vazias e recusadas (passos 3 a 6) não contam. No `Disconnected`, o `ChatManager.Remove` esquece o limite da sessão.

## Mensagens de sistema do grupo

Depois do `PartyState` ou do `PartyLeft` de cada mudança, o `PartyManager` envia `ChatMessageReceived(Party, IsSystem = true, SenderEntityId = 0, SenderName = "", texto)`:

| Evento | Texto | Quem recebe |
| --- | --- | --- |
| Aceite do convite | "<nome> entrou no grupo." | todos os membros, inclusive quem entrou |
| Saída (`PartyLeave`) ou desconexão | "<nome> saiu do grupo." | quem fica, inclusive o último de um grupo desfeito; quem saiu não |
| Expulsão | "<nome> foi expulso do grupo." | quem fica; o expulso só recebe o `PartyLeft(Kicked)` |
| Nova liderança (`PartyPromote`, ou o líder saiu e o mais antigo assumiu) | "<nome> agora lidera o grupo." | todos os membros que ficam, depois do texto de saída |

Grupo desfeito não tem texto de liderança. As mensagens de sistema não passam pelo limite. Ver também `docs/tecnico/grupo.md`.

## Protocolo (entrou na versão 17)

Quando o chat entrou, `Protocol.Version` subiu de 16 para **17**; hoje o protocolo está na versão 20, e a limpeza da #130 não o muda. Nenhuma tag antiga mudou. O `HandshakeGate` já deixa passar as mensagens de jogo dentro do jogo, sem mudança.

| Mensagem | Tag | Direção | Conteúdo |
| --- | --- | --- | --- |
| `SendChatMessage` | 23 | cliente → servidor | `Channel` (`ChatChannel`), `Text` (`string?`) |
| `ChatMessageReceived` | 144 | servidor → destinatários | `Channel` (`ChatChannel`), `IsSystem` (`bool`), `SenderEntityId` (`int`, 0 no sistema), `SenderName` (`string`, vazio no sistema), `Text` (`string`) |
| `ChatRejected` | 145 | servidor → só quem mandou | `Reason` (`ChatRejectReason`) |

- `ChatChannel : byte`: `Unknown = 0`, `Local = 1`, `Party = 2`.
- `ChatRejectReason : byte`: `Unknown = 0`, `InvalidChannel = 1`, `TooLong = 2`, `RateLimited = 3`, `NotInParty = 4`.

## Ordem no passo

O `SendChatMessage` é tratado com os outros comandos, na ordem da fila, antes do passo do mundo: o alcance local usa o tile em que cada jogador está naquele momento. No `Disconnected`, o `ChatManager.Remove` roda junto do `PartyManager.Remove`.

## Testes

- `tests/Valdren.Tests/ChatRulesTests.cs`: constantes, limpeza (controles C0, DEL e C1 removidos, bidirecionais, largura zero e separadores U+2028 e U+2029 removidos sem virar espaço, remoção antes de aparar as pontas, nulo, só espaços e só caracteres invisíveis viram vazio, outros caracteres intactos, sem cortar), 200 aceito e 201 recusado, tamanho medido depois da limpeza, canal inválido antes do tamanho, limitador (5 aceitas e a 6.ª recusada, volta a aceitar quando a mais antiga completa 5 s, exatamente 5 s já libera, recusa não registrada, sessões independentes, `Remove`) e os textos de sistema.
- `tests/Valdren.Tests/ChatManagerTests.cs` (`ChatManager` com `FakeClock`, diretório e grupos falsos): carimbo de nome e entidade, local para quem está perto, grupo na ordem do grupo, sem grupo, vazio (inclusive só com caracteres invisíveis) ignorado sem resposta e sem contar, 200 letras com caracteres invisíveis no meio entregues, cada recusa só a quem mandou e sem contar no limite, limite somando os dois canais e por sessão, sessão fora do jogo, `Remove`.
- `tests/Valdren.Tests/ChatStepTests.cs` (zona e `GameStep` sem rede): `Zone.PlayerSessionsNear` (20 entra, 21 não, diagonal, ordem por entidade), local a 20 tiles entra e a 21 e em outra zona não, grupo com membros em zonas diferentes, `NotInParty`, a 6.ª mensagem no mesmo passo recusada com `RateLimited` só para quem mandou, `TooLong` e `InvalidChannel`, sessão fora do jogo, desconexão limpando o limite e a mensagem de sistema do aceite pelo passo.
- `tests/Valdren.Tests/PartyManagerTests.cs`: as asserções de mensagens `Party*` ignoram o `ChatMessageReceived`; testes das mensagens de sistema (aceite, recusa sem texto, saída, saída do líder com nova liderança, desfazer, expulsão, promoção, desconexão com o nome guardado, estado periódico sem texto).
- `MessageCodecTests` (tags 23, 144 e 145, ida e volta, enums) e `ProtocolTests` (versão atual do protocolo, hoje 20).

## O que fica fora

- A caixa de chat no cliente: entrou com a tarefa 7.3 (issue #71), ver `docs/tecnico/interface-de-chat-e-grupo.md`.
- Outros canais (sussurro, global, guilda, comércio), comandos de barra e filtro de palavras.
- Histórico de chat, registro em banco e moderação (silenciar, denunciar).
- Mensagens de sistema fora do grupo.
