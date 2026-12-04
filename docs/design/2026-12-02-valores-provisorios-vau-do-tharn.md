# Valores provisórios do Vau do Tharn

Data: 2026-12-02

> **Traçado substituído (2026-12-03, issue #148).** O Vau agora sai do gerador v2, em 96×96. O traçado abaixo (rio, travessias, acampamento, saídas, chegadas e posições, em 160×160) foi trocado pelo de `docs/design/2026-12-03-valores-provisorios-vau-do-tharn-v2.md`. Continuam valendo os ids, as quantidades, os raios e os níveis dos pontos.

Status: **proposta provisória, a revisar pelo Lucas**. Entraram com a tarefa 8.1a (issue #72). Tudo aqui é disposição de mapa (posições, tamanhos e quantidades) e arte de cor sólida, gravada por `tools/gerar-zonas-rascunho.cs` em `data/zones/vau-do-tharn.tmj` e no tileset `data/tilesets/provisorio.tsj`/`.png`. O mapa e o tileset levam a propriedade `provisorio`; trocar qualquer valor é mudar o script e rodá-lo de novo (`dotnet run tools/gerar-zonas-rascunho.cs -- <raiz do repositório>`). Retângulos em tiles, inclusivos, (coluna, fileira).

## O que é decidido e não muda aqui

- Zona 2 dos Campos de Tharn, "Vau do Tharn", níveis 3 a 5: "rio largo, uma ponte quebrada e um vau raso" e o "acampamento dos saqueadores, chefe da primeira parte" (`docs/design/2026-12-01-regiao-campos-de-tharn.md`).
- Monstros do Vau: javali do campo, saqueador (grupo de 2 ou 3) e saqueador arqueiro; chefe Brask, o Meio-Nome, nível 5.
- Zonas de 160×160 tiles de 32 px, com mais de um caminho sempre que possível. O Vau **não** é zona segura.
- Formato de zona do plano técnico (`docs/tecnico/formato-de-zona.md`): Tiled `.tmj` com as camadas `chao`, `decoracao`, `colisao`, `saidas` e `pontos`.
- Nome de exibição "Vau do Tharn".

Nada abaixo contradiz isso.

## Traçado e arte

| Item | Valor | Motivo |
| --- | --- | --- |
| Tile novo `agua-rasa` | GID 6, cor sólida RGB (0x7A, 0xB4, 0xD8); o tileset passa a ter 6 tiles (192×32), hoje 7 tiles, com `arvore` da 8.1d | O vau precisa se distinguir da água funda. Entra no fim para os GIDs 1 a 5 da Vila e dos Pastos não mudarem. |
| Rio | fileiras 70 a 89, colunas 0 a 159; água no chão e na colisão | "Rio largo" de oeste a leste: 20 tiles, perto do meio, com espaço para o acampamento ao norte e para a caça ao sul. |
| Vau raso | colunas 32 a 47 do rio, `agua-rasa`, livre | Perto da passagem para as Colinas (x = 40); 16 tiles para um grupo atravessar junto. |
| Ponte quebrada | tabuleiro de madeira nas colunas 78 a 81, fileiras 70 a 77 e 82 a 89 (livre); vão nas fileiras 78 a 81, água e bloqueado | Na linha da trilha que vem dos Pastos (x = 80): quem chega vê a ponte e precisa contornar. |
| Segunda travessia | tronco caído de madeira nas colunas 119 e 120 do rio, livre | A issue pede "o vau e outra"; um tronco caído é uma passagem estreita de terreno, sem uma segunda ponte nem um segundo vau. Fica perto da passagem para as Granjas (x = 120) e forma a volta vau → norte → tronco → sul. |
| Trilhas de terra (margem sul) | colunas 78 a 81 das fileiras 90 a 159; fileiras 92 e 93 das colunas 32 a 121 | Da passagem sul até a ponte, e a ligação entre o vau, a ponte e o tronco. |
| Trilhas de terra (margem norte) | colunas 38 a 41 e 118 a 121 das fileiras 0 a 69; fileiras 60 e 61 das colunas 38 a 121; colunas 78 a 81 das fileiras 57 a 69 | Vau → Colinas, tronco → Granjas, a ligação entre as duas e a do portão sul do acampamento até a ponte. |
| Acampamento dos saqueadores | chão de terra de (65, 29) a (95, 55); paliçada de madeira no contorno de (64, 28) a (96, 56); portão sul (78–81, 56) e portão oeste (64, 40–43); barracas (68, 44)–(70, 46) e (90, 44)–(92, 46) | Margem norte, entre as duas trilhas, de frente para a ponte quebrada; "uma ou duas entradas": duas, uma para quem vem da ponte e outra para quem vem do vau. |

## Saídas e chegadas

Geometria da tabela de passagens da issue; cada passagem do Vau tem 8×2 tiles, colada na borda.

| Saída | Retângulo (tiles) | Destino | Chegada | Situação |
| --- | --- | --- | --- | --- |
| `saida_sul` | (76, 158), 8×2 | `pastos-do-moinho` | (79, 4) | ativa |
| `saida_colinas` | (36, 0), 8×2 | `colinas-do-vigia` | (120, 155) | ativa (era `reservada`; deixou de ser com a tarefa 8.1b, issue #73) |
| `saida_granjas` | (116, 0), 8×2 | `granjas-queimadas` | (40, 155) | ativa (era `reservada`; deixou de ser com a tarefa 8.1c, issue #74) |
| Pastos `saida_norte` | (78, 0), 4×1 (inalterada) | `vau-do-tharn` | (80, 155) | passa a ativa |

A chegada nos Pastos (79, 4) segue a tarefa 1.6, como a Vila → Pastos usa (79, 155). As chegadas que as Colinas e as Granjas usam no Vau, pela mesma tabela, são (120, 4) e (40, 4).

## Pontos de monstro

Níveis da zona 3 a 5, dentro da faixa de cada monstro; raio de vagar = `raio` + 3.

| Id de objeto | Nome | Tile | `id` | `quantidade` | `raio` | `nivel` | Motivo |
| --- | --- | --- | --- | --- | --- | --- | --- |
| 4 | `javalis_vau_sul` | (40, 100) | `javali-do-campo` | 2 | 3 | 3 | Margem sul, perto do vau |
| 5 | `javalis_ponte_sul` | (90, 100) | `javali-do-campo` | 2 | 3 | 3 | Margem sul, perto da ponte, fora da trilha |
| 6 | `javalis_vau_norte` | (55, 62) | `javali-do-campo` | 2 | 3 | 4 | Margem norte, saindo do vau |
| 7 | `javalis_ponte_norte` | (100, 63) | `javali-do-campo` | 2 | 3 | 4 | Margem norte, perto da cabeceira da ponte |
| 8 | `saqueadores_portao` | (80, 64) | `saqueador` | 3 | 2 | 4 | Guarda do portão sul, entre a ponte e o acampamento |
| 9 | `arqueiro_portao` | (70, 64) | `saqueador-arqueiro` | 1 | 1 | 4 | Apoio de longe ao grupo do portão |
| 10 | `saqueadores_oeste` | (52, 40) | `saqueador` | 2 | 2 | 4 | Fora do acampamento, do lado do portão oeste |
| 11 | `saqueadores_leste` | (110, 40) | `saqueador` | 3 | 2 | 5 | Fora do acampamento, a leste |
| 12 | `saqueadores_norte` | (74, 18) | `saqueador` | 2 | 2 | 5 | Fora do acampamento, atrás dele |
| 13 | `arqueiros_norte` | (88, 20) | `saqueador-arqueiro` | 2 | 2 | 5 | Vigias atrás do acampamento |
| 14 | `arqueiros_dentro_oeste` | (70, 34) | `saqueador-arqueiro` | 2 | 2 | 5 | Dentro do acampamento, canto noroeste |
| 15 | `arqueiros_dentro_leste` | (90, 34) | `saqueador-arqueiro` | 2 | 2 | 5 | Dentro do acampamento, canto nordeste |
| 16 | `saqueadores_dentro` | (80, 50) | `saqueador` | 3 | 2 | 5 | Dentro do acampamento, entre o portão sul e o Brask |
| 17 | `brask` | (80, 42) | `brask-o-meio-nome` | 1 | 0 | 5 | Centro do acampamento (chefe decidido, nível 5) |

São 14 pontos e 29 monstros (8 javalis, 13 saqueadores, 7 arqueiros e o Brask), na mesma ordem de grandeza dos Pastos (29) para uma zona de até 60 jogadores. Os níveis sobem do sul (3) para o acampamento (5), acompanhando o caminho do jogador. Todo raio de vagar é livre, fora das saídas e fora da área de interesse das chegadas (80, 155), (40, 4) e (120, 4): nenhum ponto fica nas colunas 16 a 63 ou 96 a 143 com fileiras 0 a 31, nem nas colunas 64 a 111 com fileiras 128 a 159. A zona não tem ponto de entrada, renascimento, NPC, local nem coleta. (Atualização da tarefa 8.5: o Vau ganhou o ponto `local` da ponte e pontos `coleta` dos juncos; ver `docs/design/2026-12-02-valores-provisorios-missoes-secundarias.md`.) (Atualização da tarefa 8.4b: o Vau ganhou o ponto `local` `acampamento-do-vau` em (64, 60), raio 3, no canto sudoeste da paliçada, por fora dela, para a 1ª missão do ato 2; `nextobjectid` de 23 para 24; ver `docs/design/2026-12-02-valores-provisorios-missoes-ato-2.md`.)

## Onde é conferido

- `tests/Valdren.Tests/VauDoTharnZoneTests.cs`: rio de ponta a ponta, vau de água rasa, vão da ponte bloqueado, duas travessias (cada uma sozinha basta para chegar ao norte; sem as duas, não se chega), saídas da tabela, chegada dos Pastos, paliçada com exatamente duas aberturas cercando o Brask e os 14 pontos de monstro com raio livre e fora das áreas de interesse das chegadas.
- `tests/Valdren.Tests/TharnDraftZonesTests.cs`: grade 160×160, zona não segura, tileset provisório de 7 tiles (224×32), saídas livres e chegadas Pastos ↔ Vau.
- `tests/Valdren.Tests/WorldLoaderTests.cs`: as zonas sobem, as passagens Pastos ↔ Vau, Vau ↔ Colinas e, desde a tarefa 8.1c, Vau ↔ Granjas ficam ativas; nenhuma saída do Vau fica reservada.
- `tests/Valdren.Tests/ZoneContentTests.cs`: integridade de todas as zonas de `data/zones/`.

## Fica para depois

- Comportamento do Brask (tarefa 8.7).
- Arte final do rio, da ponte, do vau e do acampamento (a arte continua de cor sólida).
- Nada das zonas vizinhas: as Colinas do Vigia (tarefa 8.1b, `docs/design/2026-12-02-valores-provisorios-colinas-do-vigia.md`) e as Granjas Queimadas (tarefa 8.1c, `docs/design/2026-12-02-valores-provisorios-granjas-queimadas.md`) já existem.
