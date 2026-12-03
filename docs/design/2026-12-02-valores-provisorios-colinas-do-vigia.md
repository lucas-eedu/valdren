# Valores provisórios das Colinas do Vigia

Data: 2026-12-02

> **Traçado substituído (issue #149, 2026-12-03).** As Colinas passaram a sair do gerador v2, em 96×96, e o traçado deste documento (encostas, elevação, torre de cor sólida, posições dos pontos e das saídas) foi substituído pelo de `2026-12-03-valores-provisorios-colinas-do-vigia-v2.md`. Os ids, quantidades, raios, níveis e reaparecimentos dos pontos continuam valendo.

Status: **proposta provisória, a revisar pelo Lucas**. Entraram com a tarefa 8.1b (issue #73). Tudo aqui é disposição de mapa (posições, tamanhos e quantidades) e arte de cor sólida, gravada por `tools/gerar-zonas-rascunho.cs` em `data/zones/colinas-do-vigia.tmj`. O mapa leva a propriedade `provisorio`; trocar qualquer valor é mudar o script e rodá-lo de novo (`dotnet run tools/gerar-zonas-rascunho.cs -- <raiz do repositório>`). Retângulos em tiles, inclusivos, (coluna, fileira).

## O que é decidido e não muda aqui

- Zona 3 dos Campos de Tharn, "Colinas do Vigia", níveis 5 a 7: "colinas pedregosas, ruína de uma torre de vigia do antigo reino", com "lobos, rastros do culto" (`docs/design/2026-12-01-regiao-campos-de-tharn.md`). Na torre, os guardas do rei acenderam o alarme na Noite das Cinzas; o ato 3 começa lá.
- Monstros das Colinas: Lobo das colinas (níveis 5 a 7, agressivo, em bando de 3 ou 4) e Acólito do culto (níveis 7 a 10), ambos já em `data/monsters.json`.
- Zonas de 160×160 tiles de 32 px, com mais de um caminho sempre que possível. As Colinas **não** são zona segura.
- Formato de zona do plano técnico (`docs/tecnico/formato-de-zona.md`): Tiled `.tmj` com as camadas `chao`, `decoracao`, `colisao`, `saidas` e `pontos`.
- Nome de exibição "Colinas do Vigia".

Nada abaixo contradiz isso.

## Traçado e arte

| Item | Valor | Motivo |
| --- | --- | --- |
| Arte | só grama (GID 1), terra (GID 2) e parede (GID 4, pedra cinza) do tileset atual; sem tile novo | Rocha, encosta e torre de pedra cabem no cinza da parede; o tileset e os GIDs das outras zonas não mudam. |
| Encosta sul | rocha nas fileiras 108 a 111, colunas 0 a 159; passagens livres nas colunas 36 a 43 e 116 a 123 | Separa a chegada do Vau do meio das colinas; duas subidas dão dois caminhos para o leste e o norte. |
| Encosta norte | rocha nas fileiras 40 a 43, colunas 0 a 159; passagens livres nas colunas 66 a 73 e 116 a 123 | Separa o meio do alto das colinas (saída para a Orla); de novo duas subidas. |
| Elevação | anel de rocha de 2 tiles, contornos de (22, 56) a (62, 96) e de (23, 57) a (61, 95); rampa leste nas fileiras 78 a 81 das colunas 61 e 62; rampa sul nas colunas 38 a 41 das fileiras 95 e 96 | Representa a torre "numa elevação" no mapa de cima: a colina só se sobe pelas rampas. |
| Ruína da torre de vigia | chão de terra de (35, 69) a (45, 79); paredes de pedra no contorno de (34, 68) a (46, 80); porta nas colunas 39 a 41 da fileira 80; brecha (parede caída) nas fileiras 72 e 73 da coluna 46 | Torre de 13×13 tiles, aberta por uma porta e por uma parede caída (ruína). O interior fica livre e sem monstro; o tile de referência para o ponto `local` da tarefa 8.4c é (40, 74). |
| Trilhas de terra | T1: colunas 118 a 121, fileiras 0 a 159; T2: fileiras 78 a 81, colunas 47 a 159; T3: colunas 38 a 41, fileiras 81 a 131, e fileiras 130 e 131, colunas 38 a 121; T4: colunas 68 a 71, fileiras 22 a 77, e fileiras 22 e 23, colunas 68 a 121 | Trilhas que se cruzam e ligam as três saídas e a torre: T1 do sul ao norte; T2 da torre, pela rampa leste, até a passagem leste; T3 da porta, pela rampa sul e pela passagem oeste da encosta sul, de volta à T1; T4 da T2, pela passagem oeste da encosta norte, até a T1. |
| Rochas soltas | (12, 30)–(17, 34), (100, 15)–(105, 19), (80, 62)–(84, 66), (140, 50)–(145, 54), (95, 140)–(100, 144) | "Colinas pedregosas", sem fechar caminho nem tocar raio de vagar. |

## Saídas e chegadas

Geometria da tabela de passagens da issue; cada passagem tem 8×2 tiles (ou 2×8, a do leste), colada na borda.

| Saída | Retângulo (tiles) | Destino | Chegada | Situação |
| --- | --- | --- | --- | --- |
| `saida_sul` | (116, 158), 8×2 | `vau-do-tharn` | (40, 4) | ativa |
| `saida_granjas` | (158, 76), 2×8 | `granjas-queimadas` | (4, 80) | ativa (era `reservada`; deixou de ser com a tarefa 8.1c, issue #74) |
| `saida_orla` | (116, 0), 8×2 | `orla-da-mata` | (40, 155) | ativa (era `reservada`; deixou de ser com a tarefa 8.1d, issue #75) |
| Vau `saida_colinas` | (36, 0), 8×2 (inalterada) | `colinas-do-vigia` | (120, 155) | passa a ativa |

As chegadas nas Colinas, pela mesma tabela: vindo do Vau, (120, 155); vindo das Granjas, (155, 80); vindo da Orla, (120, 4). As três são livres, ficam fora das saídas e a pelo menos 2 tiles delas.

## Pontos de monstro

Níveis da zona 5 a 7, dentro da faixa de cada monstro; raio de vagar = `raio` + 3.

| Id de objeto | Nome | Tile | `id` | `quantidade` | `raio` | `nivel` | Motivo |
| --- | --- | --- | --- | --- | --- | --- | --- |
| 4 | `lobos_sul_oeste` | (30, 125) | `lobo-das-colinas` | 3 | 3 | 5 | Pé da encosta sul, oeste |
| 5 | `lobos_sul_centro` | (75, 142) | `lobo-das-colinas` | 3 | 3 | 5 | Pé da encosta sul, centro |
| 6 | `lobos_sudeste` | (150, 122) | `lobo-das-colinas` | 3 | 3 | 6 | Pé da encosta sul, leste |
| 7 | `lobos_meio_norte` | (92, 54) | `lobo-das-colinas` | 4 | 3 | 6 | Meio das colinas, sob a encosta norte |
| 8 | `lobos_meio_leste` | (100, 95) | `lobo-das-colinas` | 4 | 3 | 6 | Meio das colinas, entre a T2 e a encosta sul |
| 9 | `lobos_norte_oeste` | (40, 20) | `lobo-das-colinas` | 4 | 3 | 7 | Alto das colinas, oeste |
| 10 | `lobos_norte_centro` | (85, 30) | `lobo-das-colinas` | 3 | 3 | 7 | Alto das colinas, centro |
| 11 | `lobos_nordeste` | (150, 30) | `lobo-das-colinas` | 3 | 3 | 7 | Alto das colinas, leste |
| 12 | `acolitos_torre_leste` | (52, 74) | `acolito-do-culto` | 2 | 2 | 7 | Na elevação, entre a rampa leste e a brecha |
| 13 | `acolitos_torre_sul` | (40, 88) | `acolito-do-culto` | 2 | 2 | 7 | Na elevação, entre a rampa sul e a porta |
| 14 | `acolito_torre_norte` | (40, 62) | `acolito-do-culto` | 1 | 1 | 7 | Na elevação, atrás da torre (raio 1 porque a faixa entre o anel e a parede da torre tem só 10 fileiras livres, 58 a 67) |

São 11 pontos e 32 monstros (27 lobos e 5 acólitos), perto dos 29 dos Pastos e dos 29 do Vau. Os níveis sobem do sul (5) para o norte (7), no caminho para a Orla; os acólitos ficam no nível 7 (o mínimo deles nos dados), só na elevação, como "rastros do culto" perto da torre; o interior da torre fica livre. Todo raio de vagar é livre, dentro da grade, fora das saídas, fora do interior da torre e fora da área de interesse das três chegadas: nenhum tile de vagar fica nas colunas 96 a 143 com fileiras 128 a 159 (chegada do Vau), nas colunas 128 a 159 com fileiras 64 a 111 (chegada das Granjas) nem nas colunas 96 a 143 com fileiras 0 a 31 (chegada da Orla). A zona não tem ponto de entrada, renascimento, NPC, local nem coleta. (Atualização da tarefa 8.5: as Colinas ganharam um ponto `coleta`, da insígnia do vigia; ver `docs/design/2026-12-02-valores-provisorios-missoes-secundarias.md`.)

Atualização da tarefa 8.4c (issue #81): para a missão principal `o-sinal-nas-colinas`, a torre ganhou dois pontos no interior, o `local_torre` (id 16), `local` `torre-de-vigia` em (40, 74) com raio 3, e o `sinal_torre` (id 17), `coleta` `sinal-do-culto` em (37, 71) com 30 s; o `nextobjectid` subiu de 16 para 18. O interior continua sem ponto de monstro. Ver `docs/design/2026-12-02-valores-provisorios-missoes-ato-3.md`.

## Onde é conferido

- `tests/Valdren.Tests/ColinasDoVigiaZoneTests.cs`: só grama, terra e pedra; encostas de ponta a ponta com as duas passagens cada; mais de um caminho (com qualquer passagem fechada as três saídas seguem alcançáveis; sem as duas da encosta sul, o leste e o norte ficam fora de alcance; sem as duas da encosta norte, o norte fica fora de alcance); anel da elevação com as duas rampas; paredes da torre com porta e brecha e interior livre, alcançável e sem monstro (só com os dois pontos da tarefa 8.4c, conferidos em tile livre, fora de saída e alcançáveis); saídas da tabela; chegadas Vau ↔ Colinas, Granjas ↔ Colinas e Orla ↔ Colinas; os 11 pontos de monstro com raio livre e fora das áreas de interesse das chegadas.
- `tests/Valdren.Tests/TharnDraftZonesTests.cs`: grade 160×160, zona não segura, tileset provisório, saídas livres e chegadas Vau ↔ Colinas.
- `tests/Valdren.Tests/WorldLoaderTests.cs`: as zonas sobem e Vau ↔ Colinas fica ativa. Desde a tarefa 8.1c (issue #74), Colinas ↔ Granjas também fica ativa, e desde a tarefa 8.1d (issue #75), Colinas ↔ Orla: as três saídas das Colinas ficam ativas.
- `tests/Valdren.Tests/ZoneMinimapTests.cs`: o minimapa das Colinas, com a saída leste reconhecida como saída de borda.
- `tests/Valdren.Tests/ZoneContentTests.cs`: integridade de todas as zonas de `data/zones/`.

## Fica para depois

- Arte final das colinas, das encostas e da ruína (a arte continua de cor sólida).
