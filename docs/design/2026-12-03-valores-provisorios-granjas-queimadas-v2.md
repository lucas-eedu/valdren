# Valores provisórios das Granjas Queimadas (gerador v2)

Data: 2026-12-03

Status: **proposta provisória, a revisar pelo Lucas**. Entraram com a issue #150. Tudo aqui é disposição de mapa (semente, luz ambiente, manchas, vegetação, bosquetes, clareiras, posição dos carimbos, das saídas e dos pontos), gravada em `data/geracao/zonas/granjas-queimadas.json` (com `"provisorio": true`) e transformada em `data/zones/granjas-queimadas.tmj` pelo gerador v2:

```
dotnet run --project tools/Valdren.ZoneGen -- <raiz do repositório> granjas-queimadas
```

Trocar qualquer valor é editar a configuração e rodar o gerador de novo. Substitui o traçado das Granjas de `docs/design/2026-12-02-valores-provisorios-granjas-queimadas.md` (o rascunho de 160×160 com tileset de cor sólida, gerado por `tools/gerar-zonas-rascunho.cs`). Coordenadas em tiles, com (0, 0) no canto superior esquerdo; o retângulo de um carimbo vai do canto (x, y) até (x + largura − 1, y + altura − 1), e a reserva é o retângulo mais 1 tile.

## O que é decidido e não muda aqui

