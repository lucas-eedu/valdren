# Valores provisórios do gerador de terreno (zonas v2, parte 1)

Data: 2026-12-03

Status: **proposta provisória, a revisar pelo Lucas.** Valores da issue #144 (gerador de zonas v2, parte 1: terreno base). Nenhum é número de balanceamento nem texto de jogo. Ficam em `data/geracao/terreno.json` (com `"provisorio": true`); a configuração de cada zona pode trocar as manchas, a largura dos rios e a das travessias. O funcionamento do gerador está em `docs/tecnico/2026-12-03-gerador-de-zonas.md`.

## Valores

| Valor | Proposta | Campo em `terreno.json` | Motivo |
| --- | --- | --- | --- |
| Tamanho padrão da zona | 96×96 | `larguraPadrao`, `alturaPadrao` | **Decidido** na #137; a configuração pode pedir outro tamanho só para testes |
| Escala do ruído da grama base (`gramaBase`) | 8 tiles, os três tiles em terços iguais | `escalaGramaBase` | Manchas visíveis sem virar xadrez |
| Manchas de `terra` | escala 10, cerca de 6% | `manchas` | Terra pisada solta; os caminhos de verdade são da #145 |
| Manchas de `cascalho_escuro` (pedra) | escala 9, cerca de 5% | `manchas` | Pedregulho esparso; zonas como as Colinas podem aumentar na configuração |
| Manchas de `grama_florida` | escala 12, cerca de 10% | `manchas` | Quebra a grama sem dominar |
| Prioridade no `chao_2` | `areia` > platô > `terra` > `cascalho_escuro` > `grama_florida` | ordem de `manchas` | A margem da água e o relevo mandam; as manchas preenchem o resto |
| Largura mínima de qualquer terreno | 2 tiles | (regra fixa) | Regra do tileset (`docs/arte/tileset-terreno.md`) |
| Separação entre terrenos diferentes no `chao_2` | 1 tile | (regra fixa) | Cada bloco fecha o próprio contorno sobre a grama |
| Rio: largura padrão | 4 a 8 tiles | `rio` | "Rio largo" do Vau cabe em 96×96 sem tomar a zona |
| Variação da largura ao longo do rio | ruído com escala 16 tiles | `escalaLarguraRio` | A largura muda devagar, sem "pulsar" |
| Riacho: largura | 2 a 3 tiles | `riacho` | O mínimo que o bloco desenha |
| Irregularidade da margem (rios e platôs) | até 2 tiles (± 1), em manchas de 6 tiles; nos riachos, no máximo um quarto da largura mínima | `irregularidadeMargem`, `escalaIrregularidade` | Margem viva sem criar ilhas de 1 tile (a limpeza tira o resto) e sem cortar o riacho |
| Lago: irregularidade do raio | 25% do raio | `lagoIrregularidade` | Forma orgânica |
| Margem de areia | anel de 2 tiles, em cerca de metade da margem, em trechos de 6 tiles | `margemAreia` | "Margem de rio e vau" do bloco `areia` |
| Travessia (vau) | 4 tiles de largura, `areia` | `larguraTravessia` | Passagem confortável para grupo |
| Platô: bloco do topo | `cascalho_escuro` | `blocoPlato` | "Pedregulho de colina" no catálogo. **Arte provisória**: o atlas não tem bloco de penhasco catalogado; trocar por arte de penhasco é só editar `terreno.json` (e catalogar os tiles, tarefa de arte fora da esteira) |
| Platô: borda bloqueada | anel de 1 tile | (regra fixa) | Penhasco mínimo, sem tomar o topo |
| Tile da camada `colisao` | id local 121 (miolo do `buraco`), GID 122 | `tileColisao` | Só precisa ser diferente de zero; um tile escuro deixa a borda visível ao abrir a camada no Tiled |
| Rampa: bloco e largura | `terra`, 3 tiles; de 1 tile fora a 2 tiles dentro da borda | `blocoRampa`, `larguraRampa` | Rampa visível e larga o bastante para passar em grupo |
| Rampas por platô sem lista | 2, em lados opostos, posição pela semente (até um quarto do platô para cada lado do meio) | (regra fixa) | Mais de um caminho, como pede o documento da região |
| Raio de proteção dos pontos | 3 tiles | `raioProtecaoPontos` | Cobre o `raio` de vagar típico dos pontos de monstro (até 3) |
| Margem de proteção das saídas | 3 tiles em volta do retângulo | `margemProtecaoSaidas` | Chegada e saída sem água nem penhasco colados |
| Largura da passagem aberta pelo alcance | 3 tiles | `larguraPassagem` | Maior que a largura mínima do bloco |
| Semente | inteiro na configuração de cada zona | (`semente` da zona) | "Semente fixa por zona" da issue |

Nomes técnicos novos (propostas, trocáveis depois): projeto `tools/Valdren.ZoneGen`, pasta `data/geracao/`, propriedades de mapa `ajustada_a_mao`, `gerador` e `semente`.

## O que fica de fora

- Caminhos, vegetação e carimbos (issue #145; valores em `docs/design/2026-12-03-valores-provisorios-gerador-de-caminhos-e-vegetacao.md`).
- Iluminação: o gerador não grava `luz_ambiente` nem pontos `luz` (aplicar luz é das issues de zona refeita).
- Arte de penhasco para a borda dos platôs.
- Refazer as zonas do jogo com o gerador (issues #146 a #151).
