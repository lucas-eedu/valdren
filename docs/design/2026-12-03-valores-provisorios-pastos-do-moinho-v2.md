# Valores provisórios dos Pastos do Moinho (gerador v2)

Data: 2026-12-03

Status: **proposta provisória, a revisar pelo Lucas**. Entraram com a issue #147. Tudo aqui é disposição de mapa (semente, manchas, riacho, pontes, vegetação, bosquetes, clareiras, posição dos carimbos, das saídas e dos pontos), gravada em `data/geracao/zonas/pastos-do-moinho.json` (com `"provisorio": true`) e transformada em `data/zones/pastos-do-moinho.tmj` pelo gerador v2:

```
dotnet run --project tools/Valdren.ZoneGen -- <raiz do repositório> pastos-do-moinho
```

Trocar qualquer valor é editar a configuração e rodar o gerador de novo. Substitui o traçado dos Pastos de `docs/design/2026-12-02-valores-provisorios-vila-e-pastos.md` (o rascunho de 160×160 com tileset de cor sólida). Coordenadas em tiles, com (0, 0) no canto superior esquerdo; o retângulo de um carimbo vai do canto (x, y) até (x + largura − 1, y + altura − 1), e a reserva é o retângulo mais 1 tile.

## O que é decidido e não muda aqui

