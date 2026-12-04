# Resolução base, tela cheia e HUD cortado

Data: 2026-12-03. Issue #220.

Status: decidido em 2026-12-03 pelo Lucas.

## Decisão

**Decidido em 2026-12-03** (Lucas): o cliente abre em tela cheia, com resolução base 960×540, escala inteira e aspecto `expand`; Alt+Enter alterna entre tela cheia e janela, em qualquer tela (login, seleção, criação e jogo).

Valores **provisórios** que acompanham a decisão (tamanho da janela, tipo de tela cheia e modo ao sair dela): [valores provisórios da tela](../design/2026-12-03-valores-provisorios-tela.md).

## Chaves do `client/project.godot`

Seção `[display]`:

| Chave | Valor | Situação |
| --- | --- | --- |
| `window/size/viewport_width` | 960 | decidido |
| `window/size/viewport_height` | 540 | decidido |
| `window/size/mode` | 3 (tela cheia sem borda) | tela cheia ao abrir: decidido; tipo 3 em vez de 4: provisório |
| `window/size/window_width_override` | 1280 | provisório |
| `window/size/window_height_override` | 720 | provisório |
| `window/stretch/mode` | `"viewport"` | decidido |
| `window/stretch/aspect` | `"expand"` | decidido |
| `window/stretch/scale_mode` | `"integer"` | decidido |

O teste `ClientProjectSettingsTests` confere essas chaves (menos as do tamanho da janela), para o editor do Godot não as apagar sem ninguém notar.

## Como funciona o aspecto `expand` com escala inteira

- O Godot escolhe o maior fator inteiro que cabe na tela: em 1920×1080, 2× exato, e a viewport fica em 960×540.
- Quando a tela não é múltipla exata (por exemplo 2560×1440, fator 2), o aspecto `expand` faz a viewport crescer até cobrir a tela inteira (1280×720 no exemplo): o jogo mostra mais mundo, sem bordas pretas. O HUD, preso às bordas por âncoras, acompanha.
- Em 1366×768 o fator é 1 e a viewport fica em 1366×768.
- Na janela de 1280×720 (fator 1), a viewport fica em 1280×720.
- A pixel art não borra: escala inteira, filtro `nearest` e o snap de `[rendering]`.

## Alt+Enter

- Regra pura em `src/Valdren.Shared/Interface/DisplayModeShortcut.cs` (testes em `DisplayModeShortcutTests`): `IsToggle` só aceita tecla pressionada, sem eco, com Alt e Enter (ou o Enter do teclado numérico); `NextIsFullscreen` devolve o contrário do modo atual.
- `client/DisplayModeToggle.cs`: no `_Input`, lê o `InputEventKey` (`Keycode` ou `PhysicalKeycode`), consulta `DisplayServer.WindowGetMode()` (tela cheia e tela cheia exclusiva contam como tela cheia), troca com `DisplayServer.WindowSetMode(...)` entre `Fullscreen` e `Windowed` e marca a entrada como tratada.
- O `Main` adiciona o `DisplayModeToggle` como o **último** filho no `_Ready`. No Godot o `_Input` corre na ordem inversa da árvore, então ele recebe a tecla antes do `ChatWindow`, do `CharacterListScreen` e dos `LineEdit`: o Alt+Enter não envia o chat, não entra no mundo nem confirma o login.

## Quadro do alvo cortado: causa e correção

`client/CombatHud.cs` chamava `SetAnchorsPreset(LayoutPreset.FullRect)` no `_Ready`, com o nó já na árvore (filho direto da `CanvasLayer` "HudLayer"). No Godot 4, `SetAnchorsPreset` sem `keepOffsets` recalcula os offsets para manter a posição e o tamanho atuais. O `CombatHud` nasce com tamanho 0 em (0, 0) e continuava assim; os filhos se ancoravam nesse retângulo vazio:

- o quadro do alvo (`CenterTop`, offsets −110 e +110) ficava centrado em x = 0, com metade fora da tela à esquerda (o sintoma da issue);
- as barras do jogador (`BottomLeft`, crescendo para cima) ficavam acima de y = 0, fora da tela;
- o aviso de subida de nível ficava centrado em (0, 0).

`client/DeathScreen.cs` tinha o mesmo erro (a tela de morte ficava com tamanho 0).

Correção: `SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect)` na raiz dos dois, que zera os offsets e faz o nó cobrir a viewport. As outras telas e janelas já usavam `SetAnchorsAndOffsetsPreset` ou definem os quatro offsets à mão.

