# Padrão da Vila no gerador (#225)

Status: **proposta, decidida por delegação, a revisar pelo Lucas.** A direção (levar o acabamento da Vila feita à mão às zonas geradas) vem da #224 e do comentário "Missão: decisão" da #225; os valores e as escolhas pequenas são por delegação.

## Por quê

A Vila de Tharn feita à mão (#224, `docs/arte/2026-12-04-vila-de-tharn-feita-a-mao.md`) virou a referência de acabamento: transição em toda divisa, chão com detalhe, árvores em volta das áreas abertas e nada dentro da água. As zonas do gerador v2 ainda tinham divisas retas nos pisos dos carimbos e grama lisa demais. Esta issue leva o padrão ao gerador, para toda zona gerada sair com ele.

## O que foi levado da Vila e como

| Na Vila (`tools/arte/compor-vila-de-tharn.mjs`) | No gerador (`tools/Valdren.ZoneGen/Finishing.cs`) |
| --- | --- |
| Grama de borda (bloco `grama`) por cima da pedra e do deque, com o piso também na camada de baixo | Passada dos **pisos duros** nos carimbos: a grama vizinha (de 8) de um piso de espinha, lajota ou deque recebe o piso no `chao` e a peça do bloco `grama` no `chao_2`, com a mesma ordem de cantos, bordas e internos |
| Terra, terra escura, terra vermelha, areia e cascalho com as bordas do próprio bloco; faixa de 1 tile com a grama recortando por cima | Passada dos **pisos de material** nos carimbos (também a `mata_escura`): cada célula ganha a peça do papel pela regra de transição; a faixa de 1 tile fica no miolo e a grama vizinha recorta por cima. O material que o carimbo traz no `chao` (a mata do santuário da Orla) vai para o `chao_2`, por cima da grama, e ganha as bordas |
| Poça do cais com as bordas do bloco `agua_na_grama` | Passada da **água dos carimbos `sobreAgua`** (a ponte quebrada do Vau), com os papéis do `agua_na_grama`; o tabuleiro da ponte conta como água, e a faixa de água entre ele e a grama ganha a borda |
| Nada de árvore, flor ou pedra dentro da água | Objetos, manchas floridas e detalhes ficam fora da água e da faixa de 1 tile colada nela |
| Bosque em volta da paliçada | **Borda de clareira**: anel de 2 tiles em volta de cada clareira com árvores da lista da floresta |
| Barris em volta do mercado | **Composição**: até 2 objetos (por enquanto só tronco cortado; ver Pendências) a 2 ou 3 tiles das construções, nos lados oeste, leste e norte |
| Manchas de grama florida 3–6 × 3–5 | **Manchas floridas** isoladas, com o bloco `grama_florida` |
| Pedrinhas e tufos espalhados, mais tufos junto da pedra | **Detalhes de chão** na `decoracao`, com densidade e agrupamento por zona e densidade maior nas beiras do caminho e dos pisos de material |

O contorno irregular da pedra da Vila (a pedra avança ou recua um tile aqui e ali) não foi levado: só a Vila tem ruas de pedra hoje.

A Vila não foi regerada (`ajustada_a_mao = true`; o gerador recusa com código 3).

## Zonas regeradas

As sete zonas com gerador v2 foram regeradas com o acabamento: as cinco dos Campos (`pastos-do-moinho`, `vau-do-tharn`, `colinas-do-vigia`, `granjas-queimadas`, `orla-da-mata`) e os dois pontos de caça da #239 (`pedreira-velha`, `guarnicao-caida`). Os testes de cada zona (áreas de monstros livres, campo aberto, alcance das chegadas, portão do cemitério e os demais) passaram sem mudar nenhuma asserção nem nenhum valor do `acabamento`.

A composição está configurada para o `moinho-abandonado` nos Pastos, o `acampamento-brask` no Vau, as casas e celeiros queimados nas Granjas e a `torre-ruina` na Guarnição. Na primeira regeração, a composição pôs objetos no Vau e nas Granjas; desde a retirada dos barris, ela só usa troncos cortados. Onde a construção fica dentro de uma clareira (como o moinho dos Pastos), o anel cai na clareira e fica sem objetos. As Granjas não têm manchas floridas (terra queimada).

## Prévias

Zona inteira em escala 0,25 (768×768), por `node tools/arte/renderizar-zona.mjs <tmj> <png> 0 0 96 96 0.25`. As de antes saíram dos `.tmj` de `develop`, antes de regerar.

| Zona | Antes | Depois |
| --- | --- | --- |
| Pastos do Moinho | ![antes](imagens/2026-12-04-pastos-do-moinho-antes.png) | ![depois](imagens/2026-12-04-pastos-do-moinho-depois.png) |
| Vau do Tharn | ![antes](imagens/2026-12-04-vau-do-tharn-antes.png) | ![depois](imagens/2026-12-04-vau-do-tharn-depois.png) |
| Colinas do Vigia | ![antes](imagens/2026-12-04-colinas-do-vigia-antes.png) | ![depois](imagens/2026-12-04-colinas-do-vigia-depois.png) |
| Granjas Queimadas | ![antes](imagens/2026-12-04-granjas-queimadas-antes.png) | ![depois](imagens/2026-12-04-granjas-queimadas-depois.png) |
| Orla da Mata | ![antes](imagens/2026-12-04-orla-da-mata-antes.png) | ![depois](imagens/2026-12-04-orla-da-mata-depois.png) |
| Pedreira Velha | ![antes](imagens/2026-12-04-pedreira-velha-antes.png) | ![depois](imagens/2026-12-04-pedreira-velha-depois.png) |
| Guarnição Caída | ![antes](imagens/2026-12-04-guarnicao-caida-antes.png) | ![depois](imagens/2026-12-04-guarnicao-caida-depois.png) |

## Valores

Todos provisórios, em `data/geracao/terreno.json` (seção `acabamento`) e nas zonas que trocam o `acabamento`. Resumo e motivos: `docs/design/2026-12-04-valores-provisorios-acabamento-do-gerador.md`. Funcionamento: `docs/tecnico/2026-12-03-gerador-de-zonas.md`, seção "Acabamento (#225)".

## Licenças

Não entrou arte nova. Todos os tiles e objetos já estão em `data/tilesets/`, com créditos em `data/tilesets/CREDITS.csv`. A composição usa só objetos com `licencaConferida: true`.

## Pendências

- **Sombras.** O critério da issue "camada de detalhe e sombras" ficou atendido só na parte do detalhe. Nenhum catálogo tem peças de sombra; o atlas LPC só cita um `shadow.png` no `lpc-tile-atlas-ATTRIBUTION.txt`, sem ids de tile. Catalogar as peças de sombra é uma issue de `área:arte`, fora da esteira.
- **`lenha`, `sacos` e caixas.** Estão com `licencaConferida: false` no catálogo e ficaram fora da composição. Depois de conferir a licença (trabalho de arte), basta acrescentá-los a `acabamento.composicao.objetos`.
- **Recorte dos `barris`.** O recorte de 96×64 do catálogo (`lpc-construcoes.tsj`, ids 317 a 319) cortava o barril da direita, porque a pilha da terceira coluna é cortada pela borda da folha. Desde 2026-12-04 o recorte é de 64×64 (ids 317 e 318, dois barris inteiros), e a Vila perdeu as duas colunas cortadas do mercado. Para os barris voltarem às zonas geradas, basta devolvê-los a `acabamento.composicao.objetos` e regerar as zonas.
- **Contorno irregular de pedra.** Só a Vila tem pedra hoje; fica para quando uma zona gerada tiver ruas de pedra.
- **Conferência no cliente Godot**, pelo Lucas.
