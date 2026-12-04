# Objetos do mundo (LPC)

Tarefa #139 (2026-12-02). Os objetos que dão vida ao mapa vêm de três imagens LPC de 1024×1024, cada uma com um tileset de tiles de 32×32 em `data/tilesets/`:

| Tileset | Imagem | Origem |
| --- | --- | --- |
| `lpc-terreno.tsj` | `lpc-terreno.png` | LPC Tile Atlas: árvores, arbustos, rochas, pontes (ver `docs/arte/tileset-terreno.md`) |
| `lpc-construcoes.tsj` | `lpc-construcoes.png` | LPC Tile Atlas2 (`build_atlas.png`): telhados, paredes, portas, janelas, tenda, cercas, carroças, barris, tochas |
| `lpc-objetos-diversos.tsj` | `lpc-objetos-diversos.png` | LPC Tile Atlas2 (`obj_misk_atlas.png`): árvore seca, lápides, lenha, sacos, barcos |

Licenças e autores em `docs/arte/licencas.md` e `data/tilesets/CREDITS.csv`.

## Catálogo

`data/tilesets/lpc-objetos.json` lista 26 objetos. Para cada um:

- **`tileset`, `x`, `y`, `w` e `h`:** de onde o objeto sai, em pixels na imagem.
- **`base`:** a área, relativa ao objeto, que bloqueia passagem e define a profundidade. O personagem que passa com os pés abaixo da base é desenhado na frente; acima dela, atrás.
- **`acima`:** a parte desenhada por cima de todos os personagens (copas e telhados, camada `acima` do formato v2, #141).
- **`licencaConferida`:** se é falso, o gerador (#145) não usa o objeto até alguém conferir a licença, e o `aviso` diz por quê.

Objetos por zona (proposta para o gerador):

| Zona | Objetos |
| --- | --- |
| Vila de Tharn | `telhado_tijolo` com `parede_pedra` ou `parede_tijolo`, `porta_madeira` e `janela`; `barris`, `tocha`, `ponte_madeira` |
| Pastos do Moinho | `carvalho`, `arvore_pequena`, `arbusto_grande`, `pedra_grande`, `tronco_cortado` |
| Vau do Tharn | `ponte_madeira`, `barco`, `tocha`; o acampamento de Brask usa `tenda` quando a licença for conferida |
| Colinas do Vigia | `pedra_grande`, `pinheiro_copa` com `pinheiro_tronco`, `arvore_pequena` |
| Granjas Queimadas | `arvore_seca`, `lapides`, `parede_tijolo` sem telhado (casa em ruína) |
| Orla da Mata | `pinheiro_copa` com `pinheiro_tronco`, `carvalho`, `arbusto_grande_2`, `tocha` no santuário |

**Pinheiro:** a copa e o tronco são peças separadas no atlas. O tronco vai centrado embaixo da copa, com a sombra no último tile.

## Licença a conferir

Segundo o `Attribution2.txt`, as cercas, os sacos e os objetos de vila do Atlas2 são de Daniel Eddeland, que publicou só em GPL 3.0. A carroça, a carroça com feno e a tenda não têm autor identificado. Esses 7 objetos (`tenda`, `cerca_madeira`, `carroca`, `carroca_feno`, `feno`, `lenha` e `sacos`) ficam com `licencaConferida: false`. Para usá-los, ache o pacote original no OpenGameArt, confira a licença e troque o campo.

## Uso pelo gerador de zonas (#145)

O gerador só usa objetos com `licencaConferida: true` e região (`x`, `y`, `w`, `h`) em múltiplos de 32 px. Cada célula de 32×32 do objeto é **da base** se pelo menos metade dela cai no retângulo `base`; essas células têm a propriedade `colide` no `.tsj` (a colisão dos objetos vem daí, nunca da camada `colisao`). Regra e passo a passo em `docs/tecnico/2026-12-03-gerador-de-zonas.md`.

Células da base com `colide` (id local no tileset):

| Objeto | Tileset | Tiles com `colide` |
| --- | --- | --- |
| `carvalho` | `lpc-terreno.tsj` | 1022 |
| `arvore_pequena` | `lpc-terreno.tsj` | 1019, 1020 |
| `arbusto_grande_2` | `lpc-terreno.tsj` | 443, 444, 445, 475, 476, 477 |
| `tronco_cortado` | `lpc-terreno.tsj` | 428, 429 |
| `barris` | `lpc-construcoes.tsj` | 317, 318 (a coluna 319 fica de fora: a pilha da direita é cortada pela borda da folha) |
| `tocha` | `lpc-construcoes.tsj` | 765 (a haste; a chama, 733, tem `luz` e não bloqueia) |
| `parede_pedra` | `lpc-construcoes.tsj` | 419, 420, 421, 451, 452, 453 |
| `arvore_seca` | `lpc-objetos-diversos.tsj` | 81 |
| `lapides` | `lpc-objetos-diversos.tsj` | 852 a 855, 884 a 887 |

`pinheiro_copa`, `telhado_tijolo`, `janela` e `barco` estão na grade, mas não têm `base` (não bloqueiam e não servem de âncora na vegetação; entram em carimbos).

**Pendência de arte:** estes objetos estão fora da grade de 32 px e o gerador não os usa até serem recortados ou recatalogados na grade: `pinheiro_tronco` (`y` 600, `h` 40), `arbusto_grande` (`h` 80), `pedra_grande` (`y` 840, `h` 56), `porta_madeira` (`h` 48), `ponte_madeira` (`y` 528) e `parede_tijolo` (`y` 528). Por isso a ponte do jogo vai ser um carimbo montado no Tiled, e o pinheiro e a pedra grande ainda não aparecem nas zonas geradas.

## O que falta

- **Casas de madeira e paliçada** para a vila da Coroa Partida. O atlas só tem pedra e tijolo; a paliçada pode usar `cerca_madeira` depois da conferência da licença.
- **Fogueira animada.** A `tocha` é estática; a fogueira do acampamento e do santuário fica para um pacote LPC de fogo.
- **Santuário do Arauto.** Monta-se com `lapides`, `pedra_grande` e `tocha` até haver arte própria.
