# Valores provisórios das Granjas Queimadas

Data: 2026-12-02

> **Traçado substituído (issue #150, 2026-12-03).** As Granjas Queimadas vêm do gerador v2, em 96×96 tiles; o traçado e as posições deste documento foram substituídos pelos de `docs/design/2026-12-03-valores-provisorios-granjas-queimadas-v2.md`. Os ids, as quantidades, os raios, os níveis e os reaparecimentos daqui continuam valendo. O script `tools/gerar-zonas-rascunho.cs` não grava mais as Granjas.

Status: **proposta provisória, a revisar pelo Lucas**. Entraram com a tarefa 8.1c (issue #74). Tudo aqui é disposição de mapa (posições, tamanhos e quantidades) e arte de cor sólida, gravada por `tools/gerar-zonas-rascunho.cs` em `data/zones/granjas-queimadas.tmj`. O mapa leva a propriedade `provisorio`; trocar qualquer valor é mudar o script e rodá-lo de novo (`dotnet run tools/gerar-zonas-rascunho.cs -- <raiz do repositório>`). Retângulos em tiles, inclusivos, (coluna, fileira).

## O que é decidido e não muda aqui

- Zona 4 dos Campos de Tharn, "Granjas Queimadas", níveis 6 a 8: "fazendas queimadas na Noite das Cinzas, nunca reocupadas", com "mortos inquietos, saqueadores" (`docs/design/2026-12-01-regiao-campos-de-tharn.md`). No ato 3, "nas Granjas Queimadas, os mortos não descansam".
- As Colinas do Vigia e as Granjas se ligam entre si.
- Monstros das Granjas: Morto das Granjas (níveis 6 a 8, agressivo, lento, resistente), Saqueador (níveis 2 a 7, em grupo de 2 ou 3) e Saqueador arqueiro (níveis 4 a 7, ataca de longe), todos já em `data/monsters.json`.
- Zonas de 160×160 tiles de 32 px, com mais de um caminho sempre que possível. As Granjas **não** são zona segura.
- Formato de zona do plano técnico (`docs/tecnico/formato-de-zona.md`): Tiled `.tmj` com as camadas `chao`, `decoracao`, `colisao`, `saidas` e `pontos`.
- Nome de exibição "Granjas Queimadas".

Nada abaixo contradiz isso.

## Traçado e arte

| Item | Valor | Motivo |
| --- | --- | --- |
| Arte | só grama (GID 1), terra (GID 2), parede (GID 4, pedra cinza) e madeira (GID 5) do tileset atual; sem tile novo | A terra marrom faz o papel da terra queimada e a madeira, o das paredes de fazenda; o tileset e os GIDs das outras zonas não mudam. Um tile de terra queimada pode vir com a arte final. |
| Estradas de terra | E1: colunas 38 a 41, fileiras 0 a 159; E2: fileiras 78 a 81, colunas 0 a 121; E3: fileiras 28 a 31, colunas 41 a 121; E4: colunas 118 a 121, fileiras 28 a 131; E5: fileiras 128 a 131, colunas 41 a 121 | Um anel em volta das granjas, mais uma travessa até a saída oeste: mais de um caminho entre as três saídas e as granjas. |
| Granja do Norte | casa 1: chão de terra de (53, 39) a (63, 47), paredes de madeira no contorno de (52, 38) a (64, 48), porta nas colunas 57 a 59 da fileira 48; celeiro 1 desabado: bloco de madeira de (72, 36) a (82, 44); campo queimado de (88, 36) a (114, 74) com cerca caída no contorno de (86, 34) a (116, 76), aberta nas colunas 100 a 103 da fileira 34, nas fileiras 44 a 47 da coluna 86, nas fileiras 54 a 57 da coluna 116 e nas colunas 98 a 101 da fileira 76 | Uma casa com interior, um celeiro em ruína e um campo cercado por cerca caída, aberta nos quatro lados. |
| Granja do Sul | casa 3: chão de terra de (85, 101) a (95, 109), paredes de madeira no contorno de (84, 100) a (96, 110), porta nas colunas 89 a 91 da fileira 100; celeiro 3 desabado: bloco de madeira de (100, 112) a (108, 120); campo queimado de (64, 86) a (80, 124) com cerca caída no contorno de (62, 84) a (82, 126), aberta nas colunas 70 a 73 da fileira 84, nas fileiras 100 a 103 da coluna 62, nas fileiras 112 a 115 da coluna 82 e nas colunas 70 a 73 da fileira 126 | Igual à do Norte, perto da chegada do Vau. |
| Granja do Leste | casa 2: chão de terra de (133, 51) a (143, 59), paredes de madeira no contorno de (132, 50) a (144, 60), porta nas fileiras 54 a 56 da coluna 132; celeiro 2: chão de terra de (131, 97) a (147, 109), paredes de madeira no contorno de (130, 96) a (148, 110), porta nas colunas 138 a 140 da fileira 96 e parede queimada caída nas fileiras 102 a 104 da coluna 148; campo queimado de (126, 66) a (156, 90) entre trechos de cerca caída nas fileiras 64 e 92 (colunas 124 a 158), abertos nas colunas 130 a 133 e 148 a 151 (fileira 64) e 138 a 141 e 152 a 155 (fileira 92) | A maior granja, com o celeiro onde os arqueiros saqueiam. |
| Cemitério | muro de pedra no contorno de (128, 8) a (152, 26); portão nas colunas 138 a 141 da fileira 26; brecha nas fileiras 15 a 18 da coluna 128; 12 lápides de pedra de 1 tile nas fileiras 10 e 24, colunas 131, 134, 137, 143, 146 e 149; interior de grama de (129, 9) a (151, 25) | "Pequeno cemitério" no canto nordeste, longe da entrada do Vau e no caminho para a Orla, onde os mortos são mais fortes. |

## Saídas e chegadas

Geometria da tabela de passagens da issue; cada passagem tem 8×2 tiles (ou 2×8, a do oeste), colada na borda.

| Saída | Retângulo (tiles) | Destino | Chegada | Situação |
| --- | --- | --- | --- | --- |
| `saida_sul` | (36, 158), 8×2 | `vau-do-tharn` | (120, 4) | ativa |
| `saida_colinas` | (0, 76), 2×8 | `colinas-do-vigia` | (91, 47) desde a #149 (antes (155, 80)) | ativa |
| `saida_orla` | (36, 0), 8×2 | `orla-da-mata` | (79, 91) desde a #151 (antes (120, 155), na Orla de 160×160) | ativa (era `reservada`; deixou de ser com a tarefa 8.1d, issue #75) |
| Vau `saida_granjas` | (116, 0), 8×2 (inalterada) | `granjas-queimadas` | (40, 155) | passa a ativa |
| Colinas `saida_granjas` | (158, 76), 2×8 (inalterada); (94, 44), 2×8 desde a #149 | `granjas-queimadas` | (4, 80) | passa a ativa |

Desde a #149 as Colinas vêm do gerador v2, em 96×96 (`2026-12-03-valores-provisorios-colinas-do-vigia-v2.md`): a saída delas para as Granjas fica em (94, 44), 2×8, e continua chegando em (4, 80); a saída das Granjas para as Colinas chega em (91, 47).

As chegadas nas Granjas, pela mesma tabela: vindo do Vau, (40, 155); vindo das Colinas, (4, 80); vindo da Orla, (40, 4) (desde a #151 gravada na `saida_granjas` de `data/geracao/zonas/orla-da-mata.json`). As três são livres, ficam fora das saídas e a pelo menos 2 tiles delas.

## Pontos de monstro

Níveis da zona 6 a 8, dentro da faixa de cada monstro; raio de vagar = `raio` + 3.

| Id de objeto | Nome | Tile | `id` | `quantidade` | `raio` | `nivel` | Motivo |
| --- | --- | --- | --- | --- | --- | --- | --- |
| 4 | `mortos_campo_sul` | (70, 104) | `morto-das-granjas` | 3 | 3 | 6 | Campo sul, perto da chegada do Vau |
| 5 | `mortos_campo_sul_fundo` | (72, 118) | `morto-das-granjas` | 3 | 3 | 6 | Campo sul, metade de baixo |
| 6 | `mortos_campo_norte` | (96, 46) | `morto-das-granjas` | 3 | 3 | 7 | Campo norte |
| 7 | `mortos_campo_norte_sul` | (106, 66) | `morto-das-granjas` | 3 | 3 | 7 | Campo norte, metade de baixo |
| 8 | `mortos_campo_leste` | (140, 78) | `morto-das-granjas` | 3 | 3 | 7 | Campo leste |
| 9 | `mortos_cemiterio_oeste` | (135, 17) | `morto-das-granjas` | 2 | 1 | 8 | Cemitério; raio 1 para o vagar não tocar as lápides |
| 10 | `mortos_cemiterio_leste` | (145, 17) | `morto-das-granjas` | 2 | 1 | 8 | Cemitério, lado leste |
| 11 | `saqueadores_estrada_sul` | (100, 140) | `saqueador` | 2 | 2 | 6 | Junto à estrada sul, fora da área da chegada do Vau |
| 12 | `saqueadores_casa_sul` | (90, 116) | `saqueador` | 3 | 2 | 6 | Entre a casa 3 e o celeiro 3 |
| 13 | `saqueadores_granja_norte` | (58, 60) | `saqueador` | 3 | 2 | 7 | Na frente da casa 1 |
| 14 | `saqueadores_casa_leste` | (126, 55) | `saqueador` | 2 | 2 | 7 | Na frente da porta da casa 2 |
| 15 | `saqueadores_celeiro_leste` | (139, 116) | `saqueador` | 3 | 2 | 7 | Atrás do celeiro 2 |
| 16 | `arqueiro_casa_norte` | (58, 43) | `saqueador-arqueiro` | 1 | 0 | 7 | Saqueando a casa 1 |
| 17 | `arqueiro_casa_leste` | (138, 55) | `saqueador-arqueiro` | 1 | 0 | 7 | Saqueando a casa 2 |
| 18 | `arqueiro_casa_sul` | (90, 105) | `saqueador-arqueiro` | 1 | 0 | 6 | Saqueando a casa 3 |
| 19 | `arqueiros_celeiro_leste` | (139, 103) | `saqueador-arqueiro` | 2 | 1 | 7 | Saqueando o celeiro 2 |

São 16 pontos e 37 monstros (19 Mortos, 13 Saqueadores e 5 arqueiros), um pouco mais que os 32 das Colinas, compensando a lentidão dos Mortos. Os níveis sobem do sul (6, perto do Vau) para o norte e o leste (7), e o cemitério fica no 8, no caminho para a Orla. Os saqueadores e os arqueiros ficam no 6 e no 7, o máximo deles nos dados; só os Mortos chegam ao 8. Os arqueiros de raio 0 têm vagar de 3 tiles, que cabe no interior de 11×9 das casas. Todo raio de vagar é livre, dentro da grade, fora das saídas e fora da área de interesse das três chegadas: nenhum tile de vagar fica nas colunas 16 a 63 com fileiras 128 a 159 (chegada do Vau), nas colunas 0 a 31 com fileiras 64 a 111 (chegada das Colinas) nem nas colunas 16 a 63 com fileiras 0 a 31 (chegada da Orla). A zona não tem ponto de entrada, renascimento, NPC, local nem coleta. (Atualização da tarefa 8.5: as Granjas ganharam o ponto `local` da casa da Granja do Norte e pontos `coleta` da caixa de cartas e das espigas; ver `docs/design/2026-12-02-valores-provisorios-missoes-secundarias.md`.)

Atualização da tarefa 8.4c (issue #81): para a missão principal `os-mortos-das-granjas`, o cemitério ganhou o `local_cemiterio` (id 26), `local` `cemiterio-das-granjas` em (140, 20) com raio 3, no interior, entre os dois grupos de mortos, ao norte do portão e fora das lápides; o `nextobjectid` subiu de 26 para 27. Ver `docs/design/2026-12-02-valores-provisorios-missoes-ato-3.md`.

## Onde é conferido

- `tests/Valdren.Tests/GranjasQueimadasZoneTests.cs`: só grama, terra, pedra e madeira; paredes das três casas com a porta, interior livre e alcançável, e fechado sem a porta; celeiro 2 com porta e parede caída (alcançável com qualquer uma, fechado sem as duas); celeiros 1 e 3 bloqueados por inteiro; muro e lápides do cemitério, alcançável pelo portão ou pela brecha; cercas dos campos norte e sul com as quatro aberturas (qualquer uma basta; sem as quatro, o centro fica fechado); trechos de cerca do campo leste; chão de terra nos campos queimados; as três saídas da tabela, alcançáveis das chegadas do Vau e das Colinas; chegadas nos dois sentidos com o Vau e as Colinas; os 16 pontos de monstro, a regra de cada monstro e o raio de vagar livre e fora das áreas de interesse das chegadas.
- `tests/Valdren.Tests/TharnDraftZonesTests.cs`: grade 160×160, zona não segura, tileset provisório, saídas livres e chegadas Vau ↔ Granjas e Colinas ↔ Granjas (a conferência da chegada na frente da saída de volta passou a aceitar as quatro bordas).
- `tests/Valdren.Tests/VauDoTharnZoneTests.cs` e `tests/Valdren.Tests/ColinasDoVigiaZoneTests.cs`: a saída para as Granjas passou a ativa.
- `tests/Valdren.Tests/OrlaDaMataZoneTests.cs`: desde a tarefa 8.1d, a saída das Granjas para a Orla é ativa e a chegada (40, 4) nas Granjas, vinda da Orla, é conferida.
- `tests/Valdren.Tests/WorldLoaderTests.cs`: as zonas de `data/zones/` sobem, só a Vila tem entrada, e as saídas das Granjas ficam todas ativas.
- `tests/Valdren.Tests/ZoneMinimapTests.cs` e `tests/Valdren.Tests/ZoneDisplayNamesTests.cs`: o minimapa das Granjas, com a saída oeste reconhecida como saída de borda, e o nome "Granjas Queimadas".
- `tests/Valdren.Tests/ZoneContentTests.cs`: integridade de todas as zonas de `data/zones/`.

## Fica para depois

- Arte final das granjas, dos celeiros e do cemitério, e um tile de terra queimada (a arte continua de cor sólida).
