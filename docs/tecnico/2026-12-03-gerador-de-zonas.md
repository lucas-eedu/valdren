# Gerador de zonas v2, parte 1: terreno base

Data: 2026-12-03

Status: implementado na issue #144. O formato das zonas v2 (96×96 tiles, modo misto) é **decidido** na #137; as escolhas técnicas abaixo (projeto de console, nomes de propriedades, regra de limpeza) são **proposta** do especialista, trocáveis depois sem mudar o jogo. Os números são **provisórios** e estão resumidos em `docs/design/2026-12-03-valores-provisorios-gerador-de-terreno.md`.

O gerador monta o terreno base de uma zona com o tileset LPC (`data/tilesets/lpc-terreno.tsj`): grama com variações, manchas de terra, pedra e flores, água (rios, riachos e lagos) com margem irregular e areia, platôs com borda bloqueada e rampas, transições automáticas pelos blocos de `data/tilesets/lpc-terreno-blocos.json` e proteção das saídas e dos pontos, com teste de alcance. Caminhos, vegetação e carimbos são da #145. Esta parte **não refaz nenhuma zona do jogo**: os seis `.tmj` de `data/zones/` continuam saindo do `tools/gerar-zonas-rascunho.cs` até as #146 a #151.

## Uso

```
dotnet run --project tools/Valdren.ZoneGen -- <raiz do repositório> <id da zona> [--config <arquivo .json>] [--saida <arquivo .tmj>]
```

- Sem opções, lê `data/geracao/zonas/<id>.json` e grava `data/zones/<id>.tmj`.
- Os parâmetros gerais vêm de `data/geracao/terreno.json`; os blocos, de `data/tilesets/lpc-terreno-blocos.json`.
- O id segue `^[a-z0-9-]+$`, como o das zonas.

| Código | Quando |
| --- | --- |
| 0 | zona gerada e gravada |
| 1 | erro de leitura ou gravação (arquivo ausente ou ilegível, mapa gerado que não passa na releitura) |
| 2 | uso errado ou configuração inválida (inclusive alvo que continua inalcançável) |
| 3 | recusa: o arquivo de saída é uma zona ajustada à mão |

As mensagens são em português e citam o arquivo e o campo, por exemplo `Configuração inválida em '.../exemplo.json': o campo 'pontos[0].y' é 40, fora do intervalo aceito (de 0 a 31).`

O código fica em `tools/Valdren.ZoneGen/` (`net11.0`, sem pacotes, referência a `src/Valdren.Shared`), e os testes em `tests/Valdren.Tests/ZoneGenTests.cs`, com as configurações de exemplo em `tests/Valdren.Tests/Geracao/`.

## Modo misto e marca `ajustada_a_mao`

O gerador faz a base uma vez; depois a zona pode ser ajustada à mão no Tiled. Para marcar a zona como ajustada, adicione no Tiled a propriedade de mapa `ajustada_a_mao` do tipo **bool**, com valor `true`. Se o `.tmj` de saída já existe e tem essa marca, o gerador recusa (código 3), não grava nada e explica como proceder: apagar o arquivo à mão, se quiser mesmo gerar de novo. **Não existe opção para forçar.** Arquivo existente sem a marca (ou com `false`) é sobrescrito.

O mapa gerado leva as propriedades `gerador` (`string`, `"v2"`), `provisorio` (`bool`, `true`) e `semente` (`int`, a da configuração). O `TmjZoneReader` ignora as três e a `ajustada_a_mao` (ver `docs/tecnico/formato-de-zona.md`).

## Configuração da zona

Arquivo JSON, por padrão em `data/geracao/zonas/<id>.json`. Exemplo completo em `tests/Valdren.Tests/Geracao/exemplo.json`. Coordenadas em tiles, com (0, 0) no canto superior esquerdo.

| Campo | Obrigatório | Valor |
| --- | --- | --- |
| `semente` | sim | inteiro; mesma semente, mesmo arquivo |
| `largura`, `altura` | não | tamanho em tiles (8 a 1024); padrão de `terreno.json` (96×96) |
| `manchas` | não | troca a lista de manchas de `terreno.json` (mesmo formato) |
| `rios` | não | lista de `{ "tipo": "rio" ou "riacho", "pontos": [[x, y], ...], "larguraMin", "larguraMax", "travessias": [{ "ponto": [x, y], "largura" }] }`; `pontos` com pelo menos 2 itens (pode sair do mapa); as larguras e a da travessia têm padrão em `terreno.json` |
| `lagos` | não | lista de `{ "centro": [x, y], "raio": r }` |
| `platos` | não | lista de `{ "retangulo": { "x", "y", "largura", "altura" } }` ou `{ "centro": [x, y], "raios": [rx, ry] }`, com `"rampas": [{ "lado": "norte"/"sul"/"leste"/"oeste", "posicao": coluna ou fileira }]` opcional (sem `posicao`, o meio do lado) |
| `saidas` | sim | lista de `{ "nome", "x", "y", "largura", "altura", "destino_zona", "destino_x", "destino_y", "reservada" }`; `nome` e `reservada` são opcionais; o retângulo precisa caber no mapa |
| `pontos` | sim | lista de `{ "nome", "tipo", "id", "x", "y", "quantidade", "raio", "nivel", "reaparecimento" }`; tipos `entrada`, `renascimento`, `monstro`, `npc`, `local`, `coleta`; `id` obrigatório em `monstro`, `npc`, `local` e `coleta`; `reaparecimento` obrigatório em `coleta` |