## HUD na base 960×540

Posições conferidas pelas constantes do código e pelos tamanhos mínimos dos `.tscn`, na viewport de 960×540 (x da esquerda para a direita, y de cima para baixo). Alturas marcadas com "≈" são estimadas com a fonte do tema (16 px, linha de cerca de 23 px) e dependem do texto. Em telas maiores, a viewport cresce e os elementos continuam presos às mesmas bordas.

| Elemento | Âncora | Largura × altura | Posição em 960×540 | Cabe? |
| --- | --- | --- | --- | --- |
| Quadro do grupo (`PartyFrame`) | topo, esquerda | 200 × conforme o grupo | x 8..208, topo em y 8 | sim |
| Quadro do alvo (`CombatHud`) | topo, centro | 220 × ≈ 72 | x 370..590, y 8..≈ 80 | sim (com a correção acima) |
| Minimapa (`Minimap`, #234) | baixo, direita | barra do nome 140 × 20; círculo de 140 (mapa de 128 e moldura de 6); 3 botões de 20 sobre a moldura, a 150°, 180° e 210° | barra x 802..942, y 304..324; círculo x 802..942, y 328..468, centro (872, 398); botões x 792..821, y 353..443 | sim; à direita do fundo da barra de ação (x ≤ 716) |
| Missão atual (`QuestTracker`, #234) | baixo, direita, abaixo do círculo | 160 × 60 | x 792..952, y 472..532 | sim; continua visível com o minimapa desligado (M) |
| Nível e experiência (`CombatHud`; desde a #233, sem a vida e a mana) | baixo, esquerda | 220 × ≈ 44 (dentro da reserva antiga de 220 × 96, abaixo do chat) | x 8..228, base em y 532 | sim (com a correção acima) |
| Chat (`ChatWindow`) | baixo, esquerda, acima das barras | 380 × 160 (histórico) | x 8..388, y 268..428; com a caixa de digitação aberta, sobe ≈ 31 px | sim |
| Barra de ação (`ActionBarHud`, #233) | baixo, centro | 464 × 66: dois blocos de 6 × 2 espaços de 32 px (folga 2, 202 × 66) e o espaço central de 44 × 44 (folga 8) | x 248..712, y 466..532 (esquerdo x 248..450, centro x 458..502, direito x 510..712) | sim |
| Vida e mana (`ActionBarHud`, #233) | baixo, centro, acima dos blocos | 202 × 14 cada | vida x 248..450, mana x 510..712, y 448..462 | sim |
| Buffs (`BuffRow`, #233) | baixo, centro, acima da mana | 202 × 30 (ícones de 20 com o tempo embaixo) | x 510..712, y 414..444 | sim |
| Avisos curtos (`Main.CreateNoticeLabel` e a dica "F — Falar", #233) | baixo, centro, acima dos buffs | 312 × 22 cada | x 400..712; aviso y 384..406, dica y 360..382 | sim; fora do chat (x ≤ 388) |
| Convite de grupo (`PartyInviteDialog`) | topo, centro | 320 × conforme o texto | x 320..640, topo em y 88 | sim |
| Diálogo (`DialogWindow`) | baixo, centro, acima dos buffs | 480 × conforme as opções | x 240..720, base em y 410 (era 452 até a #233), cresce para cima | sim; aberto, cobre a parte direita do chat (x 240..388), como já acontecia em 1152×648 |
| Diário de missões (`QuestJournal`) | centro | 520 × 360 | x 220..740, y 90..450 | sim |
| Inventário (`InventoryWindow`) | direita, centro vertical, margem 16 | ≈ 280 × ≈ 300 (6×5 espaços de 40 px) | x ≈ 664..944, y ≈ 120..420 | sim |
| Equipamento (`EquipmentWindow`) | esquerda, centro vertical, margem 16 | ≈ 300 × ≈ 700 (8 espaços de 40 px, título dos atributos, 10 linhas de atributos e aviso) | x 16..≈ 316; mais alta que a tela | **não**: pendência (abaixo) |

Telas de entrada:

| Tela | Medidas | Em 960×540 | Cabe? |
| --- | --- | --- | --- |
| Login | logo 480×128, separação 16, painel do formulário 360 de largura + coluna lateral 160 (separação 16): 536 de largura; formulário de entrada ≈ 240 de altura | coluna centrada, ≈ 384 de altura | sim |
| Login, painel "Criar conta" | mesmo logo; ≈ 330 de altura com as dicas vazias, ≈ 420 com as três dicas e o aviso preenchidos | ≈ 475 a ≈ 565 de altura | **talvez não**: com todas as dicas e o aviso visíveis pode passar de 540 por poucos pixels; pendência (abaixo) |
| Seleção de personagem | coluna de cartões 320 de largura (cartão 300×72, até 4 por conta), topo em y 24; aviso em y 428..460; barra de baixo em y 468..516 (Voltar x 24..224, Entrar x 360..600); confirmação de apagar 440×240 no centro | coluna com 4 cartões termina em y ≈ 450 | **apertado**: com 4 cartões e o texto de informação, a coluna encosta no aviso (y 428); conferir na tela |
| Criação de personagem | coluna da classe x 24..344, y 64..436 (com rolagem); palco x 368..632, y 64..404 (264×340; boneco 64 px em 3× = 192); coluna da aparência x 656..936, topo em y 64; aviso y 408..440; barra de baixo y 448..524 | tudo dentro | sim |

### Pendências (não redesenhadas nesta issue)

- **Janela de equipamento:** com os 8 espaços e as 10 linhas de atributos, passa de 540 px de altura (e já passava dos 648 da resolução antiga). Precisa de issue nova (por exemplo, atributos ao lado dos espaços ou em duas colunas).
- **Painel "Criar conta" do login:** pode passar de 540 px com as três dicas e o aviso preenchidos. Conferir na tela; se cortar, issue nova.
- **Seleção com 4 personagens:** a coluna de cartões encosta no aviso. Conferir na tela; se sobrepor, issue nova.

## Retângulo verde-escuro translúcido

O dono viu um retângulo verde-escuro translúcido "sobre o mapa". Um segundo print dele mostrou que o retângulo fica no **canto inferior esquerdo**, com cerca de 380×160 px, acima das barras do jogador, e que o minimapa aparece separado no canto superior direito.

**Causa provável: o painel do chat vazio** (`client/Screens/ChatWindow.cs`). O histórico tem exatamente 380×160 px (`ChatWindow.Width` e `ChatWindow.HistoryHeight`), fica no canto inferior esquerdo acima das barras e tem fundo preto a 35 % (`ChatWindow.HistoryBackground`). Sem nenhuma linha, ele aparece como um retângulo vazio; sobre a grama do LPC, o preto translúcido fica verde-escuro. É **intencional** (valores provisórios do chat em `docs/design/2026-12-02-valores-provisorios-interface-de-chat-e-grupo.md`), e nada muda no chat por causa disso.

**Hipótese descartada: o minimapa** (`client/Minimap.cs`). Um quadrado de 96×96 px com a cor média do terreno (verde-escuro na Vila de Tharn), que era a primeira suspeita; o segundo print mostra o minimapa separado, no canto superior direito. Desde a #234, o minimapa é redondo e fica no canto inferior direito (`docs/tecnico/minimapa.md`).

Conferência no código: fora o chat e o minimapa, nada no cliente desenha um retângulo verde. `DrawRect` aparece só na mira de área (`AreaAimIndicator`, branca ou vermelha, só mirando), no minimapa e na barra de skills (desde a #233, na barra de ação e na fileira de buffs); `ColorRect` só na tela de morte (preta), na névoa da tela de entrada e na tela de carregamento; nenhum `Polygon2D`. A zona segura não tem desenho.

Conferência visual pendente, fora da missão: se o retângulo não sumir ao chegar a primeira linha de chat (ou não for o chat), abrir issue nova.

## Conferência manual (fora da esteira)

1. Abrir o cliente num monitor de 1920×1080: abre em tela cheia, em 2× exato, sem bordas.
2. Alt+Enter: vai para janela de 1280×720; Alt+Enter de novo volta à tela cheia. Testar no login (não confirma), na seleção (não entra no mundo) e no jogo com o chat aberto (não envia).
3. Em jogo, escolher um alvo: o quadro aparece inteiro, no alto ao centro; o nível e a experiência aparecem no canto inferior esquerdo, e a vida e a mana acima da barra de ação (desde a #233).
4. Morrer: a tela de morte cobre a tela inteira, com o botão no centro.
5. Conferir as pendências acima (equipamento, "Criar conta", seleção com 4 personagens) e o retângulo do chat.
