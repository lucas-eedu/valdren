# Vila de Tharn feita à mão (#224)

Status: **direção aprovada pelo Lucas em 2026-12-04** nas rodadas de prévia. Os detalhes (posições, quantidades, tiles) são **decididos por delegação, a revisar**.

## Por quê

No teste da v0.1.0, a Vila gerada parecia vazia: chão liso, casas soltas, nenhuma rua ou praça e bordas retas entre os terrenos. A decisão foi refazer a Vila à mão como cena de referência e depois levar o padrão ao gerador (#225).

## Como foi feito

Foram rodadas curtas. Em cada uma, o Lucas aprovou uma imagem.

1. **Referências.** O Lucas apontou o que agradava nas imagens do Ravendawn:
   - chão cheio de detalhe;
   - ruas de pedra ligando tudo;
   - casas coladas;
   - rio com margem trabalhada.

   O que não queria: nada apertado demais nem escuro demais. O que a Vila precisava ter: praça com poço, mercado, hortas e cais.
2. **Planta em blocos.** A disposição foi aprovada sem mudanças.
3. **Montagem com os tiles LPC.** Na revisão, o Lucas pediu:
   - transição entre terrenos (virou regra, ver abaixo);
   - árvores nas áreas vazias;
   - a rua de pedra até as saídas;
   - tochas no lugar das lanternas;
   - a moldura da praça só em volta do poço.

## O que tem na Vila

- **Praça central** de pedra em espinha, com o poço de telhado no meio. Em volta do poço há uma moldura de lajota, quatro bancos e tochas nos cantos.
- **Ruas de pedra:**
  - da saída norte até a praça, saindo pelo portão;
  - a rua dos templos, entre o templo de Doran e o posto do Mareth;
  - a rua dos mestres;
  - a rua sul, alinhada com o portão sul e saindo da paliçada.
- **Mercado** em deque de madeira, com duas barracas de toldo listrado, placa pendurada e barris.
- **Casas** coladas a oeste da praça, forja de Olna, casa do Tobias e fileira dos mestres.
- **Hortas** cercadas, com plantação em fileiras.
- **Vegetação:**
  - 45 árvores e 8 moitas dentro da paliçada;
  - cerca de 160 árvores e 25 moitas no bosque de fora;
  - manchas de grama florida e pedrinhas e tufos espalhados.
- **Rio e cais:** nada de árvore, flor ou pedra dentro da água. A poça do cais ganhou a borda do bloco de água.

Pontos, saídas, paliçada, rio e cais ficaram onde o gerador os pôs. As missões, os NPCs e a caminhada automática não mudam.

## Regra de transição

Toda divisa entre terrenos leva peça de transição. A regra está em `docs/design/2026-12-02-direcao-de-arte.md`, na seção "Regras de uso". Na Vila, isso virou três passadas:

- **Pedra e deque.** A grama de borda (bloco `grama`) fica por cima, com o piso também na camada de baixo. O contorno da pedra avança ou recua um tile aqui e ali, para não ficar retangular.
- **Terra, terra escura, terra vermelha, areia e cascalho**, inclusive os pisos dos carimbos. Cada mancha usa as bordas do próprio bloco. Por baixo fica grama, ou pedra quando encosta numa rua. Nas faixas de 1 tile, a grama vizinha recorta por cima.
- **Água do cais.** Usa as bordas do bloco `agua_na_grama`.

## Arquivos

- `data/zones/vila-de-tharn.tmj` tem a marca `ajustada_a_mao = true`. O gerador recusa sobrescrevê-lo, e o teste `Vila_de_Tharn_feita_a_mao_nao_e_sobrescrita_pelo_gerador` confere isso.
- `tools/arte/compor-vila-de-tharn.mjs` monta a Vila sobre a base do gerador. Ele serve de referência para a #225: tiles da pedra em espinha, do deque e da lajota, passadas de transição, árvores, água e detalhes.
- `tools/arte/renderizar-zona.mjs` gera as prévias de qualquer `.tmj` com o Edge headless.

## Prévias

| | Antes | Depois |
|---|---|---|
| Norte | ![antes norte](imagens/2026-12-04-vila-de-tharn-antes-norte.png) | ![depois norte](imagens/2026-12-04-vila-de-tharn-depois-norte.png) |
| Sul | ![antes sul](imagens/2026-12-04-vila-de-tharn-antes-sul.png) | ![depois sul](imagens/2026-12-04-vila-de-tharn-depois-sul.png) |

Praça de perto:

![praça](imagens/2026-12-04-vila-de-tharn-praca.png)

## Licenças

Não entrou arte nova. Todos os tiles vêm dos tilesets LPC que já estão em `data/tilesets/`, com créditos em `data/tilesets/CREDITS.csv`.

## Pendências

- A conferência visual no cliente (Godot) fica com o Lucas.
- A divisa entre a pedra da praça e o deque do mercado ficou reta. Um deque de madeira sobre a pedra é plausível, mas fica a revisar.
- O que foi para o gerador (#225) e o que ficou de fora: `docs/arte/2026-12-04-padrao-da-vila-no-gerador.md`.
