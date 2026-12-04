# Gerador de zonas v2: terreno, caminhos, vegetação e carimbos

Data: 2026-12-03

Status: parte 1 (terreno base) implementada na issue #144; parte 2 (caminhos, pontes, vegetação, densidade mínima e carimbos) na #145. O formato das zonas v2 (96×96 tiles, modo misto) é **decidido** na #137; as escolhas técnicas abaixo (projeto de console, nomes de propriedades, regra de limpeza, regras de caminho e vegetação) são **proposta** do especialista, trocáveis depois sem mudar o jogo. Os números são **provisórios** e estão resumidos em `docs/design/2026-12-03-valores-provisorios-gerador-de-terreno.md` (parte 1) e `docs/design/2026-12-03-valores-provisorios-gerador-de-caminhos-e-vegetacao.md` (parte 2).

O gerador monta uma zona com os tilesets LPC: grama com variações, manchas de terra, pedra e flores, água (rios, riachos e lagos) com margem irregular e areia, platôs com borda bloqueada e rampas, transições automáticas pelos blocos de `data/tilesets/lpc-terreno-blocos.json`, proteção das saídas e dos pontos com teste de alcance, caminhos de terra entre as saídas e os pontos, pontes ou vaus onde o caminho cruza água, florestas e objetos soltos do catálogo `data/tilesets/lpc-objetos.json`, densidade mínima e carimbos feitos à mão no Tiled. Desde a #146 a **Vila de Tharn** sai do gerador (`data/geracao/zonas/vila-de-tharn.json`, 96×96), desde a #147 os **Pastos do Moinho** (`data/geracao/zonas/pastos-do-moinho.json`, 96×96, a primeira com carimbos do `lpc-fazenda`, riacho e ponte de madeira), desde a #148 o **Vau do Tharn** também (`data/geracao/zonas/vau-do-tharn.json`, 96×96), desde a #149 as **Colinas do Vigia** (`data/geracao/zonas/colinas-do-vigia.json`, 96×96), desde a #151 a **Orla da Mata** (`data/geracao/zonas/orla-da-mata.json`, 96×96, a primeira com `luzAmbiente`) e desde a #150 as **Granjas Queimadas** (`data/geracao/zonas/granjas-queimadas.json`, 96×96, com `arvore_seca` na vegetação e luz ambiente cinzenta). As seis zonas dos Campos vêm do gerador; o `tools/gerar-zonas-rascunho.cs` só grava o tileset provisório. Desde a #239 vêm dele também os dois pontos de caça dos níveis 20 a 30: a **Pedreira Velha** (`data/geracao/zonas/pedreira-velha.json`, 96×96, com platôs e sem carimbo) e a **Guarnição Caída** (`data/geracao/zonas/guarnicao-caida.json`, 96×96, a primeira com `bonusGrupo`), e a Orla da Mata ganhou a saída `saida_pedreira` na borda leste.

## Uso

```
dotnet run --project tools/Valdren.ZoneGen -- <raiz do repositório> <id da zona> [--config <arquivo .json>] [--saida <arquivo .tmj>] [--carimbos <pasta>]
```

- Sem opções, lê `data/geracao/zonas/<id>.json` e grava `data/zones/<id>.tmj`.
- Os parâmetros gerais vêm de `data/geracao/terreno.json`; os blocos, de `data/tilesets/lpc-terreno-blocos.json`; os objetos, de `data/tilesets/lpc-objetos.json`; a lista dos tilesets, de `data/tilesets/gerador.json`; a propriedade `colide`, dos `.tsj` dessa lista (ver "Camadas do mapa gerado" e "Lista de tilesets: `data/tilesets/gerador.json`").
- `--carimbos` troca a pasta dos carimbos (padrão `<raiz>/tools/carimbos`). A pasta só é lida quando a configuração cita carimbos ou pontes.
- O id segue `^[a-z0-9-]+$`, como o das zonas.
- Avisos (por exemplo, vau aberto no lugar de ponte) saem na saída padrão, antes da linha `Zona '<id>' gerada em ...`; não mudam o código de saída.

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

O mapa gerado leva as propriedades `gerador` (`string`, `"v2"`), `provisorio` (`bool`, `true`) e `semente` (`int`, a da configuração), e também `segura` (`bool`, `true`) quando a configuração pede (`"segura": true`), entre `provisorio` e `semente` (ordem alfabética). Sem `segura` na configuração (ou com `false`), a propriedade não é gravada e a saída fica igual à de antes da #146. Com `luzAmbiente` na configuração (#151), o mapa leva também `luz_ambiente` (`color`, o valor como veio), entre `gerador` e `provisorio`; sem o campo, a propriedade não é gravada e a saída fica igual à de antes. Com `bonusGrupo` na configuração (#239), o mapa leva também `bonus_grupo_loot` e `bonus_grupo_xp` (`int`), nessa ordem, antes de `gerador` (ordem alfabética); sem o campo, as propriedades não são gravadas e a saída fica com os mesmos bytes de antes. O `TmjZoneReader` lê `bonus_grupo_xp` e `bonus_grupo_loot` como o bônus de grupo da zona (`ZoneMap.PartyBonus`) e ignora `gerador`, `provisorio`, `semente` e `ajustada_a_mao`, lê `segura` como zona sem combate e `luz_ambiente` como a luz ambiente da zona (`ZoneMap.AmbientLight`; abaixo da luminância 0,5 a zona é escura e o jogador ganha a luz fraca, #143) (ver `docs/tecnico/formato-de-zona.md`).

## Configuração da zona

Arquivo JSON, por padrão em `data/geracao/zonas/<id>.json`. Exemplo completo em `tests/Valdren.Tests/Geracao/exemplo.json`. Coordenadas em tiles, com (0, 0) no canto superior esquerdo.