- Zona 1 dos Campos de Tharn, níveis 1 a 3, zona de combate (sem `segura`), em 96×96 tiles (#137), feita pelo gerador v2.
- Campos abertos, moinho abandonado, cercas caídas, coelhos-de-chifre, javalis do campo e os primeiros saqueadores (grupos de 2 ou 3), a carroça de suprimento do ato 1 (`docs/design/2026-12-01-regiao-campos-de-tharn.md`).
- A Vila fica ao sul e o Vau ao norte.
- Os rascunhos `moinho-abandonado`, `cerca-caida`, `carroca-roubada`, `ponte-madeira-horizontal` e `ponte-madeira-vertical` são usados como estão (decisão do dono na issue, comentário "Missão: decisão" de 2026-12-03).
- Os nomes, tipos e ids dos 22 pontos e das 2 saídas, as quantidades, os raios, os níveis e os reaparecimentos continuam os de antes. Nenhum número de `data/monsters.json` muda.

## Valores

| Valor | Proposta | Motivo |
| --- | --- | --- |
| Semente | `147` | Só precisa ser fixa para o mapa sair sempre igual. |
| Manchas | `terra` (escala 8, cobertura 0,12), `grama_florida` (escala 12, cobertura 0,12), `cascalho_escuro` (escala 9, cobertura 0,02) | Terra nua em manchas, como lavouras abandonadas; mais flores para a grama variada; pouco cascalho. Fora do caminho e dos carimbos, as manchas de terra cobrem 7,1% das células (o critério pedia pelo menos 5%). Com 0,13 a limpeza das máscaras apagava trechos da estrada; com 0,10 a cobertura ficava abaixo de 5%. |
| Riacho | `riacho` de leste a oeste, pontos `[[100, 60], [72, 60], [62, 62], [30, 62], [12, 62]]`, `larguraMin` 4 e `larguraMax` 4 | Sai pela borda leste e termina perto da oeste (coluna 10) sem tocá-la: a zona não se parte em duas e a estrada atravessa a água. A largura padrão (2 a 3) e a de 3 a 4 não serviram: a limpeza das máscaras apagava trechos do riacho de 2 ou 3 tiles em degrau, e ele ficava cortado. Com 4 fixo o riacho fica inteiro e a estrada o cruza no meio do mapa. |
| Pontes | `pontes`: `ponte-madeira-vertical` (`vertical`, `vao` 6) e `ponte-madeira-horizontal` (`horizontal`, `vao` 6) | Os rascunhos da decisão do dono, com o vão da nota de cada um. A estrada corre de sul a norte e cruza o riacho de leste a oeste, então entra a vertical, colada pelo gerador em (64, 58), retângulo de (64, 58) a (67, 65). O gerador não escreve aviso de vau. |
| Saídas | `saida_sul` em (46, 95), 4×1, para `vila-de-tharn`, destino (47, 3); `saida_norte` em (78, 0), 4×1, para `vau-do-tharn`, destino (63, 91) | Mesmos nomes, tamanhos e destinos de antes, nenhuma reservada. A do sul alinhada com a `saida_norte` da Vila (colunas 46 a 49); a do norte no mesmo lugar de antes, para a chegada do Vau continuar valendo sem mexer no Vau. |
| Chegada vinda da Vila | (47, 91), destino da `saida_norte` de `data/geracao/zonas/vila-de-tharn.json` (antes (79, 155)) | 4 tiles ao norte da `saida_sul`, na estrada. Na Vila, só esse destino mudou. |
| Chegada vinda do Vau | (79, 4), destino da `saida_sul` de `data/geracao/zonas/vau-do-tharn.json` (sem mudança) | 4 tiles ao sul da `saida_norte`, livre. |
| Áreas de interesse das chegadas | da Vila: colunas 16 a 63 nas fileiras 64 a 95; do Vau: colunas 48 a 95 nas fileiras 0 a 31 | Regra de 1 setor de 16 tiles. A área de vagar de todo ponto de monstro (raio + 3) fica fora delas. |
| Moinho | carimbo `moinho-abandonado` (8×9) em (44, 42), retângulo de (44, 42) a (51, 50) | Na faixa do meio, a oeste da estrada; o ramal que leva às ervas e ao local passa colado nele, e a estrada principal fica a cerca de 13 tiles a leste. Clareira em volta. |
| Ervas | `erva_moinho_1` (40, 40), `erva_moinho_2` (55, 40), `erva_moinho_3` (40, 53), `erva_moinho_4` (55, 53), 45 s | Uma em cada canto do moinho, por fora, a até 6 tiles dele. |
| `local_moinho` | (48, 54), raio 3 | Logo ao sul do moinho, fora da reserva, para o caminho chegar; a coluna 54 a 58 em x = 48 é livre (o `WalkIntoLocal` anda por ela). |
| Carroça | carimbo `carroca-roubada` (6×4) em (68, 28), retângulo de (68, 28) a (73, 31) | No começo da subida para o Vau, ao lado do ramal do caminho que leva ao local dela; a terra do caminho fica a 2 tiles do carimbo. **Divergência do plano**, que pedia (72, 30), encostada no lado leste da estrada: a cada mudança de posição da carroça o traçado da estrada mudava, e em (72, 30) e (80, 30) a reserva estreitava a estrada a 2 tiles com degraus, e a limpeza apagava o trecho. Em (68, 28) a estrada principal passa a cerca de 6 tiles a leste (colunas 79 a 81) e a uns 5 tiles ao sul (fileiras 36 a 41), e o ramal da carroça sai dela. |
| `local_carroca` | (70, 33), raio 3 | Logo ao sul da carroça, fora da reserva, a 2 tiles do retângulo; o `WalkIntoLocal` começa em (70, 37) e a coluna 33 a 37 é livre. |
| Pedras | `pedra_carroca_1` (68, 28), `pedra_carroca_2` (73, 28), `pedra_carroca_3` (68, 30), `pedra_carroca_4` (73, 31), 30 s | Células livres do carimbo, nos cantos da carroça (o carimbo traz o chão; dentro da reserva não precisam de caminho). |
| Cercas | `cerca-caida` (9×3) em (44, 36) (ao norte do moinho, a 4 tiles dele), (14, 24) (noroeste, perto dos saqueadores), (20, 70) (campo do sudoeste) e (62, 89) (campo do sul, a leste da estrada) | Trechos inteiros e caídos espalhados pelos campos, a pelo menos 2 tiles da estrada e fora da área de vagar dos monstros. **Divergência do plano**: a do sul ia em (60, 86), mas cruzava a área de vagar de `coelhos_leste`; desceu para (62, 89). |
| Coelhos | `coelhos_leste` (70, 80) nível 1; `coelhos_oeste` (9, 80) nível 1; `coelhos_cerca` (84, 88) nível 2; `coelhos_noroeste` (86, 72) nível 2 | Ao sul do riacho, perto da Vila, fora da área de interesse da chegada dela. |
| Javalis | `javalis_oeste` (12, 50) nível 2; `javalis_trilha` (70, 50) nível 2; `javalis_moinho` (30, 46) nível 3; `javalis_leste` (86, 46) nível 3 | Faixa do meio, entre o riacho e a carroça; o do moinho a oeste dele. |
| Saqueadores | `saqueadores_oeste` (10, 34) nível 2; `saqueadores_cerca` (24, 18) nível 2; `saqueadores_vau` (62, 38) nível 3; `saqueadores_moinho` (36, 30) nível 3 | Norte, perto da carroça roubada e do caminho, fora da área de interesse da chegada do Vau. |
| Vegetação | `bordaFloresta` 6, `densidadeFloresta` 0,3, `densidadeCampo` 0,02; `objetosFloresta`: `carvalho` 2, `arvore_pequena` 3, `arbusto_grande_2` 2; `objetosCampo`: `arbusto_grande_2` 4, `arvore_pequena` 2, `carvalho` 1, `tronco_cortado` 1 | Campo aberto com arbustos e árvores soltas; bosquetes menos densos que a mata da Orla. Fora da borda de 6 tiles e dos carimbos, 8,1% das células bloqueiam (o critério pedia no máximo 12%). |
| Bosquetes | `florestas`: elipses em (30, 84) raios (5, 4), (52, 20) raios (5, 4), (36, 10) raios (4, 3) e (20, 40) raios (4, 3) | Quebram o campo longe da estrada (a pelo menos 3 tiles da terra do caminho), sem fechar a visão. **Divergência do plano**: o de (88, 16) encostava na estrada, que sobe pelas colunas 79 a 81; passou para (36, 10). |
| Clareiras | em volta da área de vagar de cada ponto de monstro (raio + 3 + 1): quadrados de 15 tiles nos coelhos e javalis e de 13 nos saqueadores; e em volta do moinho (retângulo + 4), de (40, 38) a (55, 54) | A proteção do gerador cobre só 3 tiles; o moinho fica em destaque. |
| Nomes dos pontos | os de antes, mesmo quando a posição não bate mais com o nome (por exemplo, `coelhos_noroeste` fica no sudeste e `saqueadores_vau` fica no meio do norte) | Mantém os ids pedidos pela issue. |

## Traçado resultante

- **Estrada das carroças**: sai da `saida_sul` (colunas 47 a 49) para o norte, vira a leste por volta da fileira 64, cruza o riacho pela ponte de madeira vertical (colunas 65 e 66, fileiras 58 a 65), sobe pelas colunas 64 a 67 até a fileira 42, segue para nordeste pelas fileiras 36 a 41 até a coluna 80 e sobe pelas colunas 79 a 81 até a `saida_norte`. Sem o tabuleiro da ponte, a terra do caminho não liga as duas saídas (conferido por teste).
- **Ramais**: um ramal liga as ervas e o local do moinho (fileiras 39 a 41 e colunas 39 a 42), outro o local da carroça (colunas 69 a 72, fileiras 33 a 41).

## Limitações de arte (provisórias)

- Carimbos ainda em rascunho (`rascunho` = `true`), sem revisão do dono.
- A ponte de tábuas parece deque, e a vertical só tem 2 tiles de passagem entre os guarda-corpos. A estrada chega à cabeceira sul pela lateral (a oeste), não pelo eixo da ponte.
- Lavouras feitas só com manchas de terra, sem sulcos nem plantio: não há carimbo de lavoura para os Pastos.
- Cerca só horizontal: o carimbo `cerca-caida` não tem versão vertical, então não há cercado fechado em volta do moinho.
- Estrada com a largura padrão do gerador (2 a 3 tiles).
- `cerca_madeira` do Atlas2 sem uso.
- `arbusto_grande` e `pedra_grande` do catálogo fora da grade de 32 px, sem uso.
- Nomes de pontos que não batem mais com a posição.
- A carroça fica junto de um ramal, não encostada na estrada principal (ver a linha "Carroça").

## Conferência

Os testes de `tests/Valdren.Tests/PastosDoMoinhoZoneTests.cs` conferem os critérios da issue (estrada e ponte, riacho, moinho, carroça, ervas, cercas, campo aberto, manchas, saídas, pontos, distribuição dos monstros, áreas de vagar e chegadas), e `ZoneGenTests` confere o determinismo e a densidade mínima. Capturas de tela ficam para a conferência do dono no PR.
