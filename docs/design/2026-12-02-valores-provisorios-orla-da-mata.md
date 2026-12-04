# Valores provisórios da Orla da Mata

Data: 2026-12-02

> **Nota (2026-12-03, issue #151):** o traçado deste documento (160×160, tileset de cor sólida) foi substituído pelo da Orla gerada pelo gerador v2, em 96×96, descrito em `docs/design/2026-12-03-valores-provisorios-orla-da-mata-v2.md`. Os ids, as quantidades, os raios e os níveis dos pontos continuam valendo; posições, trilhas, clareiras, santuário e chegadas daqui não valem mais.

Status: **proposta provisória, a revisar pelo Lucas**. Entraram com a tarefa 8.1d (issue #75). Tudo aqui é disposição de mapa (posições, tamanhos e quantidades) e arte de cor sólida, gravada por `tools/gerar-zonas-rascunho.cs` em `data/zones/orla-da-mata.tmj` e em `data/tilesets/provisorio.png` e `provisorio.tsj`. O mapa e o tileset levam a propriedade `provisorio`; trocar qualquer valor é mudar o script e rodá-lo de novo (`dotnet run tools/gerar-zonas-rascunho.cs -- <raiz do repositório>`). Retângulos em tiles, inclusivos, (coluna, fileira).

## O que é decidido e não muda aqui

- Zona 5 dos Campos de Tharn, "Orla da Mata", níveis 8 a 10: "começo do Bosque de Ysmer, mata fechando, um santuário escondido", com "culto, chefe da região, saída para o Bosque de Ysmer" (`docs/design/2026-12-01-regiao-campos-de-tharn.md`).
- Monstros da Orla: Acólito do culto (níveis 7 a 10, mágico, enfraquece o alvo), Guardião de pedra (níveis 8 a 10, "lento e forte; guarda o santuário") e o Arauto Cinzento (chefe da região, nível 10, no santuário, feito para grupo de 2 a 4, reaparece no mundo aberto), todos já em `data/monsters.json`.
- Zonas de 160×160 tiles de 32 px, com mais de um caminho sempre que possível. A Orla **não** é zona segura.
- Formato de zona do plano técnico (`docs/tecnico/formato-de-zona.md`): Tiled `.tmj` com as camadas `chao`, `decoracao`, `colisao`, `saidas` e `pontos`.
- Nome de exibição "Orla da Mata".

Nada abaixo contradiz isso.

## Traçado e arte

| Item | Valor | Motivo |
| --- | --- | --- |
| Tile novo `arvore` | GID 7, cor sólida RGB (0x2A, 0x4A, 0x2A), verde-escuro; o tileset passa a 7 tiles (PNG 224×32) | A mata pede árvores como obstáculo. Entra no fim, como o `agua-rasa` do Vau, para os GIDs 1 a 6 das outras zonas não mudarem. A Orla desenha só grama (1), terra (2), parede (4, pedra cinza) e árvore (7). |
| Mata | árvore em toda a faixa das fileiras 0 a 117; tufos de 2×2 nas fileiras 122 a 139 (tiles com `x % 6 < 2` e `y % 6 < 2`) e nas fileiras 140 a 159 (tiles com `x % 10 < 2` e `y % 10 < 2`) | "Mata fechando" de sul para norte: aberta perto das saídas do sul e fechada do meio para o norte, só com trilhas e clareiras. Os tufos ficam a 4 tiles ou mais um do outro, então dá para passar entre eles. |
| Trilhas de terra | T1: colunas 38 a 41, fileiras 58 a 159; T2: colunas 118 a 121, fileiras 58 a 159; T3: fileiras 118 a 121, colunas 38 a 121; T4: fileiras 58 a 61, colunas 38 a 121; T5: colunas 78 a 81, fileiras 0 a 61 | Ligam as duas saídas do sul entre si e à saída norte por dois caminhos (oeste e leste). |
| Praças das saídas | (32, 148)–(47, 159), (112, 148)–(127, 159) e (72, 0)–(87, 9), de grama e sem árvores | Chegadas e saídas livres e longe dos tufos. |
| Clareiras dos acólitos | 13×13, de grama: C1 (34, 94)–(46, 106); C2 (114, 94)–(126, 106); C3 (54, 54)–(66, 66); C4 (94, 54)–(106, 66); C5 (74, 36)–(86, 48); C6 (74, 118)–(86, 130) | Cada uma centrada num ponto de acólito e tocando uma trilha; o vagar do acólito (raio 1 + 3) cabe livre dentro dela. |
| Santuário | clareira de grama de (54, 70) a (106, 110); muro de pedra no contorno de (62, 78) a (98, 102); entrada única nas colunas 79 a 81 da fileira 78 (lado norte); interior de terra de (63, 79) a (97, 101), 35×23 tiles, todo livre; anel de 8 tiles de clareira em volta do muro | Escondido no meio da mata e cercado de pedra. A entrada fica de costas para o corredor, então é preciso contornar o santuário passando pelos guardiões. O interior é amplo para um grupo de 2 a 4 contra o Arauto. |
| Corredor escondido | fileiras 88 a 90, colunas 42 a 53, de grama | Único acesso à clareira do santuário, uma brecha de 3 tiles na mata a partir da T1, sem terra no chão para não ser óbvia. |

## Saídas e chegadas

Geometria da tabela de passagens da issue; cada passagem tem 8×2 tiles, colada na borda.

| Saída | Retângulo (tiles) | Destino | Chegada | Situação |
| --- | --- | --- | --- | --- |
| `saida_colinas` | (36, 158), 8×2 | `colinas-do-vigia` | (87, 4) desde a #149 (antes (120, 4)) | ativa |
| `saida_granjas` | (116, 158), 8×2 | `granjas-queimadas` | (40, 4) | ativa |
| `saida_bosque` | (76, 0), 8×2 | `bosque-de-ysmer` | (80, 155), provisória | `reservada` |
| Colinas `saida_orla` | (116, 0), 8×2 (inalterada); (84, 0), 8×2 desde a #149 | `orla-da-mata` | (40, 155) | passa a ativa |
| Granjas `saida_orla` | (36, 0), 8×2 (inalterada) | `orla-da-mata` | (120, 155) | passa a ativa |

Desde a #149 as Colinas vêm do gerador v2, em 96×96 (`2026-12-03-valores-provisorios-colinas-do-vigia-v2.md`): a saída delas para a Orla fica em (84, 0), 8×2, e continua chegando em (40, 155); a saída da Orla para as Colinas chega em (87, 4).

As chegadas na Orla, pela mesma tabela: vindo das Colinas, (40, 155); vindo das Granjas, (120, 155); vindo do Bosque, no futuro, (80, 4). As três são livres, ficam fora das saídas e a pelo menos 2 tiles delas. A chegada no Bosque, (80, 155), segue a convenção da tabela (meio da passagem, 4 tiles para dentro), supondo a passagem sul do Bosque em x = 80; ajusta-se quando o Bosque for feito.

## Pontos de monstro

Níveis da zona 8 a 10, dentro da faixa de cada monstro; raio de vagar = `raio` + 3.

| Id de objeto | Nome | Tile | `id` | `quantidade` | `raio` | `nivel` | Motivo |
| --- | --- | --- | --- | --- | --- | --- | --- |
| 4 | `acolitos_trilha_oeste` | (40, 100) | `acolito-do-culto` | 2 | 1 | 8 | Na T1, na clareira C1 |
| 5 | `acolitos_trilha_leste` | (120, 100) | `acolito-do-culto` | 2 | 1 | 8 | Na T2, na clareira C2 |
| 6 | `acolitos_travessa_sul` | (80, 124) | `acolito-do-culto` | 2 | 1 | 8 | Na T3, na clareira C6, fora da área das chegadas do sul |
| 7 | `acolitos_travessa_oeste` | (60, 60) | `acolito-do-culto` | 2 | 1 | 9 | Na T4, na clareira C3 |
| 8 | `acolitos_travessa_leste` | (100, 60) | `acolito-do-culto` | 2 | 1 | 9 | Na T4, na clareira C4 |
| 9 | `acolitos_trilha_norte` | (80, 42) | `acolito-do-culto` | 2 | 1 | 10 | Na T5, na clareira C5, a caminho do Bosque e fora da área da chegada futura (80, 4) |
| 10 | `guardiao_entrada_oeste` | (76, 73) | `guardiao-de-pedra` | 1 | 0 | 10 | Na frente da entrada |
| 11 | `guardiao_entrada_leste` | (84, 73) | `guardiao-de-pedra` | 1 | 0 | 10 | Na frente da entrada |
| 12 | `guardiao_anel_oeste` | (58, 84) | `guardiao-de-pedra` | 1 | 0 | 9 | Primeiro a ser visto ao sair do corredor |
| 13 | `guardiao_anel_leste` | (102, 90) | `guardiao-de-pedra` | 1 | 0 | 9 | Lado leste do anel |
| 14 | `guardiao_anel_sudoeste` | (70, 106) | `guardiao-de-pedra` | 1 | 0 | 8 | Lado sul do anel |
| 15 | `guardiao_anel_sudeste` | (90, 106) | `guardiao-de-pedra` | 1 | 0 | 8 | Lado sul do anel |
| 16 | `arauto_cinzento` | (80, 90) | `arauto-cinzento` | 1 | 0 | 10 | Centro do santuário (chefe da região) |

São 13 pontos e 19 monstros (12 Acólitos, 6 Guardiões e o Arauto), menos que nas zonas anteriores, porque os monstros daqui são mais fortes e o santuário é feito para grupo. Os níveis sobem do sul (8) para o norte (10); os guardiões da entrada e o Arauto ficam no 10. Os guardiões têm raio 0, e o vagar de 3 tiles cabe no anel de 8 tiles sem tocar o muro nem a mata. O Arauto é o único ponto dentro do interior do santuário. Todo raio de vagar é livre, dentro da grade, fora das saídas e fora da área de interesse das três chegadas: nenhum tile de vagar fica nas colunas 16 a 63 com fileiras 128 a 159 (chegada das Colinas), nas colunas 96 a 143 com fileiras 128 a 159 (chegada das Granjas) nem nas colunas 64 a 111 com fileiras 0 a 31 (chegada futura do Bosque). A zona não tem ponto de entrada, renascimento, NPC, local nem coleta.

Atualização da tarefa 8.4c (issue #81): para a missão principal `o-rastro-ate-a-mata`, a clareira do santuário ganhou o `local_santuario` (id 17), `local` `santuario-da-orla` em (56, 92) com raio 2, logo depois da boca do corredor escondido e fora do muro; só se chega a ele pelo corredor. O `nextobjectid` subiu de 17 para 18. A Orla continua sem ponto `coleta`. Ver `docs/design/2026-12-02-valores-provisorios-missoes-ato-3.md`.

## Onde é conferido

- `tests/Valdren.Tests/OrlaDaMataZoneTests.cs`: só grama, terra, pedra e árvore; o tileset com 7 tiles, o sétimo `arvore`, e os seis primeiros com os mesmos nomes e cores; a fração de árvores crescendo de sul para norte (fileiras 140–159 < 122–139 < 0–57); chão de terra livre nas cinco trilhas; dois caminhos até a saída norte (com a T1 ou a T2 fechada ela segue alcançável; com as duas, não); muro de pedra do santuário com a entrada única, interior livre e alcançável das duas chegadas do sul e fechado sem a entrada; corredor como único acesso à clareira do santuário; as três saídas da tabela, alcançáveis das chegadas do sul; chegadas nos dois sentidos com as Colinas e as Granjas; os 13 pontos de monstro, a regra de cada monstro e o raio de vagar livre e fora das áreas de interesse das chegadas.
- `tests/Valdren.Tests/TharnDraftZonesTests.cs`: grade 160×160, zona não segura, tileset provisório, GIDs desenhados no tileset, tiles bloqueados com desenho, saídas livres, chegadas Colinas ↔ Orla e Granjas ↔ Orla, e o PNG do tileset com 224×32.
- `tests/Valdren.Tests/ColinasDoVigiaZoneTests.cs` e `tests/Valdren.Tests/GranjasQueimadasZoneTests.cs`: a saída para a Orla passou a ativa.
- `tests/Valdren.Tests/VauDoTharnZoneTests.cs` e `tests/Valdren.Tests/TsjTilesetReaderTests.cs`: o tileset provisório com 7 tiles (224×32).
- `tests/Valdren.Tests/WorldLoaderTests.cs`: as seis zonas sobem, só a Vila tem entrada, e só a saída Orla → `bosque-de-ysmer` fica inativa, com uma única linha de log.
- `tests/Valdren.Tests/ZoneMinimapTests.cs` e `tests/Valdren.Tests/ZoneDisplayNamesTests.cs`: o minimapa da Orla e o nome "Orla da Mata".
- `tests/Valdren.Tests/ZoneContentTests.cs`: integridade de todas as zonas de `data/zones/`.

## Fica para depois

- O Bosque de Ysmer e a chegada real nele; até lá, a saída da Orla para ele fica reservada, com a chegada provisória (80, 155).
- O comportamento do Arauto Cinzento (tarefa 8.7).
- Arte final da mata e do santuário (a arte continua de cor sólida).
