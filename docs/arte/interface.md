# Interface: kit, fontes, logo e cenas de entrada

Tarefa #140 (2026-12-02). A base visual das telas de entrada (#152, #153, #155, #157), do launcher (#159) e, depois, das janelas do jogo. Licenças em `docs/arte/licencas.md` e `client/assets/interface/CREDITS.csv`.

## Arquivos

| Arquivo | O que é |
| --- | --- |
| `client/assets/interface/kenney-rpg/` | **UI Pack: RPG Extension** do Kenney (CC0, 88 imagens): painéis, painéis afundados, botões em 4 cores com o estado pressionado, barras, setas, ícones de marcar e fechar, cursores |
| `client/assets/interface/logo.png` | Logo "VALDREN", com o subtítulo "A COROA PARTIDA" (1200×320, fundo transparente), feito com a Cinzel |
| `client/assets/interface/fundo-entrada.png` | Vila de Tharn à noite com tochas (960×540). Fundo do login e do launcher |
| `client/assets/interface/fundo-selecao.png` | A mesma cena com um foco de luz na praça, onde os bonecos ficam na seleção de personagem (960×540) |
| `client/assets/fontes/Cinzel.ttf` | Fonte de **títulos** e do logo (OFL) |
| `client/assets/fontes/PixelifySans.ttf` | Fonte de **texto** em pixel (OFL), com os acentos do português |

As cenas têm 960×540, metade de 1920×1080: em telas Full HD, a escala 2× deixa o pixel art nítido (filtro nearest).

## Molduras 9-slice (proposta)

Para o `Theme` do Godot (`StyleBoxTexture`), margens em pixels. Desde a #152, estas margens estão em uso no `client/Interface/ValdrenTheme.tres`, ainda **provisórias** (resumo em `docs/design/2026-12-03-valores-provisorios-tema-e-telas-de-entrada.md`):

| Peça | Tamanho | Margem | Uso |
| --- | --- | --- | --- |
| `panel_brown.png` | 100×100 | 16 nos quatro lados | janela e painel principal |
| `panel_beige.png` | 100×100 | 16 | painel claro (cartões da seleção) |
| `panelInset_beige.png` | 93×94 | 12 | campo de texto e área afundada |
| `buttonLong_brown.png` / `_pressed` | 190×49 / 190×45 | 12 horizontal, 10 vertical | botão normal / pressionado (o pressionado é 4 px mais baixo) |
| `buttonLong_beige.png` | 190×49 | 12 / 10 | botão em foco |
| `buttonLong_blue.png` | 190×49 | 12 / 10 | botão principal ("Entrar", "Jogar") |
| `barBack_horizontal*` e `barRed_/barBlue_/barGreen_/barYellow_horizontal*` | 18×18 por peça | — | barras de vida, mana, experiência e progresso (esquerda, meio e direita) |

## O que falta

- **Ícones das quatro classes:** o kit não tem. Até haver arte, a tela de criação usa a arma de cada classe (já existe em `client/assets/provisorio/icones`) ou o próprio boneco.
- **Logo definitivo:** este é provisório, feito com fonte. Um artista pode redesenhar depois.
- **Parallax e animação do fundo:** as cenas são uma imagem só. A #152 pôs por cima brasas subindo das tochas (`CPUParticles2D`) e névoa deslizando no terço de baixo (shader), em `client/Interface/EntryBackground.cs`. Parallax de verdade espera arte em camadas.
