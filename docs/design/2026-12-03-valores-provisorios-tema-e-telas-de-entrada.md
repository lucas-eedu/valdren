# Valores provisórios do tema e das telas de entrada

Data: 2026-12-03

Status: **proposta provisória, a revisar pelo Lucas.** Valores de interface da #152 (tema do cliente e cena de fundo das telas de entrada). Nenhum é número de balanceamento nem dado lido pelo servidor, por isso nenhum vai para `data/`. Ficam em constantes marcadas `PROVISÓRIO` (`BackdropScale`, `ClientVersionText`, `EntryBackground`, `ScreenFade`), no `client/Interface/ValdrenTheme.tres` e no `client/project.godot`.

## Valores

| Valor | Proposta | Onde | Motivo |
| --- | --- | --- | --- |
| Margens 9-slice | painéis 16, campos 12, botões 12 na horizontal e 10 na vertical | `ValdrenTheme.tres` | Já propostas na #140 (`docs/arte/interface.md`) |
| Margens de conteúdo | painel 10 px; botão 12 na horizontal e 6 na vertical; campo e lista 8 na horizontal e 6 na vertical | `ValdrenTheme.tres` | Menores que a moldura, para as janelas do jogo não crescerem muito com o tema |
| Barra de rolagem | trilho `panelInset_brown`, pegador `buttonSquare_brown` (bege na passagem do mouse, marrom afundado ao arrastar); moldura e conteúdo de 4 px | `ValdrenTheme.tres` | O kit não tem peças próprias de rolagem; 4 px mantém a barra fina |
| Fonte padrão | Pixelify Sans, 16 px | `ValdrenTheme.tres` | Tamanho do tema padrão: o layout das janelas atuais não muda |
| Fonte de título | Cinzel, 28 px, na variação `TitleLabel` | `ValdrenTheme.tres` | Direção de arte: Cinzel nos títulos e no logo |
| Cor do texto sobre painel marrom | `#F2E6C9` (bege claro) | `Label`, `RichTextLabel`, `ItemList`, `CheckBox`, `CheckButton` | Contraste com `panel_brown` |
| Cor do texto em campo e botão bege | `#3B2A1A` (marrom escuro) | `LineEdit`, passagem do mouse no `Button` | Contraste com o bege |
| Texto de exemplo do campo | `#3B2A1A` com 55% de opacidade | `LineEdit` | Mais apagado que o texto digitado |
| Cor do texto em botão marrom e azul | `#FFF8E8` | `Button` | Legível nos dois |
| Cor do texto desabilitado | `#9A9A9A` | `Button`, `CheckBox`, `CheckButton` | Igual ao cinza do botão desabilitado |
| Cor da seleção no campo | `#C8A260` com 50% de opacidade | `LineEdit` | Dourado translúcido, no tom do kit |
| Estados do botão | normal marrom, hover bege, pressed marrom afundado, disabled cinza, focus só a borda bege | `ValdrenTheme.tres` | O doc da #140 dá bege para o foco; só a borda evita esconder o botão |
| Botão principal | azul (`PrimaryButton`) em "Entrar" (login e seleção) e "Criar" (criação) | telas de entrada | O doc da #140 dá o azul ao botão principal |
| Caixas de marcar | sem moldura (só as cores de fonte) | `ValdrenTheme.tres` | Sem isto, herdariam a moldura do botão longo |
| Logo | 480×128 (0,4×), filtro linear | `client/Main.tscn` | O original tem 1200×320; é texto em alta resolução, não pixel art |
| Largura do painel | login 360 px; seleção e criação 480 px. Desde a #156, a seleção ocupa a tela cheia e o painel de 480 px fica só para a criação (ver `2026-12-03-valores-provisorios-selecao-de-personagem.md`). Desde a #157, a criação também ocupa a tela cheia e o painel comum de 480 px (`EntryPanel`) saiu da cena; só o login usa a coluna central (ver `2026-12-03-valores-provisorios-criacao-de-personagem.md`) | `client/Main.tscn` | As larguras de antes |
| Corte máximo do fundo em escala inteira | 10% por eixo | `BackdropScale.MaxCrop` | Acima disso, a escala inteira esconde muito da cena |
| Névoa | alfa máximo 0,18, só no terço de baixo, 6 px/s, cinza azulado `#BFC7D9`, ruído com célula de 96 px | `EntryBackground` | Leve, sem tirar a leitura do painel |
| Brasas | por tocha: 6 partículas, vida de 1,6 s, subida de 18 a 30 px/s (espalhamento de 15°), 1 a 2 px, de `#FFB347` a `#FF6A00` com fade, nascendo num retângulo de 6×4 px | `EntryBackground` | Movimento discreto, nítido em pixel |
| Pontos das brasas | as duas tochas da praça, em (368, 172) e (495, 172) na imagem de 960×540 | `EntryBackground.TorchPoints` | Achadas em `fundo-entrada.png` |
| Fade | 0,25 s, só de entrada da tela nova | `ScreenFade.FadeSeconds` | Suave e sem disputa de entrada entre duas telas |
| Versão do cliente | `0.1.0` | `application/config/version` | Primeira versão. O launcher (#159 e #162) pode passar a ser a fonte depois |
| Texto do rodapé | `Cliente 0.1.0 · Protocolo 18` | `ClientVersionText` | Substitui "Versão do protocolo: 18" |
| Camada da entrada | `CanvasLayer` 1 | `client/Main.tscn` | Abaixo do HUD (4), do minimapa (5), das janelas (6), da morte (8) e do carregamento (10) |

## Observação

A resolução base continua a padrão do Godot (1152×648, ver `2026-12-02-valores-provisorios-camera-e-minimapa.md`). Por isso, dentro do jogo, o fundo de 960×540 fica em escala 1,2 e não inteira. Escolher outra resolução base muda a área do mundo que o jogador vê e fica para outra issue, se o Lucas quiser.
