# Valdren — direção de arte do mundo e da interface

Atualizado em 2026-12-02. Responde à questão 5 de `docs/proximos-passos.md` (issue #134).

## Decisão

**Decidido pelo Lucas em 2026-12-02**, depois de ver a amostra abaixo:

| Parte | Fonte | Licença |
| --- | --- | --- |
| Mundo: terreno, água, relevo, vegetação, construções e objetos | Pacotes LPC (Liberated Pixel Cup) do OpenGameArt, a começar pelo "LPC Tile Atlas" | CC-BY-SA 3.0 (muitos itens também GPL 3.0) |
| Bonecos | LPC, como já é hoje (`client/assets/provisorio/lpc`) | CC-BY-SA 3.0 / GPL 3.0 / OGA-BY 3.0 |
| Interface: molduras, botões, barras | Kits de interface CC0 (por exemplo, os do Kenney) | CC0 |
| Fontes | Fontes com licença OFL, com todos os acentos do português | OFL 1.1 |

Motivos:
- não custa nada;
- os tiles do LPC são de 32×32, na mesma perspectiva dos bonecos que o jogo já usa;
- a amostra foi aprovada.

Comprar um pacote ou contratar um artista fica como opção para depois, peça por peça, se alguma parte não agradar.

## Amostra aprovada

![Amostra da Vila com arte LPC](imagens/2026-12-02-amostra-vila-lpc.png)

Cena de 30×18 tiles, ampliada 2×, montada só com o "LPC Tile Atlas" (`terrain_atlas.png` e `base_out_atlas.png`) e os bonecos LPC do jogo. É uma amostra de estilo, não o mapa da Vila de Tharn.

**Créditos.** O LPC Tile Atlas foi publicado no OpenGameArt por adrix89 (2012), em CC-BY-SA 3.0 e GPL 3.0. O `Attribution.txt` do pacote cita como autores:
- Lanea Zimmerman (Sharm): a base de terreno, água, casas, pontes, barris e árvores;
- Daniel Eddeland: lavouras, trigo, feno e cercas;
- Casper Nilsson;
- Johann CHARLOT;
- Skyler Robert Colladay;
- Daniel Armstrong (HughSpectrum): construções de castelo;
- outros participantes do LPC.

A lista completa fica no `CREDITS` dos tilesets quando a arte entrar em `data/tilesets/`.

**Atenção à licença.** Segundo o `Attribution.txt`, algumas contribuições não são dupla CC-BY-SA/GPL:
- Casper Nilsson e Daniel Eddeland estão em GPL 3.0 ou posterior;
- Johann CHARLOT está em LGPL 3.

Peças só em GPL ou LGPL exigem cuidado num jogo comercial (fornecer a forma editável da arte). Na curadoria, prefira as peças em CC-BY-SA. Quando usar uma peça só em GPL, registre isso no `CREDITS`.

## Regras de uso

- **Crédito:** cada arquivo de arte entra com autor, licença e endereço de origem num `CREDITS.csv` ao lado, como já acontece com os bonecos.
- **Compartilhamento pela mesma licença:** CC-BY-SA vale para a arte. Se a gente modificar um desenho LPC (recolorir, editar), a versão modificada também fica em CC-BY-SA. O código do jogo não é afetado. Nos itens com licença dupla, usamos a CC-BY-SA, não a GPL.
- **Coerência:** misturar autores LPC pede curadoria, com paleta e espessura de contorno parecidas. A peça que destoar fica de fora.
- **Transição de terreno (decidido pelo Lucas em 2026-12-04, #224):** toda divisa entre terrenos diferentes leva peça de transição. Vale para grama com pedra, terra, areia, cascalho, água e deque, e também para os pisos que vêm dos carimbos e para as saídas da zona. Use bordas recortadas e cantos internos e externos; nunca uma borda reta, como se um piso estivesse colado sobre o outro. Faixas de 1 tile, que não têm peça de borda nos dois lados, ganham a grama vizinha recortando por cima. Antes de fechar um mapa, as divisas são conferidas numa prévia.
- Nada copiado de outros jogos. As referências (Tibia, Ravendawn, Lineage 2, MU, Albion) servem só como medida de qualidade e densidade.

## O que muda

- As issues de arte #138 (tileset), #139 (objetos) e #140 (interface) passam a ser curadoria e montagem desses pacotes, não encomenda de arte nova.
- A decisão 3 do plano técnico ("arte provisória com licença registrada até o marco 8") é substituída por esta. A arte LPC deixa de ser provisória.