| Campo | Obrigatório | Valor |
| --- | --- | --- |
| `semente` | sim | inteiro; mesma semente, mesmo arquivo |
| `segura` | não | `true` ou `false` (padrão `false`); `true` grava a propriedade de mapa `segura` (zona sem combate, como a Vila); outro tipo é recusado com código 2 |
| `luzAmbiente` | não | cor no formato do Tiled, `"#RRGGBB"` ou `"#AARRGGBB"` (conferida com `ZoneColor.TryParseTiled`); grava a propriedade de mapa `luz_ambiente` do tipo `color` com o valor como veio (#151); texto fora do formato ou outro tipo é recusado com código 2 citando `luzAmbiente` |
| `bonusGrupo` | não | objeto `{ "experiencia": int, "loot": int }`, os dois obrigatórios, inteiros de 0 a 500; grava as propriedades de mapa `bonus_grupo_xp` e `bonus_grupo_loot` do tipo `int` (bônus de grupo da zona, #239, ver `docs/tecnico/grupo.md`); outro tipo, campo ausente ou valor fora da faixa é recusado com código 2 citando `bonusGrupo`, `bonusGrupo.experiencia` ou `bonusGrupo.loot` |
| `largura`, `altura` | não | tamanho em tiles (8 a 1024); padrão de `terreno.json` (96×96) |
| `manchas` | não | troca a lista de manchas de `terreno.json` (mesmo formato) |
| `rios` | não | lista de `{ "tipo": "rio" ou "riacho", "pontos": [[x, y], ...], "larguraMin", "larguraMax", "travessias": [{ "ponto": [x, y], "largura" }] }`; `pontos` com pelo menos 2 itens (pode sair do mapa); as larguras e a da travessia têm padrão em `terreno.json` |
| `lagos` | não | lista de `{ "centro": [x, y], "raio": r }` |
| `platos` | não | lista de `{ "retangulo": { "x", "y", "largura", "altura" } }` ou `{ "centro": [x, y], "raios": [rx, ry] }`, com `"rampas": [{ "lado": "norte"/"sul"/"leste"/"oeste", "posicao": coluna ou fileira }]` opcional (sem `posicao`, o meio do lado) |
| `saidas` | sim | lista de `{ "nome", "x", "y", "largura", "altura", "destino_zona", "destino_x", "destino_y", "reservada" }`; `nome` e `reservada` são opcionais; sem `nome`, o padrão é `saida_<destino_zona>`, com `_2`, `_3`... (na ordem do arquivo) quando mais de uma saída sem nome vai para a mesma zona; o retângulo precisa caber no mapa |
| `pontos` | sim | lista de `{ "nome", "tipo", "id", "x", "y", "quantidade", "raio", "nivel", "reaparecimento" }`; tipos `entrada`, `renascimento`, `monstro`, `npc`, `local`, `coleta`; `id` obrigatório em `monstro`, `npc`, `local` e `coleta`; `reaparecimento` obrigatório em `coleta` |
| `florestas` | não | áreas de floresta além da faixa da borda, no formato dos platôs: `{ "retangulo": { "x", "y", "largura", "altura" } }` ou `{ "centro": [x, y], "raios": [rx, ry] }` (sem rampas nem irregularidade) |
| `clareiras` | não | áreas sem vegetação, no mesmo formato; também contam como "não é só grama lisa" no teste de densidade |
| `carimbos` | não | lista de `{ "arquivo": "<nome sem extensão>", "x", "y", "sobreAgua", "sobrePlato" }`, com (x, y) o canto superior esquerdo; o nome segue `^[a-z0-9-]+$` e o arquivo é `<pasta de carimbos>/<nome>.tmj`; `sobreAgua` é opcional, `true` ou `false` (padrão `false`): com `true`, a reserva do carimbo não tira a água (ver "Carimbos"); outro tipo é recusado com código 2 citando `carimbos[i].sobreAgua` (#148); `sobrePlato` é opcional, `true` ou `false` (padrão `false`): com `true`, a reserva do carimbo não tira o platô e o carimbo fica no topo, sem borda em volta (ver "Carimbos"); outro tipo é recusado com código 2 citando `carimbos[i].sobrePlato` (#149); os dois campos podem vir juntos |
| `vegetacao` | não | troca o `vegetacao` de `terreno.json` inteiro (mesmo formato); as Granjas Queimadas (#150) usam assim a `arvore_seca` nas duas listas |
| `pontes` | não | troca a lista `pontes` de `terreno.json` (mesmo formato; lista vazia desliga as pontes) |
| `acabamento` | não | troca o `acabamento` de `terreno.json` inteiro (mesmo formato, ver "Acabamento (#225)"); as Granjas Queimadas usam assim `manchasFloridas.tentativas` = 0 |

Recusas com código 2: campo obrigatório faltando, número fora do intervalo, ponto ou saída fora do mapa, ponto dentro de uma saída, rio com menos de 2 pontos, bloco que não existe em `lpc-terreno-blocos.json`, zona sem saída e sem ponto `entrada` (o alcance precisa de origem) e ponto `tipo` = `luz`. O tipo `luz` (#143) é recusado citando o arquivo e o ponto: luzes entram nas issues de zona refeita. Da parte 2: objeto de vegetação que não existe no catálogo, que tem `licencaConferida: false`, cuja região não está na grade de 32 px ou que não tem `base` (a mensagem cita o arquivo, o campo, como `vegetacao.objetosCampo[0].objeto`, e o motivo); célula da base de objeto usado sem `colide` no `.tsj` (cita o `.tsj`, o objeto e o tile); e os problemas de carimbo da seção "Carimbos".

Os ids de conteúdo (`id` dos pontos) não são conferidos contra `data/` pelo gerador; quem confere é o servidor, ao carregar a zona.

## `data/geracao/terreno.json`

Parâmetros gerais, todos provisórios (`"provisorio": true`): tamanho padrão, escala da grama, manchas (`bloco`, `escala`, `cobertura`), bloco da água (`blocoAgua`, precisa ser opaco), bloco da margem (`blocoMargem`), larguras de rio e riacho, escala da variação de largura, irregularidade e escala das margens, irregularidade dos lagos, margem de areia (`largura`, `cobertura`, `escala`), largura das travessias, blocos do platô e da rampa (`blocoPlato`, `blocoRampa`), largura das rampas, tile da camada `colisao` (`tileColisao`), proteção dos pontos e das saídas e largura das passagens. Os blocos citados precisam existir; margem, platô, rampa e manchas precisam ser transparentes e sem `colide`.

Na parte 2 entram em `terreno.json` os campos `caminho` (`bloco`, `larguraMin`, `larguraMax`, `escalaLargura`, `pesoCurva`, `escalaCurva`, `custoAgua`), `vegetacao` (`bordaFloresta`, `densidadeFloresta`, `densidadeCampo`, `objetosFloresta` e `objetosCampo`, listas de `{ "objeto", "peso" }`), `pontes` (lista de `{ "arquivo", "orientacao": "horizontal" ou "vertical", "vao" }`) e `densidade` (`janela`, `blocoCorrecao`). O bloco do caminho e o de correção precisam ser transparentes e sem `colide`.

Na #225 entra o campo obrigatório `acabamento`, descrito em "Acabamento (#225)".

## Camadas do mapa gerado

Os tilesets que o gerador conhece, com o `firstgid` de cada um, vêm de `data/tilesets/gerador.json` (ver a seção seguinte; desde a #206, antes ficavam fixos no código). Hoje a lista tem sete, cada um sempre com o mesmo `firstgid`:

| Tileset | `firstgid` | Colunas | Nome em `lpc-objetos.json` | No mapa gerado |
| --- | --- | --- | --- | --- |
| `../tilesets/lpc-terreno.tsj` | 1 | 32 | `terreno` | sempre |
| `../tilesets/lpc-construcoes.tsj` | 1025 | 32 | `construcoes` | sempre |
| `../tilesets/lpc-objetos-diversos.tsj` | 2049 | 32 | `diversos` | sempre |
| `../tilesets/lpc-vila-cercas.tsj` | 3073 | 16 | (não citado) | só se usado |
| `../tilesets/lpc-vila-decoracoes.tsj` | 3585 | 16 | (não citado) | só se usado |
| `../tilesets/lpc-casas.tsj` | 4609 | 16 | (não citado) | só se usado |
| `../tilesets/lpc-fazenda.tsj` | 5153 | 32 | (não citado) | só se usado |

**Regra de listagem:** os itens com `"sempre": true` (hoje os três primeiros) entram em todo mapa gerado; cada um dos outros só entra se algum tile dele aparece numa camada de tiles (em geral, colado por um carimbo), sempre com o `firstgid` da lista e na ordem dela (crescente). Assim uma zona que não usa a vila nem a fazenda sai igual ao que saía antes, e o GID de um tile é o mesmo em toda zona gerada; o intervalo de `firstgid` (por exemplo 1, 1025, 2049, 4609, quando só `lpc-casas` é usado) é aceito pelo leitor do servidor, pelo cliente e pelo Tiled. Ao carregar, o gerador confere as colunas de cada `.tsj` e que o `tilecount` de cada um cabe antes do `firstgid` do seguinte; senão recusa com código 2 citando o `.tsj`.

### Lista de tilesets: `data/tilesets/gerador.json`

Proposta técnica da #206 (trocável sem mudar o jogo; é configuração, não valor de jogo, então não leva `provisorio`). JSON em UTF-8, com uma lista `tilesets`, na ordem em que os tilesets entram no mapa:

```json
{
  "tilesets": [
    { "arquivo": "lpc-terreno.tsj", "firstgid": 1, "colunas": 32, "sempre": true },
    { "arquivo": "lpc-fazenda.tsj", "firstgid": 5153, "colunas": 32, "sempre": false }
  ]
}
```

(trecho; o arquivo real tem os sete da tabela acima.)

| Campo | Valor |
| --- | --- |
| `arquivo` | só o nome do `.tsj` em `data/tilesets/`, no formato `^[a-z0-9-]+\.tsj$` (sem pasta nem `..`), sem repetição |
| `firstgid` | inteiro; o primeiro é 1 e cada um é estritamente maior que o anterior |
| `colunas` | inteiro >= 1; precisa ser igual ao `columns` do `.tsj` |
| `sempre` | `true` (entra em todo mapa) ou `false` (só quando algum tile dele é usado) |

Recusas com código 2, citando `gerador.json` e o campo (por exemplo `tilesets[4].firstgid`): lista ausente ou vazia, campo faltando ou de outro tipo, `arquivo` fora do formato ou repetido, primeiro `firstgid` diferente de 1, `firstgid` que não cresce (`o campo 'tilesets[4].firstgid' é 3000, que não é maior que o firstgid 3073 de 'tilesets[3]'`), `colunas` menor que 1 e `.tsj` listado que não existe (cita `tilesets[i].arquivo` e o caminho procurado). Ao carregar os `.tsj`, `colunas` diferente das do `.tsj` (a mensagem cita o `.tsj`, "colunas" e `gerador.json`) e `tilecount` que invade o `firstgid` do item seguinte (cita o `.tsj` e "tilecount") também dão código 2. Se o próprio `gerador.json` não existe ou não pode ser lido, é erro de leitura (código 1), citando o caminho.

**Como acrescentar um tileset ao gerador** (sem mexer no código):

1. Copie o `.tsj` e a imagem dele para `data/tilesets/` e registre autor, licença e origem em `data/tilesets/CREDITS.csv` e `docs/arte/licencas.md`.
2. Acrescente um item **no fim** de `gerador.json`, com `firstgid` igual ao `firstgid` do último item mais o `tilecount` dele (ou maior), as `colunas` do `.tsj` e `"sempre": false` (para as zonas que não o usam saírem iguais).
3. Use o tileset nos carimbos (ver "Como criar um carimbo no Tiled"); para usá-lo em objetos de vegetação, cite-o também em `tilesets` de `lpc-objetos.json`.
4. Regere as zonas e confira que as que não usam o tileset novo saem com os mesmos bytes.

Não mude o `firstgid` nem a ordem dos itens que já existem: os GIDs das zonas já geradas dependem deles.

Camadas em CSV, sem compressão, uma linha do mapa por linha do arquivo: `chao`, `chao_2`, `decoracao`, `objetos`, `acima`, `colisao` (invisível no Tiled), `saidas` e `pontos`.

1. **`chao`**: grama em toda a zona, entre os três tiles de `gramaBase` (181, 182 e 183) por ruído de baixa frequência, cortado em terços iguais. A água também vai aqui, com o bloco `agua_na_grama` (opaco, já desenha a margem de grama), só com o miolo (391) no interior.
2. **`chao_2`**: um terreno por célula, por prioridade: `areia` (margem, travessias e vaus) > platô (`blocoPlato`) > caminhos (`caminho.bloco`, junto com as manchas do mesmo bloco) > as outras manchas na ordem da lista (`cascalho_escuro`, `grama_florida`). Terrenos diferentes ficam separados por pelo menos 1 tile (vizinhança de 8), para cada bloco fechar o próprio contorno sobre a grama. Desde a #225 entram também as manchas floridas do acabamento e, em volta dos pisos dos carimbos, as peças do bloco `grama` recortando por cima (ver "Acabamento (#225)").
3. **`decoracao`**: as rampas, com `blocoRampa`, por cima do `chao_2`, e os detalhes de chão do acabamento (#225), só em grama lisa.
4. **`objetos`**: as partes dos objetos que se desenham com profundidade (inclusive as bases, que bloqueiam).
5. **`acima`**: as partes dos objetos que ficam sempre por cima dos personagens (copas).
6. **`colisao`**: só a borda dos platôs fora das rampas, com o `tileColisao`, e a camada `colisao` copiada dos carimbos. A água e as bases dos objetos não vão aqui: bloqueiam pela propriedade `colide` dos tiles (#141).

Os carimbos colados escrevem nas mesmas camadas (ver "Carimbos").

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
- **Travessias**: faixa de areia de largura configurada, perpendicular ao rio, no ponto da linha mais perto do ponto dado (por exemplo, o vau raso). As pontes estão na seção "Caminhos".
- **Margem de areia**: anel de 2 tiles em volta da água, só onde o ruído passa do limiar (cerca de metade do anel, em trechos).

## Relevo

O platô é um retângulo ou uma elipse com borda irregular por ruído. O topo é andável e desenhado com `blocoPlato`; o anel de 1 tile da borda (célula do platô com algum vizinho de 8 fora dele) é bloqueado na `colisao`, menos nas rampas. A rampa é um retângulo de `larguraRampa` tiles ao longo do lado, de 1 tile fora a 2 tiles dentro da borda, desenhado na `decoracao`. Sem lista de rampas, o platô ganha 2, em lados opostos, com o eixo e as posições escolhidos pela semente. A reserva de um carimbo comum abre um buraco no platô, com borda bloqueada em volta; um carimbo com `sobrePlato` (#149) fica no topo, sem borda em volta, e o topo usado como alvo do alcance ignora as células reservadas. Todos os platôs têm a mesma altura: não há platô em cima de platô. Trocar a arte do platô por penhasco é editar `blocoPlato` e `blocoRampa` em `terreno.json` (e catalogar os tiles, tarefa de arte).

## Proteção, alcance e passagens

- Em volta de cada ponto (raio `raioProtecaoPontos`) e de cada saída (retângulo com a margem `margemProtecaoSaidas`) não há água. Se a área protegida (com 1 tile a mais) fica toda no topo de um platô, ela continua lá (um ponto pode ficar numa elevação, desde que haja rampa); senão, o platô sai da área, e a borda fica fora dela.
- **Alcance**: busca em largura com vizinhança de 4 (mais rígida que o movimento em 8 direções) sobre a grade combinada (borda dos platôs mais água). Origem: o primeiro ponto `entrada`; sem ele, os tiles da primeira saída. Precisa alcançar pelo menos um tile de cada saída, o tile de cada ponto e o topo de cada platô (a célula do topo mais perto do centro dele).
- **Passagem**: se um alvo fica inalcançável, o gerador procura o caminho que passa pelo menor número de células bloqueadas (Dijkstra; no empate, o mais curto, para a passagem ficar onde a travessia é mais direta), alarga as células bloqueadas dele para `larguraPassagem` tiles, trocando água por `areia` e borda de platô por rampa, refaz a limpeza e confere de novo. Depois de 40 passagens sem resolver, encerra com código 2 citando o ponto, a saída ou o platô.

## Ordem das etapas

Reserva dos carimbos → água, areia, platôs e manchas → proteção, alcance e passagens → caminhos e cruzamentos → limpeza (com o caminho) → escolha dos tiles → colagem dos carimbos (inclusive pontes) → transição dos pisos dos carimbos (#225) → composição junto aos carimbos (#225) → vegetação (com a borda de clareira, #225) → manchas floridas (#225) → retirada de objetos por alcance → densidade mínima (com nova retirada, se precisar) → detalhes de chão (#225) → conferência final da densidade → alcance final e releitura com os leitores do servidor.

## Caminhos

- **Alvos**: o primeiro ponto `entrada`, cada saída (a célula do meio do lado da saída voltado para dentro do mapa) e os pontos `renascimento`, `npc`, `local` e `coleta`, nessa ordem (saídas e pontos na ordem da configuração). Pontos `monstro` não são alvo. Alvo dentro da área reservada de um carimbo fica de fora: o carimbo traz o próprio chão.
- **Rede**: começa no primeiro alvo (a entrada ou, sem ela, a primeira saída) e liga cada alvo seguinte à célula mais próxima da rede já feita, por busca de custo mínimo com vizinhança de 4 (Dijkstra, sem heurística, que para na primeira célula da rede alcançada, a mais barata de toda a rede). Custo de cada passo: `1 + pesoCurva × ruído(x, y)` (ruído de valor com escala `escalaCurva`, canal próprio), mais `custoAgua` por célula de água. São proibidos a borda dos platôs fora das rampas, a área reservada dos carimbos e o retângulo de outra saída; o traçado também evita passar colado na borda dos platôs (vizinhança de 1 tile), para o caminho caber inteiro na rampa, e só aceita encostar nela quando não há outro traçado. Desempate fixo: menor custo, depois menor `y`, depois menor `x`.
- **Largura**: cada célula do traçado ganha uma largura de `larguraMin` a `larguraMax` (2 a 3) por ruído 1D ao longo do traçado (`escalaLargura`). A faixa é um quadrado dessa largura em cada célula; fora da água, o quadrado é deslocado até caber sem água nem célula proibida (se o de 3 não couber, tenta um de 2×2). A faixa entra na máscara do `caminho.bloco` (`terra`) no `chao_2`, com prioridade sobre `cascalho_escuro` e `grama_florida`; `areia` e platô continuam por cima (a areia da margem e as rampas já são andáveis). A limpeza roda depois.
- **Cruzamento de água**: cada trecho contínuo do traçado sobre água é um cruzamento, com a direção do eixo dominante (horizontal ou vertical) e o comprimento nesse eixo. Escolhe-se o **primeiro** carimbo de `pontes` com a `orientacao` certa e `vao` maior ou igual ao comprimento, centrado no trecho. Se o retângulo couber no mapa, cobrir o trecho inteiro e não bater em ponto, saída nem outro carimbo, as células dele saem da água, ficam reservadas e o carimbo é colado. Senão, o trecho vira **vau de `areia`** na largura do caminho e o gerador escreve na saída padrão `Aviso: cruzamento de água em (x, y) sem carimbo de ponte que sirva; aberto um vau de areia.` O código de saída continua 0.

## Vegetação

- **Floresta**: a faixa de `bordaFloresta` tiles na borda do mapa e as áreas `florestas` da zona. **Campo**: o resto.
- Para cada célula, em ordem de linha, um hash da célula com a semente (canal próprio) decide se ela é **âncora** (a célula da base que vem primeiro em ordem de linha), com probabilidade `densidadeFloresta` ou `densidadeCampo`; o objeto sai da lista ponderada (`objetosFloresta` ou `objetosCampo`) por outros bits do mesmo hash.
- **Borda de clareira** (#225): fora da floresta, as células do anel de `acabamento.bordaClareira.largura` tiles em volta das `clareiras` (fora de todas elas) usam a lista `objetosFloresta` com a chance `acabamento.bordaClareira.densidade`. Dá árvores em volta das áreas abertas; dentro das clareiras continua sem objeto.
- O objeto só entra se todas as células dele (em `objetos` e `acima`) estão dentro do mapa, vazias nessas duas camadas e fora de: caminho, ponte, vau, água e a faixa de 1 tile colada nela (vizinhança de 8, desde a #225, contando também a água colada pelos carimbos), borda de platô, rampa, proteção dos pontos (`raioProtecaoPontos`) e das saídas (`margemProtecaoSaidas`), área reservada de carimbo e `clareiras`.
- **Células de um objeto**: um objeto do catálogo é utilizável se `licencaConferida` é `true` e `x`, `y`, `w` e `h` são múltiplos de 32. Ele ocupa `w/32 × h/32` células; a célula é **da base** se a interseção com o retângulo `base` cobre pelo menos metade dela (512 px²); vai para `acima` se está inteira dentro do retângulo `acima` e não é da base; senão, para `objetos`. O tile de cada célula é o do atlas na mesma posição.
- **Colisão dos objetos**: sai da propriedade `colide` dos tiles da base nos `.tsj`, nunca da camada `colisao`. Ao carregar, o gerador confere que toda célula da base de todo objeto que vai usar tem `colide`; se faltar, recusa com código 2 citando o objeto, o `.tsj` e o tile.
- **Retirada por alcance**: depois da vegetação, o alcance roda de novo na grade combinada (com as bases bloqueando). Se uma saída, um ponto ou o topo de um platô ficar inalcançável, o gerador acha o caminho com menos células bloqueadas passando só por bases de objeto (o Dijkstra da parte 1) e retira os objetos dessas bases; repete até 40 vezes, senão código 2 citando o alvo.

## Densidade mínima

Uma célula é de **grama lisa** quando tem no `chao` um dos tiles de `gramaBase` e nada em `chao_2`, `decoracao`, `objetos` e `acima`. Uma janela de `janela`×`janela` (20×20; todas as posições, passo 1, com somas acumuladas) **falha** se todas as células dela são grama lisa e nenhuma está numa clareira. O passe de correção percorre as janelas que falham em ordem de linha: coloca um objeto de `objetosCampo` na primeira posição válida dentro da janela, a partir de uma posição escolhida por hash; se nenhum couber, pinta uma mancha 3×3 de `blocoCorrecao` (`grama_florida`) no `chao_2`, com 1 tile de folga de qualquer outro terreno do `chao_2` e fora das áreas reservadas (a mancha isolada já é uma forma válida, então não precisa de nova limpeza); se nem isso couber, código 2 citando a janela. Depois do passe, a retirada por alcance roda de novo (até 5 rodadas de passe e retirada). Como a última retirada pode reabrir janelas só de grama lisa, o gerador confere as janelas mais uma vez no fim e corrige só com a mancha de `blocoCorrecao` (que fica no `chao_2` e não bloqueia o alcance); se a mancha não couber, código 2 citando a janela. Nenhum mapa é gravado com janela falhando. O mesmo teste fica público em `Density.FailingWindows`, usado pelos testes.

## Carimbos

Um carimbo é um trecho de mapa montado à mão no Tiled (casa, praça, acampamento, santuário, ponte) e colado pelo gerador numa posição definida na configuração da zona.

- **Formato**: `.tmj` do Tiled, ortogonal, tiles 32×32, finito, camadas de tiles em CSV e tilesets externos. Camadas lidas pelo nome: `chao` (obrigatória), `chao_2`, `decoracao`, `objetos`, `acima` e `colisao` (opcionais); outras camadas são ignoradas.
- **Tilesets**: o `source` de cada tileset é aceito se o nome do arquivo (o último trecho do caminho) é um dos `.tsj` listados em `data/tilesets/gerador.json` (hoje `lpc-terreno`, `lpc-construcoes`, `lpc-objetos-diversos`, `lpc-vila-cercas`, `lpc-vila-decoracoes`, `lpc-casas` e `lpc-fazenda`). Os GIDs do carimbo são remapeados para os `firstgid` da zona, então a ordem dos tilesets no carimbo não importa. GID com bits de espelhamento ou rotação é recusado (o cliente não desenha tile espelhado).
- **Reserva**: o retângulo do carimbo mais 1 tile fica reservado antes de água, platôs, manchas, caminhos e vegetação; nada disso entra nele, e os terrenos do `chao_2` fecham o contorno fora dele. A exceção, desde a #225, é a transição dos pisos do próprio carimbo (ver "Acabamento (#225)"): a grama que recorta por cima de um piso duro ou de uma faixa fina pode ocupar a margem de 1 tile.
- **Sobre a água (`sobreAgua`, #148)**: com `"sobreAgua": true` no item de `carimbos`, a reserva **não** tira a água. A máscara de água (rios, lagos e a limpeza dela) é calculada como se o carimbo não existisse. A reserva continua valendo para a `areia` (margem e travessias), platôs, manchas, caminhos e vegetação. A passagem que o alcance abre também não entra nela: o caminho mais barato não atravessa a água reservada, e a passagem não abre areia no retângulo mais 1 tile; se o único caminho até um alvo passar por ali, o gerador para com código 2 citando o carimbo. A colagem é a mesma: o `chao` do carimbo substitui a água nas células dele, e a célula vazia no `chao` do carimbo continua água (é assim que o vão da ponte quebrada bloqueia). Serve para a ponte quebrada do Vau, para cais e para outros carimbos que precisam ficar sobre a água ou encostar nela; sem o campo, nada muda (as zonas e os testes de antes geram os mesmos bytes). Como a areia fica fora da reserva, o carimbo sobre a água não ganha margem de areia em volta.
- **Sobre o platô (`sobrePlato`, #149)**: com `"sobrePlato": true` no item de `carimbos`, a reserva **não** tira o platô: o topo continua por baixo e em volta do carimbo, e por isso não nasce borda bloqueada em volta dele. A reserva continua valendo para água, areia, manchas, rampas, caminhos e vegetação. Depois da composição, cada célula da reserva (retângulo mais 1 tile) precisa ser topo de platô (dentro dele e fora da borda); senão o gerador para com código 2: `o carimbo '<nome>' com sobrePlato precisa ficar inteiro no topo de um platô, longe da borda; o tile (x, y) não é topo de platô.` A colagem é a mesma: as células não vazias do carimbo substituem as da zona, e o chão do platô fica onde o carimbo não tem nada. Serve para a ruína da torre e os rastros do culto nas Colinas; sem o campo, nada muda (as zonas e os testes de antes geram os mesmos bytes).
- **Colagem**: cada célula não vazia de cada camada do carimbo substitui a célula da zona na mesma camada. A `colisao` do carimbo é copiada: é a única colisão pintada permitida, porque vem do carimbo feito à mão. Pontos podem ficar dentro do carimbo; a releitura confere que não ficaram bloqueados.
- **Recusas** (código 2, citando o arquivo do carimbo): arquivo ausente, mapa fora do formato, tileset que não está em `gerador.json` (a mensagem lista os arquivos aceitos), GID espelhado, retângulo que sai do mapa, que cruza outro carimbo ou o retângulo de uma saída.

### Como criar um carimbo no Tiled

1. **Novo mapa**: no Tiled, *Arquivo > Novo > Novo mapa*, orientação **ortogonal**, formato de camada **CSV**, ordem de desenho *right-down*, tamanho **fixo** (não infinito) do tamanho do carimbo em tiles (por exemplo, 10×8 para uma casa com quintal) e tiles de **32×32**.
2. **Tilesets externos**: *Mapa > Adicionar tileset externo* e escolha os `.tsj` de `data/tilesets/` que for usar, entre os listados em `data/tilesets/gerador.json` (hoje `lpc-terreno.tsj`, `lpc-construcoes.tsj`, `lpc-objetos-diversos.tsj`, `lpc-vila-cercas.tsj`, `lpc-vila-decoracoes.tsj`, `lpc-casas.tsj` e `lpc-fazenda.tsj`; para usar outro, acrescente-o antes à lista, ver "Como acrescentar um tileset ao gerador"). Não use "Embutir no mapa". Salvando o carimbo em `tools/carimbos/`, o Tiled grava o caminho relativo `../../data/tilesets/<arquivo>.tsj`, que é o certo.
3. **Camadas**: crie camadas de tiles com os nomes exatos `chao` (obrigatória), `chao_2`, `decoracao`, `objetos`, `acima` e, se precisar, `colisao`. Pinte o chão completo no `chao` (grama base embaixo de tudo) e os terrenos com contorno no `chao_2`, para o carimbo não deixar buraco. Objetos altos vão em `objetos`, com a base sobre um tile que tem `colide`; copas e telhados vão em `acima`. A `colisao` só é necessária para bloquear o que não tem `colide` no tileset (por exemplo, um muro feito com tiles de chão).
4. **Sem espelhar**: não use os botões de espelhar ou girar tile; o gerador recusa.
5. **Salvar**: *Arquivo > Salvar como*, em JSON (`.tmj`), em `tools/carimbos/<nome>.tmj`, com o nome em minúsculas, algarismos e hífen (por exemplo, `casa-pedra-1.tmj`). Confira em *Mapa > Propriedades do mapa* que o formato da camada é CSV.
6. **Citar na zona**: na configuração da zona, `"carimbos": [{ "arquivo": "casa-pedra-1", "x": 40, "y": 30 }]`, com (x, y) o canto superior esquerdo em tiles. O retângulo precisa caber no mapa e não pode cruzar uma saída nem outro carimbo; deixe espaço para o caminho chegar até a porta, porque o caminho não entra na área reservada. Posicione o carimbo com a porta (ou a abertura da praça) voltada para o lado por onde o caminho vai passar: o gerador não gira carimbos e o caminho só encosta no contorno da reserva, então uma porta virada para o outro lado fica sem chegada.
7. **Carimbo de ponte**: monte o tabuleiro (e as cabeceiras em terra firme) num mapa do tamanho da ponte, com o tabuleiro inteiro em `chao` e `chao_2` (as células da ponte deixam de ser água). Para cruzar um rio que corre de norte a sul, a ponte é **horizontal** (o caminho atravessa na horizontal); a largura do carimbo precisa cobrir o vão de água e a altura, a largura do caminho (3 tiles ou mais). Cite em `pontes` (em `terreno.json` ou na zona): `{ "arquivo": "ponte-madeira-horizontal", "orientacao": "horizontal", "vao": 6 }`, com `vao` o maior trecho de água, em tiles, que a ponte cobre. Faça uma vertical do mesmo jeito para os rios que correm de leste a oeste. O gerador usa o primeiro carimbo da lista com a orientação certa e vão suficiente; liste os menores primeiro.

Os carimbos de teste mínimos ficam em `tests/Valdren.Tests/Geracao/carimbos/` (`teste-praca`, `teste-vila`, `teste-fazenda`, `teste-ponte-horizontal`, `teste-ponte-vertical`, `teste-piso`) e só servem para os testes do mecanismo.

## Acabamento (#225)

Proposta técnica da #225, trocável sem mudar o jogo: o padrão da Vila de Tharn feita à mão (#224, `tools/arte/compor-vila-de-tharn.mjs`) levado ao gerador, em `tools/Valdren.ZoneGen/Finishing.cs`. Os valores ficam em `acabamento`, no `terreno.json` (padrão de todas as zonas) ou na zona (troca o inteiro). Todos são provisórios; resumo em `docs/design/2026-12-04-valores-provisorios-acabamento-do-gerador.md`. O resultado nas zonas está em `docs/arte/2026-12-04-padrao-da-vila-no-gerador.md`.

### Passadas, na ordem

1. **Transição dos pisos dos carimbos** (logo depois da colagem). Só mexe nos retângulos dos carimbos colados (inclusive pontes) com margem; as manchas do gerador já saem regulares.
   - **Pisos duros** (`pisosDuros`): cada célula de grama lisa vizinha (de 8) de um piso duro, no retângulo mais 1 tile, recebe o piso no `chao` (pelo padrão `x % largura`, `y % altura`) e a peça do bloco `grama` no `chao_2`, pela regra da Vila: cantos (dois lados com piso), bordas (um lado), internos (só a diagonal). Um piso é duro quando o tile está no `chao_2`, ou no `chao` com o `chao_2` vazio.
   - **Pisos de material** (`blocosMaterial`): a máscara de cada bloco vem do `chao_2` no mapa inteiro, para a mancha do gerador que encosta no carimbo contar como vizinha. Célula livre (sem nada no `chao_2`, em `objetos`, `acima` e `colisao`, fora de piso duro e de água) entre duas células do mesmo bloco, na horizontal ou na vertical, vira do bloco, até 3 passadas, só dentro do retângulo do carimbo (a margem reservada não vira piso). Depois, cada célula do bloco no retângulo mais 2 tiles ganha a peça do papel (`Transitions.RoleOf`); o miolo que já era miolo ou variação fica como está. Quando o papel não tem peça (faixa de 1 tile), a célula fica no miolo, e cada grama lisa vizinha (de 8) recebe o miolo do bloco no `chao` e a peça do bloco `grama` no `chao_2` (grama recortando por cima). Por baixo das bordas, no `chao`, fica a grama base, ou o piso duro quando a borda encosta (de 4) num piso duro.
   - **Água de carimbo `sobreAgua`**: no retângulo mais 2 tiles, as células com tile de algum bloco `agua*` no `chao` ganham os papéis de `blocoAgua` (`agua_na_grama`), como a poça do cais da Vila. O tabuleiro do carimbo (piso duro dentro do retângulo) conta como água no cálculo dos papéis, porque a água continua por baixo da ponte: a faixa de 1 tile entre o tabuleiro e a grama ganha a borda do lado da grama. A água continua água.
   - **Material no `chao` do carimbo**: um tile de bloco de `blocosMaterial` no `chao` do carimbo (como a `mata_escura` do santuário da Orla) entra na máscara do bloco. Com o `chao_2` vazio, ele vai para o `chao_2`, com a grama base por baixo, e ganha a peça do papel; coberto por outro material, fica no `chao`, que vira grama onde a beira dele apareceria.
2. **Composição** (antes da vegetação, no mesmo montador de objetos): para cada carimbo cujo nome está em `composicao.carimbos`, até `porCarimbo` objetos de `composicao.objetos` são tentados com a âncora num anel de 2 a 3 tiles em volta do retângulo, nos lados oeste, leste e norte; nenhuma célula do objeto passa da última fileira do carimbo (o sul fica livre, é a frente das construções LPC). A ordem dos candidatos sai do hash da célula. Os objetos respeitam a mesma máscara proibida da vegetação (clareiras incluídas) e podem ser retirados pelo alcance.
3. **Vegetação**, com a borda de clareira e a faixa colada na água (ver "Vegetação").
4. **Manchas floridas**: `manchasFloridas.tentativas` retângulos de `larguraMin..larguraMax` × `alturaMin..alturaMax`, com posição e tamanho por hash. Cada um entra só se ele e 1 tile em volta estão em grama lisa, sem nada em `decoracao`, `objetos`, `acima` e `colisao`, fora da água e da faixa colada nela, do caminho, da proteção das saídas e dos pontos e da reserva dos carimbos. É pintado com o bloco `grama_florida` no `chao_2`; isolado, sempre tem peça válida. Com 0 tentativas, a passada não roda.
5. **Detalhes de chão** (depois da última densidade com objetos e antes da conferência final): na `decoracao`, só em grama lisa sem nada nas outras camadas, fora da água e da faixa colada nela, do caminho, da proteção das saídas e dos pontos e da reserva dos carimbos. A chance é `densidade × ((1 − agrupamento) + agrupamento × 2 × ruído)`, com o ruído de valor na escala `escala`; nas vizinhas (de 4) do caminho ou de um bloco de material, é `densidadeBeira` (beiras mais trabalhadas). O tile sai da lista ponderada por hash. Se a conferência final da densidade pintar uma mancha de correção por cima de um detalhe, o detalhe sai.

### Formato de `acabamento`

| Campo | Valor |
| --- | --- |
| `blocosMaterial` | lista de nomes de blocos de `lpc-terreno-blocos.json`, transparentes e sem `colide` |
| `pisosDuros` | lista de `{ "nome", "tiles": [[id, ...], ...] }`, com o padrão retangular de ids locais do `lpc-terreno` (sem `colide`) |
| `detalhes.tiles` | lista de `{ "tile": id local do lpc-terreno, "peso": 1 a 1000 }`, com pelo menos 1 item; o tile não pode ter `colide` |
| `detalhes.densidade`, `detalhes.densidadeBeira`, `detalhes.agrupamento` | números de 0 a 1 |
| `detalhes.escala` | número maior que zero, em tiles |
| `manchasFloridas.tentativas` | inteiro de 0 a 100000 (0 desliga) |
| `manchasFloridas.larguraMin`, `larguraMax`, `alturaMin`, `alturaMax` | inteiros de 3 a 32, com o máximo maior ou igual ao mínimo |
| `bordaClareira.largura` | inteiro de 0 a 32 (0 desliga) |
| `bordaClareira.densidade` | número de 0 a 1 |
| `composicao.objetos` | lista de `{ "objeto", "peso" }`, com as mesmas regras das listas de vegetação (objeto do catálogo, `licencaConferida: true`, na grade, com `base` e `colide` na base) |
| `composicao.porCarimbo` | inteiro de 0 a 32 |
| `composicao.carimbos` | lista de nomes de carimbo (minúsculas, algarismos e hífen) |

Recusas com código 2, citando o arquivo e o campo (por exemplo `acabamento.detalhes.tiles[0].tile`): campo faltando ou de outro tipo, número fora do intervalo, bloco que não existe ou que é opaco ou bloqueia, objeto que não existe, sem licença conferida ou fora da grade, tile fora do `tilecount` do `lpc-terreno.tsj` ou com `colide`, e `tentativas` maior que 0 sem o bloco `grama_florida`.

### Camadas, colisão e determinismo

- As passadas escrevem no `chao`, no `chao_2` e na `decoracao`, e os objetos da composição entram em `objetos` e `acima` como os da vegetação. Nenhuma escreve na `colisao`, e o `chao` só troca um tile por outro com o mesmo `colide`: a grade bloqueada só muda pelas bases dos objetos da composição e da vegetação.
- Tudo sai de `Noise.Hash` e `Noise.Fractal2D` com canais próprios (`0xE00` a `0x1300`): mesma semente, mesmos bytes.
- O `GeneratedZone` expõe `Details`, `FlowerPatches`, `ComposedObjects`, `ClearingBorder` e o `Finishing` usado, para os testes.

### Sombras: fora desta issue

Nem `lpc-terreno-blocos.json` nem `lpc-objetos.json` catalogam peças de sombra; o atlas LPC só cita um `shadow.png` no `lpc-tile-atlas-ATTRIBUTION.txt`, sem ids de tile. Catalogar essas peças é trabalho de arte (`área:arte`), fora da esteira. Decidido por delegação, a revisar.

## Releitura antes de gravar

O texto gerado é relido em memória com os mesmos componentes do servidor: `TmjZoneReader.Read(json, "data/zones/<id>.tmj")`, `ZoneTilesetLoader.LoadAll` e `ZoneCollision.Apply`. O caminho lógico é **sempre** `data/zones/<id>.tmj`, mesmo quando `--saida` aponta para outro lugar, para os `../tilesets/*.tsj` serem resolvidos dentro de `data/` (`ZoneAssets.ResolveRelativePath`); os arquivos dos tilesets são lidos sob a raiz informada. A grade combinada vê as bases dos objetos pelos `colide` dos tilesets listados no mapa. Depois o gerador confere de novo o alcance (sobre `ZoneMap.Points`) e que nenhum ponto está bloqueado ou dentro de uma saída. Só então grava o arquivo (UTF-8 sem BOM, quebra de linha LF).

## Determinismo

Mesma configuração e mesma semente geram exatamente os mesmos bytes, em Windows x64 e Mac ARM:

- nada de `System.Random`, de hash aleatório por processo nem de ordem de dicionário na saída; listas sempre na ordem do arquivo; a busca dos caminhos tem desempate fixo;
- gerador de números próprio (SplitMix64) e ruído de valor por hash inteiro da coordenada, da semente e de um canal por uso, com interpolação suave feita só com soma, subtração, multiplicação, divisão e `Math.Floor`; a única função além dessas é `Math.Sqrt` (distâncias na linha do rio e direção nos lagos e elipses), que o IEEE 754 exige com arredondamento correto e por isso dá o mesmo resultado em qualquer processador;
- limiares de cobertura (manchas, grama, areia) por ordenação dos valores do ruído;
- JSON escrito à mão, com as chaves em ordem fixa, como o `tools/gerar-zonas-rascunho.cs`.

## Limitações

- O penhasco usa arte provisória (o `cascalho_escuro`): o atlas não tem bloco de penhasco catalogado.
- Todos os platôs têm a mesma altura: não há dois níveis de relevo (nas Colinas, a torre fica no topo do platô principal, sem nível acima dele).
- Iluminação parcial: a luz ambiente vem do campo `luzAmbiente` da configuração (#151), uma cor só para a zona inteira (o formato não tem luz por área). Pontos `luz` continuam recusados. As fontes de luz vêm dos tiles com `luz` nos tilesets: a fogueira de `lpc-vila-decoracoes.tsj` (tile 776) ilumina desde a #148, onde quer que um carimbo a cole (no acampamento do Vau e nos braseiros do santuário da Orla).
- **Carimbos reais: rascunhos (2026-12-03).** `tools/carimbos/` tem 30 rascunhos gerados por script, com a propriedade `rascunho` = `true`, feitos de forma autônoma a pedido do dono (ele revisa no fim), mais os dois trechos de paliçada da #146, também rascunhos. Prévias, com a colisão em vermelho, em `docs/arte/imagens/carimbos/<nome>.png`. Os que usam `lpc-fazenda` (moinho, cerca caída, celeiro, lavoura, cemitério) são aceitos pelo gerador desde a #206, que pôs o `lpc-fazenda.tsj` na lista de `gerador.json` (`firstgid` 5153); o `moinho-abandonado` é colado num teste (`tests/Valdren.Tests/Geracao/carimbo-moinho.json`).

  | Zona | Carimbos |
  | --- | --- |
  | Vila de Tharn (#146) | `palicada-portao`, `praca`, `casa-madeira-1`, `casa-madeira-2`, `templo-doran`, `forja-olna`, `posto-capita`, `casa-tobias`, `mestre-dk`, `mestre-arqueiro`, `mestre-mago`, `mestre-healer`, `tendas-desbravadores`, `barracas-desbravadores`, `cais`; e os trechos de paliçada `palicada-trecho-horizontal` (8×2) e `palicada-trecho-vertical` (3×12), rascunhos da #146 |
  | Pastos do Moinho (#147) | `moinho-abandonado`, `cerca-caida`, `carroca-roubada`, `ponte-madeira-horizontal`, `ponte-madeira-vertical` |
  | Vau do Tharn (#148) | `ponte-quebrada`, `acampamento-brask` |
  | Colinas do Vigia (#149) | `torre-ruina`, `rastros-culto`, `toca-lobos` |
  | Granjas Queimadas (#150) | `granja-queimada`, `celeiro-queimado`, `espantalho-lavoura`, `cemiterio`; e também o `cerca-caida` |
  | Orla da Mata (#151) | `santuario-arauto` |

  Ainda faltam peças sem arte catalogada: o penhasco dos platôs (o topo segue com `cascalho_escuro`), ossos para os rastros do culto e raízes ou troncos caídos para a mata.
- **Pontes.** O `ponte_madeira` do catálogo (arco, em `y = 528`) não está na grade de 32 px e não vira tiles. Os rascunhos de ponte usam as tábuas de cais do `lpc-terreno.png` (tabuleiro 589/621/653 e 656-658, guarda-corpos 590/622/654 e 624-626), que estão na grade. Desde a #147 os Pastos do Moinho citam os dois em `pontes` (`ponte-madeira-vertical` e `ponte-madeira-horizontal`, `vao` 6), e a estrada cruza o riacho pela vertical; o tabuleiro ainda parece deque e a vertical só tem 2 tiles de passagem. As outras zonas não citam pontes: onde o caminho cruza água, o gerador abre um vau de `areia` e avisa na saída padrão.
- **Objetos fora da grade de 32 px não são usados**: `pinheiro_tronco`, `arbusto_grande`, `pedra_grande`, `porta_madeira`, `ponte_madeira` e `parede_tijolo` (região em `y = 528`). Nem os com `licencaConferida: false`. Para o gerador usá-los, é preciso recortar ou recatalogar na grade (tarefa de arte, ver `docs/arte/objetos-do-mundo.md`).
- A Vila de Tharn vem do gerador desde a #146 (traçado em `docs/design/2026-12-03-valores-provisorios-vila-de-tharn-v2.md`), os Pastos do Moinho desde a #147 (traçado em `docs/design/2026-12-03-valores-provisorios-pastos-do-moinho-v2.md`) e o Vau do Tharn desde a #148 (traçado em `docs/design/2026-12-03-valores-provisorios-vau-do-tharn-v2.md`), as Colinas do Vigia desde a #149 (traçado em `docs/design/2026-12-03-valores-provisorios-colinas-do-vigia-v2.md`), a Orla da Mata desde a #151 (traçado em `docs/design/2026-12-03-valores-provisorios-orla-da-mata-v2.md`) e as Granjas Queimadas desde a #150 (traçado em `docs/design/2026-12-03-valores-provisorios-granjas-queimadas-v2.md`). As seis zonas dos Campos vêm do gerador; o `tools/gerar-zonas-rascunho.cs` só grava o tileset provisório (`data/tilesets/provisorio.png` e `provisorio.tsj`), que nenhuma zona usa mais e que fica para os testes.
