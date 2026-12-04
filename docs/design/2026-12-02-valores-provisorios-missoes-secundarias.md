# Valores provisórios das missões secundárias e repetíveis dos Campos de Tharn

Data: 2026-12-02

> **Substituído em parte pela #222 (cadeia única).** O jogo passou a ter só a linha principal. Sete destas missões viraram etapas da cadeia (`erva-para-o-templo`, `juncos-do-vau`, `ferro-roubado`, `a-insignia-do-vigia`, `espigas-das-granjas`, `a-casa-da-granja-norte` e `pedra-que-anda`), com experiência, nível mínimo e textos revistos; as outras saíram dos dados, com os itens `pele-de-lobo` e `pagina-do-culto`. O que vale agora está em `docs/design/2026-12-03-valores-provisorios-cadeia-principal.md`.

Status: **proposta provisória, a revisar pelo Lucas**. Entraram com a tarefa 8.5 (issue #82). Tudo aqui é dado: `data/quests.json`, `data/items.json` e `data/dialogs.json` (os três com `"provisorio": true`) e os pontos `local` e `coleta` gravados por `tools/gerar-zonas-rascunho.cs` nas zonas. Trocar um texto ou número é editar o arquivo de `data/`; trocar um ponto é mudar o script e rodá-lo de novo (`dotnet run tools/gerar-zonas-rascunho.cs -- <raiz do repositório>`). Coordenadas em tiles, (coluna, fileira).

> **Colinas refeitas (issue #149, 2026-12-03).** As Colinas do Vigia passaram a sair do gerador v2, em 96×96. A posição da `coleta` `insignia-do-vigia` mudou (continua ao pé da rampa sul do platô da torre) e fica em `data/geracao/zonas/colinas-do-vigia.json`, resumida em `2026-12-03-valores-provisorios-colinas-do-vigia-v2.md`; o id e o reaparecimento são os mesmos. As coordenadas das Colinas citadas abaixo são as do rascunho anterior.

## O que é decidido e não muda aqui

- Quantidade e tipo das missões opcionais da região 1–10: **12 secundárias**, duas por zona, com histórias pequenas dos moradores, e **5 repetíveis** do quadro de avisos, de caça e coleta, uma por faixa (1–3, 3–5, 5–7, 6–8 e 8–10) (`docs/design/2026-12-01-regiao-campos-de-tharn.md`, seção 5).
- Os NPCs: o Velho Tobias, o Irmão Doran e a Olna dão as secundárias; o quadro de avisos dá as repetíveis. Nenhum NPC novo.
- As zonas e as faixas: Vila de Tharn (segura), Pastos do Moinho (1–3), Vau do Tharn (3–5), Colinas do Vigia (5–7), Granjas Queimadas (6–8) e Orla da Mata (8–10).
- Os monstros de cada zona e os cinco tipos de objetivo (aqui só `falar`, `derrotar`, `coletar` e `ir_ate`).
- O fio da história e o tom sério do mundo.

Nada abaixo contradiz isso.

## Regras de número usadas (provisórias)

| Valor | Escolha | Motivo |
| --- | --- | --- |
| Experiência das secundárias | cerca de 20 % do `experienceToNext` do nível mínimo, arredondado; mínimo 40 | Somadas dão 4 430, cerca de um terço dos ~13 125 que a região reserva às 29 missões (`2026-12-02-valores-provisorios-progressao.md`); as 12 principais ficam com a maior parte ("a história primeiro"). |
| Experiência das repetíveis novas | cerca de 15 % do `experienceToNext` do nível mínimo | Abaixo da secundária da mesma faixa: a repetível é para quem quer subir um pouco mais. `javalis-nas-cercas` fica em 90 (sem mudança). |
| Itens de recompensa | nenhum | Não há consumível nos dados; na 8.5 o item `missao` era recusado como recompensa (regra da 6.3, que caiu na #131; estas recompensas ficam como estão até a revisão); equipamento fica para as principais. |
| Quantidade de `derrotar` | 6 a 8 | Na linha dos 5 coelhos e 6 javalis que já existiam. |
| Chance das quedas | 40 % (páginas do culto) e 50 % (o resto) | Cerca de 2 abates por item. |
| Reaparecimento das coletas | 45 s (erva) e 30 s (o resto) | Curto, para a coleta não travar quem chega depois. |
| Pilha dos itens de coleta | `stackable: true`, `maxStack: 20` quando a missão pede mais de 1; `false` e 1 quando pede 1 | Como a `pedra-com-marca` e a `carta-do-comprador`. |

**Leitura de "itens de missão"** (pendente de confirmação do Lucas): a issue fala em "recompensas de experiência e itens de missão". A leitura adotada é que a recompensa é só experiência e os itens de missão são o que se coleta para cumprir a missão, porque o carregador recusa item do tipo `missao` como recompensa e a issue proíbe equipamento.

## As 12 secundárias

Todas com quem dá igual a quem recebe, sem pré-requisito de missão (`requiredQuests`) e com recompensa só de experiência.

| # | id | Nome | Zona | Quem dá | Nível mín. | Objetivo | Exp. |
| --- | --- | --- | --- | --- | --- | --- | --- |
| 1 | `a-dobradica-de-tobias` | A Dobradiça da Casa | Vila de Tharn | Velho Tobias | 1 | falar com a Olna | 40 |
| 2 | `os-nomes-do-altar` | Os Nomes do Altar | Vila de Tharn | Irmão Doran | 1 | falar com o Velho Tobias | 40 |
| 3 | `erva-para-o-templo` | Erva para o Templo | Pastos do Moinho | Irmão Doran | 2 | coletar 4 `erva-de-cicatriz` (pontos de coleta) | 80 |
| 4 | `o-moinho-do-pai` | O Moinho do Pai | Pastos do Moinho | Velho Tobias | 3 | ir até `moinho-abandonado` | 150 |
| 5 | `a-ponte-do-tharn` | A Ponte do Tharn | Vau do Tharn | Velho Tobias | 3 | ir até `ponte-do-tharn` | 150 |
| 6 | `ferro-roubado` | Ferro Roubado | Vau do Tharn | Olna | 4 | coletar 5 `ferro-saqueado` (cai de `saqueador` e `saqueador-arqueiro`, 50 %) | 240 |
| 7 | `mordidas-de-lobo` | Mordidas de Lobo | Colinas do Vigia | Irmão Doran | 5 | derrotar 6 `lobo-das-colinas` | 350 |
| 8 | `a-insignia-do-vigia` | A Insígnia do Vigia | Colinas do Vigia | Velho Tobias | 6 | coletar 1 `insignia-do-vigia` (ponto de coleta) | 480 |
| 9 | `descanso-aos-mortos` | Descanso aos Mortos | Granjas Queimadas | Irmão Doran | 6 | derrotar 8 `morto-das-granjas` | 480 |
| 10 | `a-casa-da-granja-norte` | A Casa da Granja do Norte | Granjas Queimadas | Velho Tobias | 7 | ir até `casa-da-granja-norte`; coletar 1 `caixa-de-cartas` (ponto de coleta) | 630 |
| 11 | `paginas-do-culto` | Páginas do Culto | Orla da Mata | Irmão Doran | 8 | coletar 3 `pagina-do-culto` (cai de `acolito-do-culto`, 40 %) | 800 |
| 12 | `pedra-que-anda` | Pedra que Anda | Orla da Mata | Olna | 9 | coletar 2 `nucleo-de-guardiao` (cai de `guardiao-de-pedra`, 50 %) | 990 |

Quem dá: Velho Tobias 5, Irmão Doran 5 e Olna 2. Os quatro tipos de objetivo aparecem: `falar` (1, 2), `derrotar` (7, 9), `coletar` (3, 6, 8, 10, 11, 12) e `ir_ate` (4, 5, 10).

As histórias de família do Tobias seguem a decisão da #133 (ele nasceu depois da Noite das Cinzas) e foram ajustadas na #161: o pai foi o último moleiro de Tharn, já depois da queda, e o moinho parou quando ele morreu; quem viveu a queda foram os antepassados (um no vigia da torre das colinas, uma na granja do norte), sem nome; a ponte do Tharn e a dobradiça de antes da queda são memória da família; o Irmão Doran diz que Tobias sabe os nomes do altar pela família. São texto provisório: não mudam o fio da história decidido, e o Lucas pode trocá-las editando só `data/quests.json`. Os textos de oferta, andamento e conclusão estão em `data/quests.json`.

## As 5 repetíveis (quadro de avisos)

Dadas e recebidas pelo `quadro-de-avisos-tharn`, sem pré-requisito, recompensa só de experiência, regra de repetição da 6.5 (sem limite diário).

| Faixa | id | Nome | Zona | Nível mín. | Objetivo | Exp. |
| --- | --- | --- | --- | --- | --- | --- |
| 1–3 | `javalis-nas-cercas` (já existia, sem mudança) | Javalis nas Cercas | Pastos do Moinho | 2 | derrotar 6 `javali-do-campo` | 90 |
| 3–5 | `juncos-do-vau` | Juncos do Vau | Vau do Tharn | 3 | coletar 5 `junco-do-vau` (pontos de coleta) | 110 |
| 5–7 | `peles-para-o-inverno` | Peles para o Inverno | Colinas do Vigia | 5 | coletar 5 `pele-de-lobo` (cai de `lobo-das-colinas`, 50 %) | 260 |
| 6–8 | `espigas-das-granjas` | Espigas das Granjas | Granjas Queimadas | 6 | coletar 6 `espiga-das-granjas` (pontos de coleta) | 360 |
| 8–10 | `acolitos-na-trilha` | Acólitos na Trilha | Orla da Mata | 8 | derrotar 6 `acolito-do-culto` | 600 |

## Itens novos (`data/items.json`, tipo `missao`)

Cada um é coletado por uma só missão. `pedra-com-marca` e `carta-do-comprador` ficam reservados às principais (8.4).

| id | Nome | Empilha | Máx. | Missão |
| --- | --- | --- | --- | --- |
| `erva-de-cicatriz` | Erva-de-cicatriz | sim | 20 | Erva para o Templo |
| `ferro-saqueado` | Ferro Saqueado | sim | 20 | Ferro Roubado |
| `insignia-do-vigia` | Insígnia do Vigia | não | 1 | A Insígnia do Vigia |
| `caixa-de-cartas` | Caixa de Cartas | não | 1 | A Casa da Granja do Norte |
| `pagina-do-culto` | Página do Culto | sim | 20 | Páginas do Culto |
| `nucleo-de-guardiao` | Núcleo de Guardião | sim | 20 | Pedra que Anda |
| `junco-do-vau` | Feixe de Junco | sim | 20 | Juncos do Vau |
| `pele-de-lobo` | Pele de Lobo | sim | 20 | Peles para o Inverno |
| `espiga-das-granjas` | Espiga das Granjas | sim | 20 | Espigas das Granjas |

## Pontos novos nas zonas

Todos em tile livre, fora de saída e alcançáveis da chegada da zona (conferido pelos testes). Coordenadas finais iguais às do plano.

| Zona | Tipo | id | Tile | Raio / reaparecimento | Onde |
| --- | --- | --- | --- | --- | --- |
| Pastos do Moinho | coleta | `erva-de-cicatriz` | (90, 50), (115, 50), (90, 75), (115, 75) | 45 s | em volta do cercado do moinho, por fora |
| Pastos do Moinho | local | `moinho-abandonado` | (102, 68) | raio 3 | dentro do cercado, ao sul do moinho |
| Vau do Tharn | local | `ponte-do-tharn` | (80, 86) | raio 2 | tabuleiro sul da ponte quebrada |
| Vau do Tharn | coleta | `junco-do-vau` | (34, 72), (45, 76), (34, 84), (45, 88) | 30 s | no vau raso |
| Colinas do Vigia | coleta | `insignia-do-vigia` | (40, 100) | 30 s | na trilha, ao pé da rampa sul da elevação, fora da torre |
| Granjas Queimadas | local | `casa-da-granja-norte` | (58, 45) | raio 3 | interior da casa 1 (Granja do Norte) |
| Granjas Queimadas | coleta | `caixa-de-cartas` | (54, 40) | 30 s | canto noroeste do interior da casa 1 |
| Granjas Queimadas | coleta | `espiga-das-granjas` | (66, 90), (78, 92), (66, 120), (78, 122) | 30 s | campo sul queimado |

> **Nota (2026-12-03, issue #147):** as posições dos Pastos na tabela acima são do rascunho de 160×160. Os Pastos agora saem do gerador v2 (96×96), com o carimbo `moinho-abandonado` e sem cercado; as ervas e o local do moinho mudaram de lugar (mesmos ids, raio e reaparecimento). Ver `docs/design/2026-12-03-valores-provisorios-pastos-do-moinho-v2.md`.

> **Nota (2026-12-03, issue #150):** as posições das Granjas Queimadas na tabela acima são do rascunho de 160×160. As Granjas agora saem do gerador v2 (96×96): o local `casa-da-granja-norte` fica logo ao sul da casa queimada da Granja do Norte, a caixa de cartas dentro das paredes dela, e as espigas em volta de uma lavoura com espantalho na metade sul (mesmos ids, raio e reaparecimento). Ver `docs/design/2026-12-03-valores-provisorios-granjas-queimadas-v2.md`.

A Vila de Tharn e a Orla da Mata não ganham ponto: as missões delas são de `falar`, abate e quedas.

> **Nota (2026-12-03, issue #151):** a Orla da Mata passou ao gerador v2 (96×96). As posições do santuário, dos acólitos, dos guardiões e do Arauto mudaram; os ids, as quantidades, os raios e os níveis são os mesmos, e a Orla continua sem ponto `coleta`. Posições novas em `docs/design/2026-12-03-valores-provisorios-orla-da-mata-v2.md`.

## Diálogos

As escolhas de aceitar e entregar ficam nos nós iniciais de quem dá (`tobias-inicio`, `doran-inicio`, `olna-inicio` e `quadro-tharn-avisos`), na ordem das missões, logo antes da saída ("Até logo." ou "Afastar-se."). Nenhum nó novo; os textos que já existiam não mudam. A visibilidade é a de sempre: aceitar aparece quando a missão cabe, entregar quando está completa.

## Pendências para o Lucas

- Confirmar a leitura de "itens de missão" como objetivo, e não como recompensa.
- Se as repetíveis devem ter limite diário (fora do escopo; vale a regra atual da 6.5).
- A ligação com as principais (8.4) e com os chefes (8.7) fica para essas tarefas, sem pré-requisito aqui.
