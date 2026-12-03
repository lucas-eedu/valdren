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

## O que falta

- **Casas de madeira e paliçada** para a vila da Coroa Partida. O atlas só tem pedra e tijolo; a paliçada pode usar `cerca_madeira` depois da conferência da licença.
- **Fogueira animada.** A `tocha` é estática; a fogueira do acampamento e do santuário fica para um pacote LPC de fogo.
- **Santuário do Arauto.** Monta-se com `lapides`, `pedra_grande` e `tocha` até haver arte própria.