- Zona 4 dos Campos de Tharn, níveis 6 a 8, zona de combate (sem `segura`), em 96×96 tiles (#137), feita pelo gerador v2.
- Fazendas queimadas na Noite das Cinzas e nunca reocupadas; mortos inquietos, saqueadores (grupos de 2 ou 3) e arqueiros; o cemitério do ato 3 (`docs/design/2026-12-01-regiao-campos-de-tharn.md`).
- O Vau fica ao sul, as Colinas a oeste e a Orla ao norte.
- Os rascunhos `granja-queimada`, `celeiro-queimado`, `espantalho-lavoura` e `cemiterio` são usados como estão, e o `cerca-caida` (aceito na #147) também (decisão do dono na issue, comentário "Missão: decisão" de 2026-12-03). O poço fica fora (a peça do pacote é só CC-BY 3.0/GPL).
- Os nomes, tipos e ids dos 22 pontos e das 3 saídas, as quantidades, os raios, os níveis e os reaparecimentos continuam os de antes. Nenhum número de `data/monsters.json` muda e nenhum texto de jogo muda.

## Valores

| Valor | Proposta | Motivo |
| --- | --- | --- |
| Semente | `150` | Só precisa ser fixa para o mapa sair sempre igual. |
| Luz ambiente | `luzAmbiente` `#ffa09888` (RGB 160, 152, 136) | Cinza de cinzas, levemente quente. Luminância 0,598: mais escura que o dia e mais clara que a Orla (0,39), acima do limiar 0,5, então a zona não é escura e o jogador não ganha a luz fraca. |
| Manchas | `terra_vermelha` (escala 10, cobertura 0,14), `cascalho_escuro` (escala 8, cobertura 0,10), `terra_escura` (escala 12, cobertura 0,06); sem `grama_florida` | Terra queimada e cinzas em manchas; a `terra_escura` faz as vezes de grama seca, que não tem bloco. Fora do caminho e dos carimbos, terra queimada (740 células) e cinzas (357 células) cobrem juntas 13,9% das células (o critério pedia pelo menos 12%). Não há grama florida no `chao_2`. |
| Vegetação | `bordaFloresta` 6, `densidadeFloresta` 0,25, `densidadeCampo` 0,02; `objetosFloresta`: `arvore_seca` 4, `tronco_cortado` 2, `arvore_pequena` 1; `objetosCampo`: `arvore_seca` 4, `tronco_cortado` 2, `arbusto_grande_2` 1 | Árvores secas e tocos espalhados, pouca coisa verde, mata da borda rala. O gerador aceitou a `arvore_seca`: a zona tem 65 bases dela (tile 81 do `lpc-objetos-diversos.tsj`; o critério pedia pelo menos 8). |
| Bosquetes secos | `florestas`: elipses em (52, 80) raios (6, 5) e em (60, 14) raios (5, 4) | Quebram o campo onde não há monstro nem carimbo. |
| Saídas | `saida_sul` em (36, 94), 8×2, para `vau-do-tharn`, destino (79, 4); `saida_colinas` em (0, 76), 2×8, para `colinas-do-vigia`, destino (91, 47); `saida_orla` em (36, 0), 8×2, para `orla-da-mata`, destino (79, 91) | Mesmos nomes, tamanhos, lados e destinos de antes, nenhuma reservada. A do norte e a do oeste ficam no mesmo lugar do rascunho, e as chegadas da Orla e das Colinas continuam valendo sem mexer nelas. |
| Chegada vinda do Vau | (40, 91), destino da `saida_granjas` de `data/geracao/zonas/vau-do-tharn.json` (antes (40, 155)) | 3 tiles ao norte da `saida_sul`. No Vau, só esse destino mudou (`data/zones/vau-do-tharn.tmj` regerado, com 1 linha diferente). |
| Chegada vinda das Colinas | (4, 80), destino da `saida_granjas` de `data/geracao/zonas/colinas-do-vigia.json` (sem mudança) | 3 tiles a leste da `saida_colinas`. |
| Chegada vinda da Orla | (40, 4), destino da `saida_granjas` de `data/geracao/zonas/orla-da-mata.json` (sem mudança) | 3 tiles ao sul da `saida_orla`. |
| Áreas de interesse das chegadas | do Vau: colunas 16 a 63 nas fileiras 64 a 95; das Colinas: colunas 0 a 31 nas fileiras 64 a 95; da Orla: colunas 16 a 63 nas fileiras 0 a 31 | Regra de 1 setor de 16 tiles. A área de vagar de todo ponto de monstro (raio + 3) fica fora delas. |
| Cemitério | carimbo `cemiterio` (11×9) em (80, 4), retângulo de (80, 4) a (90, 12); portão em (84, 12) a (86, 12) | Canto nordeste, o mais longe do Vau, a pelo menos 10 tiles de toda saída, com os mortos mais fortes (nível 8). O interior livre (fileiras 1 e 4 e o bloco do portão) é alcançável das três chegadas. |
| `local_cemiterio` | (85, 15), raio 3 | Logo ao sul do portão, fora da reserva, com terra do caminho perto; a coluna 15 a 19 em x = 85 é livre (o `WalkIntoLocal` anda por ela). |
| Mortos do cemitério | `mortos_cemiterio_oeste` (80, 18) e `mortos_cemiterio_leste` (90, 18), nível 8 | Dos dois lados da saída do cemitério, a oeste e a leste do local, fora do carimbo. |
| Granja do Norte | casa `granja-queimada` (8×7) em (4, 6), retângulo de (4, 6) a (11, 12); celeiro `celeiro-queimado` (9×7) em (18, 6), retângulo de (18, 6) a (26, 12) | Noroeste, perto do caminho para a Orla, no canto livre de áreas de interesse (colunas 0 a 15). |
| Pontos da Granja do Norte | `arqueiro_casa_norte` (8, 10), célula (4, 4) da casa, nível 7; `caixa_granja_norte` (6, 10), célula (2, 4), 30 s; `local_granja_norte` (8, 16), raio 3; `saqueadores_granja_norte` (8, 24), nível 7 | O arqueiro e a caixa dentro das paredes queimadas; o local logo ao sul, fora da reserva (o `WalkIntoLocal` começa em (8, 20)); os saqueadores na frente da casa. |
| Granja do Leste | casa `granja-queimada` em (84, 30), retângulo de (84, 30) a (91, 36); celeiro `celeiro-queimado` em (82, 46), retângulo de (82, 46) a (90, 52) | Na faixa leste. |
| Pontos da Granja do Leste | `arqueiro_casa_leste` (88, 34), célula (4, 4) da casa, nível 7; `saqueadores_casa_leste` (74, 33), nível 7; `arqueiros_celeiro_leste` (86, 49), célula (4, 3) do celeiro, nível 7, com o surgimento nas fileiras 2 a 4 e colunas 3 a 5 do carimbo, livres; `saqueadores_celeiro_leste` (86, 60), nível 7 | Arqueiros saqueando a casa e o celeiro; saqueadores na frente da casa e atrás do celeiro. |
| Granja do Sul | casa `granja-queimada` em (78, 70), retângulo de (78, 70) a (85, 76); celeiro `celeiro-queimado` em (86, 80), retângulo de (86, 80) a (94, 86) | Sudeste: a granja mais perto do Vau que cabe fora das áreas de interesse. |
| Pontos da Granja do Sul | `arqueiro_casa_sul` (82, 74), célula (4, 4), nível 6; `saqueadores_casa_sul` (70, 80), nível 6; `mortos_campo_sul` (70, 70), nível 6; `mortos_campo_sul_fundo` (78, 89), nível 6 | Nível 6, o mais baixo, no sul. |
| Campo do meio | `mortos_campo_norte` (30, 40) e `mortos_campo_norte_sul` (30, 54), nível 7; `mortos_campo_leste` (74, 52), nível 7; `saqueadores_estrada_sul` (48, 58), nível 6 | Faixa do meio (fileiras 32 a 63), livre das áreas de interesse. |
| Lavouras mortas | carimbo `espantalho-lavoura` (7×5) em (20, 20) (a 8 tiles do celeiro do Norte), (64, 40) (a 12 tiles do celeiro do Leste) e (60, 66) (a 12 tiles da casa do Sul), retângulo da última de (60, 66) a (66, 70) | Cada lavoura fica a até 12 tiles de uma granja. **Divergência do plano**, que pedia (16, 44), (44, 36), (64, 40) e (20, 68): três delas ficavam a mais de 12 tiles de qualquer casa ou celeiro, contra o critério da issue. A do Norte passou primeiro por (16, 16) e (16, 18), mas a reserva dela estreitava o caminho até o `local_granja_norte` em degraus, e a limpeza apagava a terra do ramal; em (20, 20) o ramal passa inteiro entre o celeiro e a lavoura. |
| Espigas | `espiga_campo_sul_1` (57, 66), `_2` (57, 70), `_3` (59, 73) e `_4` (62, 73), 30 s | Em volta da lavoura do sul (metade sul, fileira 66), fora da reserva dela e a até 3 tiles, dentro da área de interesse da chegada do Vau (sem monstros vagando). **Divergência do plano**, que pedia (18, 66), (28, 66), (18, 74) e (28, 74), em volta da lavoura de (20, 68), que saiu (ver a linha anterior). |
| Cercas | `cerca-caida` (9×3) em (12, 50), (64, 60) e (24, 78) | Trechos caídos pelos campos, fora das áreas de surgimento dos monstros e a pelo menos 2 tiles da terra do caminho. O carimbo só existe na horizontal. |
| Clareiras | em volta da área de vagar de cada ponto de monstro (raio + 3 + 1): quadrados de 15 tiles nos mortos dos campos, de 13 nos saqueadores, de 11 nos mortos do cemitério e nos arqueiros do celeiro e de 9 nos arqueiros das casas (o dos mortos do fundo cortado em 14 de altura, na borda sul); em volta das colunas dos dois `local` ((5, 14) e (82, 14), 7×8); da lavoura das espigas ((55, 64), 12×11); e da faixa de chegada de cada saída ((36, 88) 8×6, (2, 76) 6×8 e (36, 2) 8×6) | A proteção do gerador cobre só 3 tiles, e o vagar dos mortos vai a 6. |
| Nomes dos pontos | os de antes, mesmo quando a posição não bate mais com o nome (por exemplo, `mortos_campo_norte` fica no meio da zona, `saqueadores_estrada_sul` no meio e as `espiga_campo_sul_*` no centro-sul) | Mantém os ids pedidos pela issue. |

## Conferência dos carimbos

A camada `colisao` dos cinco carimbos bate com a descrição do plano: `granja-queimada` em (1, 2), (2, 2), (3, 2), (5, 2), (6, 2), (1, 3), (3, 3) e (6, 4); `celeiro-queimado` em (0–3, 1), (2, 4), (6, 4) e (7, 4); `espantalho-lavoura` em (3, 2), (1, 3) e (5, 4); `cemiterio` com a cerca em volta, o portão nas colunas 4 a 6 da fileira 8 e as lápides nas células do plano. Nenhuma divergência.

## Divergências em relação ao estado do develop

Nenhuma no estado descrito pelo plano (script, saídas, chegadas, carimbos, catálogo e gerador conferidos em `1afb788`). As divergências de traçado estão nas linhas "Lavouras mortas" e "Espigas".

## Limitações de arte (provisórias)

- Carimbos ainda em rascunho (`rascunho` = `true`), sem revisão do dono.
- Sem poço: a peça do pacote é só CC-BY 3.0/GPL.
- Árvores queimadas sem arte própria: só a `arvore_seca` do Atlas2.
- Sem bloco de grama seca: as manchas usam `terra_vermelha`, `cascalho_escuro` e `terra_escura`.
- O cemitério do carimbo tem cerca de madeira, enquanto o texto da missão `os-mortos-das-granjas` fala em "muro do cemitério" (texto não mudado; fica para o dono).
- Luz ambiente única para a zona inteira (o formato não tem luz por área).
- Estradas com a largura padrão do gerador (2 a 3 tiles).
- Cerca só horizontal: o carimbo `cerca-caida` não tem versão vertical.
- Nomes de pontos que não batem mais com a posição.

## Conferência

Os testes de `tests/Valdren.Tests/GranjasQueimadasZoneTests.cs` conferem os critérios da issue (luz, manchas, árvores secas, lavouras, granjas, cercas, cemitério, locais, espigas, saídas, pontos, níveis, áreas de surgimento e de vagar e chegadas), `TharnDraftZonesTests` confere as saídas casadas com as zonas vizinhas, e `ZoneGenTests` confere o determinismo e a densidade mínima. Capturas de tela ficam para a conferência do dono no PR.
