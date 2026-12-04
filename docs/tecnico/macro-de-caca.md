# Macro de caça

Status: issue #232. O macro de caça (auto-farm oficial, no estilo do Lineage 2) faz o personagem caçar sozinho em volta do ponto onde foi ligado, com as skills, os buffs e os consumíveis marcados na barra de ação. Tudo no cliente, com o jogo aberto: **o servidor e o protocolo não mudam** (continua `Protocol.Version = 23`). O macro só manda as mensagens que as teclas e os cliques já mandam (`MoveIntent`, `SelectTarget`, `ClearTarget`, `UseSkill`, `UseSkillAtPoint` e `UseItem`), e o servidor valida cada uma como ação normal do jogador. Valores e textos provisórios em `docs/design/2026-12-04-valores-provisorios-macro-de-caca.md`.

## O que foi decidido

- **Decidido pelo Lucas** (2026-12-03): macro no estilo do Lineage 2, pelas marcas de uso automático da barra (#233).
- **Decidido por delegação** (2026-12-03, **a revisar**): roda só no cliente, com o jogo aberto; liberado desde o nível 1, de graça; raio máximo de 15 tiles do ponto de partida; não ataca monstro fora do raio, não sai do raio, não troca de zona e não liga em zona segura; para ao morrer; sem limite de tempo; o loot vem pelo auto-loot (#231); a economia (drop, ouro, curva de XP) não muda.
- **Proposta** (2026-12-04, **a revisar**): os números, os textos e as escolhas pequenas do documento de valores.

## Peças

A lógica é código puro, sem Godot, em `Valdren.Shared`; o cliente só liga as peças.

| Peça | Arquivo | Papel |
| --- | --- | --- |
| Ajustes | `src/Valdren.Shared/Hunting/HuntSettings.cs` | Raio e limiares, com as faixas (`Clamp`) e o texto das preferências (`ToText`/`Parse`) |
| Retrato do momento | `src/Valdren.Shared/Hunting/HuntInput.cs` | O que o cliente passa ao macro a cada quadro (jogador, zona, vida, mana, alvo, monstros, barra, buffs, inventário, pausa, relógio) |
| Pedidos e paradas | `src/Valdren.Shared/Hunting/HuntCommand.cs` | `HuntCommand`, `HuntUpdate`, `HuntStopReason` e `HuntStartResult` |
| Máquina do macro | `src/Valdren.Shared/Hunting/HuntMacro.cs` | Ligar, decidir, andar, usar, parar |
| Textos | `src/Valdren.Shared/Hunting/HuntTexts.cs` | Avisos e rótulos do painel, provisórios |
| Comando do chat | `src/Valdren.Shared/Chat/ChatCommandParser.cs` | `/cacar` e `/caçar` (`ChatCommandKind.ToggleHunt`) |
| Painel | `client/Screens/AutoHuntWindow.cs` | Raio, limiares, Ligar/Desligar e a linha de estado |
| Preferências | `client/Interface/HuntPreferences.cs` | Grava os ajustes em `user://preferencias.cfg`, seção `caca`, chave `ajustes` |
| Área no mundo | `client/AutoWalkMarker.cs` (segunda instância) | Contorno da área de caça enquanto o macro está ligado |
| Ligação | `client/Main.cs` | Tick a cada quadro, pedidos, eventos, paradas, tecla e comando |

## Regras do macro (`HuntMacro`)

Pura e determinística; o relógio vem no `HuntInput`, em ms. Todas as constantes estão marcadas `PROVISÓRIO`.

- **Ligar** (`Start(ajustes, retrato)`): recusa morto (`Dead`), em zona segura (`SafeZone`, pela propriedade `segura` do mapa) e sem zona ou grade carregada (`NotReady`). Ligado, o ponto de partida (`Anchor`) é o tile atual e a área (`Area`) é `TileBounds.Around(ponto, raio)` (Chebyshev), com o raio entre 3 e 15.
- **Pausa**: com o diálogo visível ou a tela de carregamento, o macro não para. Na primeira decisão da pausa, `Tick` manda `None` uma vez (o servidor guarda a direção, então sem isso o boneco seguiria andando durante o diálogo) e esquece o caminho; nas seguintes, não manda nada. Ao sair da pausa, volta a decidir normalmente.
- **Ritmo**: uma decisão no máximo a cada 100 ms.
- **Prioridade por decisão** (no máximo um uso de skill ou item, mais o alvo e o passo):
  1. poção de vida marcada (consumível com `restoreHp > 0`), com a vida abaixo do limiar de vida;
  2. poção de mana marcada (`restoreMp > 0`), com a mana abaixo do limiar de mana;
  3. skill de cura marcada (`proprio` ou `aliado`, com efeito `cura` e sem `buff`), no próprio jogador, com a vida abaixo do limiar de vida;
  4. buff marcado (`proprio` ou `aliado`, com efeito `buff`), no próprio jogador, quando nenhum efeito dele está ativo ou algum acaba em menos de 3.000 ms;
  5. skill ofensiva marcada (`inimigo` ou `area_no_chao`), em rotação, no alvo, só com o alvo no alcance da skill e à vista.
- **Condições de uso**: skill aprendida, sem recarga e com mana; item com contador > 0 e sem recarga de item. O mesmo pedido (mesma skill ou mesmo item) não sai de novo antes de 600 ms, enquanto o `SkillUsed` ou o `ItemUsed` não chega.
- **Ordem das marcas**: a dos espaços da barra (0 a 23), só os com uso automático. A rotação começa na primeira ofensiva e, depois de cada uso, passa à seguinte (volta ao começo); a que não pode ser usada agora é pulada sem perder a vez da próxima. Sem ofensiva marcada, o macro caça só com o ataque básico automático: escolher o alvo já basta.
- **Alvo**: candidatos são os monstros vivos com a posição **dentro da área**. O alvo atual (inclusive um escolhido pelo jogador) fica enquanto está vivo e na área. Sem alvo válido, escolhe primeiro entre quem atacou o jogador nos últimos 5.000 ms (`NoteAttacker`), depois os outros; em cada grupo, o mais perto por Chebyshev, desempate pela distância euclidiana ao quadrado e pelo menor id (o critério do `TabTargeting`). Escolher manda `SelectTarget` (trocar um alvo que saiu da área manda só o `SelectTarget` do novo, sem `ClearTarget` antes); sem nenhum candidato, um alvo que sobrou (fora da área, por exemplo) é limpo com `ClearTarget`. Alvo sem caminho fica ignorado por 5.000 ms.
- **Distância de ataque**: o menor entre o alcance do ataque básico (`AttackRangeTiles` do `PlayerStatus`, pelo menos 1) e o menor alcance > 0 das ofensivas marcadas.
- **Passo**: com o alvo nessa distância e à vista (`LineOfSight`), manda `None` (uma vez). Senão, A* (`TilePathfinder.FindPathToAreas`) até `Around(alvo, distância)` (sem visão, até `Around(alvo, 1)`), com um `canEnter` que só aceita tiles **dentro da área** e **fora de qualquer saída** da zona. Manda a direção do primeiro passo (`DirectionInput.FromAxes`) só quando ela muda. O caminho é refeito quando o tile do jogador ou do alvo muda. O limite de expansão é o número de tiles da área.
- **Sem alvo**: volta ao ponto de partida pelo mesmo A*; nele, manda `None` uma vez e espera.
- **Paradas** (`HuntUpdate.Stopped`): morte do próprio (`OnSelfDied`, `Died`); troca de zona (`OnZoneChanged`, `LeftZone`); jogador fora da área (`OutOfArea`, conferido a cada decisão); `Stop(manual)` pela mão do jogador (`Manual`). Na parada, o macro devolve a direção das teclas, só se ela difere da última que ele mandou, como o `AutoWalker.Stop`. `Cancel()` desliga sem mandar nada.
- **Ajustes ligado**: `ChangeSettings` troca os limiares na hora; o raio novo vale ao ligar de novo.
- **Bolsa cheia**: o macro segue caçando; o que não cabe cai no chão pelo auto-loot (#231). Ele não recolhe item do chão.

## No cliente

- **Ligar e desligar**: `/cacar` (ou `/caçar`) no chat e o botão do painel alternam. Ligar só em jogo, conectado e sem a tela de carregamento; recusado, só o aviso. Ligado, a caminhada automática para, aparece o aviso "Caça automática ligada (raio de {N} tiles)." e o contorno da área no mundo (segunda instância do `AutoWalkMarker`, filha de `World`).
- **Painel** (tecla `` ` ``, tecla física `QuoteLeft`, à esquerda do `1`; no ABNT2, a do apóstrofo): raio, limiar de vida, limiar de mana, Ligar/Desligar e uma linha de estado. Cada mudança é gravada por máquina em `user://preferencias.cfg` (seção `caca`, chave `ajustes`, texto `raio,vida,mana`). O Esc fecha o painel depois do livro de skills e antes das janelas de itens. A tecla não é uma das aceitas pela barra, então não mexe nas teclas reservadas nem nos mapas já salvos.
- **Marcas**: o clique direito num espaço da barra liga ou desliga o uso automático (#233); o macro lê as marcas da `ClientActionBar`, as recargas e as skills aprendidas, os buffs da `ActiveEffectsView` e as quantidades do `ClientItemState`.
- **Quadro a quadro**: o cliente monta o `HuntInput` (o próprio boneco, a zona do `ZoneView`, o último `PlayerStatus`, o alvo local, os monstros vivos à vista) e manda os pedidos devolvidos pelos mesmos métodos das teclas: `RequestSelectTarget`, `RequestClearTarget`, `UseSkill`, `UseSkillAtPoint`, `UseItem` e `MoveIntent`. Nada sai com a tela de carregamento visível; com o diálogo aberto, o `None` da pausa sai normalmente.
- **Eventos**: `EntityDamaged` com o próprio jogador como vítima chama `NoteAttacker`; `EntityDied` do próprio chama `OnSelfDied`; `ZoneChange` chama `OnZoneChanged`.
- **Param o macro** (pela mão do jogador): tecla de movimento (a direção nova sai uma vez só), clique no chão vazio, clique sem arrasto no minimapa (#234, como o clique no chão), duplo clique de missão, `/cacar` e o botão do painel. Volta ao login e queda da conexão só desligam (`Cancel`), sem mandar nada. O aviso de cada parada vem de `HuntTexts.ForStop`.

## Limites conhecidos

- O macro só vê os monstros que o cliente vê; um monstro dentro da área mas fora da vista do cliente não é candidato.
- Entidades não bloqueiam no servidor, então o caminho não desvia de monstros nem de outros jogadores.
- A vida e a mana vêm do último `PlayerStatus`; um golpe entre dois deles só conta quando o próximo chega.
- Se o servidor recusar um pedido (alcance, visão, recarga), o macro tenta de novo depois de 600 ms; a recusa aparece no aviso, como com as teclas.

## Testes

- `tests/Valdren.Tests/HuntMacroTests.cs`: recusa em zona segura, morto e sem zona; ponto de partida e raio até 15; alvo mais perto na área, nunca fora dela, prioridade de quem atacou nos últimos 5 s, alvo válido mantido, alvo morto ou fora da área trocado ou limpo; rotação das ofensivas na ordem dos espaços, com recarga e falta de mana puladas; sem marca, só o alvo; skill de área no tile do alvo, só no alcance; buff relançado quando falta ou acaba em menos de 3 s; poções abaixo do limiar, com contador e sem recarga; poção antes da cura; repetição só depois de 600 ms; `None` uma vez no alcance; caminho dentro da área e fora das saídas; alvo só alcançável por fora da área ignorado; volta ao ponto de partida; ritmo de 100 ms; pausa com `None` uma vez só, sem parar, e retomada ao sair dela; paradas ao morrer, ao trocar de zona, fora da área e pela mão, com a direção das teclas.
- `tests/Valdren.Tests/HuntSettingsTests.cs`: faixas do raio e dos limiares, ida e volta do texto, texto inválido e fora da faixa.
- `tests/Valdren.Tests/HuntTextsTests.cs`: texto com o raio, recusas e motivos de parada.
- `tests/Valdren.Tests/ChatCommandParserTests.cs`: `/cacar`, `/CACAR`, `/caçar` e `/cacar algo` viram `ToggleHunt`.
- O cliente (painel, tecla, contorno da área e o macro rodando de verdade) não tem teste automático: o Godot não roda na esteira; o roteiro manual vai no PR.