Recusas com código 2: campo obrigatório faltando, número fora do intervalo, ponto ou saída fora do mapa, ponto dentro de uma saída, rio com menos de 2 pontos, bloco que não existe em `lpc-terreno-blocos.json`, zona sem saída e sem ponto `entrada` (o alcance precisa de origem) e ponto `tipo` = `luz`. O tipo `luz` (#143) é recusado nesta parte citando o arquivo e o ponto: luzes entram nas issues de zona refeita.

Os ids de conteúdo (`id` dos pontos) não são conferidos contra `data/` pelo gerador; quem confere é o servidor, ao carregar a zona.

## `data/geracao/terreno.json`

Parâmetros gerais, todos provisórios (`"provisorio": true`): tamanho padrão, escala da grama, manchas (`bloco`, `escala`, `cobertura`), bloco da água (`blocoAgua`, precisa ser opaco), bloco da margem (`blocoMargem`), larguras de rio e riacho, escala da variação de largura, irregularidade e escala das margens, irregularidade dos lagos, margem de areia (`largura`, `cobertura`, `escala`), largura das travessias, blocos do platô e da rampa (`blocoPlato`, `blocoRampa`), largura das rampas, tile da camada `colisao` (`tileColisao`), proteção dos pontos e das saídas e largura das passagens. Os blocos citados precisam existir; margem, platô, rampa e manchas precisam ser transparentes e sem `colide`.

## Camadas do mapa gerado

Um tileset só, `../tilesets/lpc-terreno.tsj`, com `firstgid` 1 (GID = id local + 1). Camadas em CSV, sem compressão, uma linha do mapa por linha do arquivo: `chao`, `chao_2`, `decoracao`, `colisao` (invisível no Tiled), `saidas` e `pontos`. `objetos` e `acima` ficam para a #145.

1. **`chao`**: grama em toda a zona, entre os três tiles de `gramaBase` (181, 182 e 183) por ruído de baixa frequência, cortado em terços iguais. A água também vai aqui, com o bloco `agua_na_grama` (opaco, já desenha a margem de grama), só com o miolo (391) no interior.
2. **`chao_2`**: um terreno por célula, por prioridade: `areia` (margem e travessias) > platô (`blocoPlato`) > manchas de `terra` > `cascalho_escuro` > `grama_florida` (a ordem das manchas é a da lista). Terrenos diferentes ficam separados por pelo menos 1 tile (vizinhança de 8), para cada bloco fechar o próprio contorno sobre a grama.
3. **`decoracao`**: as rampas, com `blocoRampa`, por cima do `chao_2`.
4. **`colisao`**: só a borda dos platôs fora das rampas, com o `tileColisao`. A água não vai aqui: bloqueia pela propriedade `colide` dos tiles (#141).

Desde a #142 o cliente desenha `chao_2` entre `chao` e `decoracao`, então o mapa aparece certo sem mudança no cliente.

## Transições e limpeza das máscaras

Cada terreno de cada camada é uma máscara booleana. Fora do mapa conta como "dentro" (o terreno continua além da borda), para não desenhar contorno na borda da zona. O papel de cada célula segue a regra de `docs/arte/tileset-terreno.md`, olhando os 8 vizinhos:

- faltam um vertical e um horizontal: canto; vale só se a diagonal oposta está cheia;
- falta só um lado: borda; vale só se as duas diagonais do lado oposto estão cheias;
- os quatro lados cheios e falta exatamente uma diagonal: canto interno daquela diagonal;
- tudo cheio: miolo, ou uma variação escolhida por hash da célula com a semente (só nos blocos cujas variações não são o próprio miolo; na água, só o miolo).

Qualquer outro padrão (faixa de 1 tile, lados opostos faltando, mais de uma diagonal faltando, canto ou borda sem o lado de dentro cheio) não tem peça. A **limpeza** remove essas células repetidamente até estabilizar, o que garante largura mínima de 2. Ela roda depois de tudo que mexe nas máscaras (proteções e passagens), na ordem água, areia, platô, manchas, rampas; cada máscara já limpa tira as de prioridade menor da vizinhança dela. A escolha dos tiles vem por último.

## Água

- **Rio**: linha poligonal com largura mínima e máxima. A largura varia ao longo do rio por ruído 1D (pela distância percorrida na linha), e a margem fica irregular por ruído 2D somado à distância até a linha. Pode sair pela borda do mapa.
- **Riacho**: rio com a largura de `riacho` (2 a 3); a irregularidade da margem fica limitada a um quarto da largura mínima, para não cortar o riacho.
- **Lago**: centro e raio; o raio varia com a direção, amostrando o ruído no vetor normalizado (sem trigonometria).
- **Travessias**: faixa de areia de largura configurada, perpendicular ao rio, no ponto da linha mais perto do ponto dado (por exemplo, o vau raso). As pontes são da #145.
- **Margem de areia**: anel de 2 tiles em volta da água, só onde o ruído passa do limiar (cerca de metade do anel, em trechos).

## Relevo

O platô é um retângulo ou uma elipse com borda irregular por ruído. O topo é andável e desenhado com `blocoPlato`; o anel de 1 tile da borda (célula do platô com algum vizinho de 8 fora dele) é bloqueado na `colisao`, menos nas rampas. A rampa é um retângulo de `larguraRampa` tiles ao longo do lado, de 1 tile fora a 2 tiles dentro da borda, desenhado na `decoracao`. Sem lista de rampas, o platô ganha 2, em lados opostos, com o eixo e as posições escolhidos pela semente. Trocar a arte do platô por penhasco é editar `blocoPlato` e `blocoRampa` em `terreno.json` (e catalogar os tiles, tarefa de arte).

## Proteção, alcance e passagens

- Em volta de cada ponto (raio `raioProtecaoPontos`) e de cada saída (retângulo com a margem `margemProtecaoSaidas`) não há água. Se a área protegida (com 1 tile a mais) fica toda no topo de um platô, ela continua lá (um ponto pode ficar numa elevação, desde que haja rampa); senão, o platô sai da área, e a borda fica fora dela.
- **Alcance**: busca em largura com vizinhança de 4 (mais rígida que o movimento em 8 direções) sobre a grade combinada (borda dos platôs mais água). Origem: o primeiro ponto `entrada`; sem ele, os tiles da primeira saída. Precisa alcançar pelo menos um tile de cada saída, o tile de cada ponto e o topo de cada platô (a célula do topo mais perto do centro dele).
- **Passagem**: se um alvo fica inalcançável, o gerador procura o caminho que passa pelo menor número de células bloqueadas (Dijkstra; no empate, o mais curto, para a passagem ficar onde a travessia é mais direta), alarga as células bloqueadas dele para `larguraPassagem` tiles, trocando água por `areia` e borda de platô por rampa, refaz a limpeza e confere de novo. Depois de 40 passagens sem resolver, encerra com código 2 citando o ponto, a saída ou o platô.

## Releitura antes de gravar

O texto gerado é relido em memória com os mesmos componentes do servidor: `TmjZoneReader.Read(json, "data/zones/<id>.tmj")`, `ZoneTilesetLoader.LoadAll` e `ZoneCollision.Apply`. O caminho lógico é **sempre** `data/zones/<id>.tmj`, mesmo quando `--saida` aponta para outro lugar, para o `../tilesets/lpc-terreno.tsj` ser resolvido dentro de `data/` (`ZoneAssets.ResolveRelativePath`); o arquivo do tileset é lido sob a raiz informada. Depois o gerador confere de novo o alcance (sobre `ZoneMap.Points`) e que nenhum ponto está bloqueado ou dentro de uma saída. Só então grava o arquivo (UTF-8 sem BOM, quebra de linha LF).

## Determinismo

Mesma configuração e mesma semente geram exatamente os mesmos bytes, em Windows x64 e Mac ARM:

- nada de `System.Random`, de hash aleatório por processo nem de ordem de dicionário na saída;
- gerador de números próprio (SplitMix64) e ruído de valor por hash inteiro da coordenada, da semente e de um canal por uso, com interpolação suave feita só com soma, subtração, multiplicação, divisão e `Math.Floor`; a única função além dessas é `Math.Sqrt` (distâncias na linha do rio e direção nos lagos e elipses), que o IEEE 754 exige com arredondamento correto e por isso dá o mesmo resultado em qualquer processador;
- limiares de cobertura (manchas, grama, areia) por ordenação dos valores do ruído;
- JSON escrito à mão, com as chaves em ordem fixa, como o `tools/gerar-zonas-rascunho.cs`.

## Limitações

- O penhasco usa arte provisória (o `cascalho_escuro`): o atlas não tem bloco de penhasco catalogado.
- Sem iluminação: o gerador não grava `luz_ambiente` nem pontos `luz`.
- Sem caminhos, vegetação, carimbos, pontes, `objetos` e `acima` (#145).
- As zonas do jogo continuam as do rascunho até as #146 a #151.
