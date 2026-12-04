# Valores provisórios da Vila de Tharn (gerador v2)

> **Desde a #224 (2026-12-04), a Vila é feita à mão** sobre esta base do gerador, como cena de referência. O arquivo `data/zones/vila-de-tharn.tmj` tem a marca `ajustada_a_mao = true`, e o gerador se recusa a sobrescrevê-lo. Os pontos, as saídas, a paliçada, o rio e o cais desta configuração continuam valendo. O miolo da paliçada foi refeito com praça de pedra e poço, ruas de pedra até as duas saídas, mercado em deque, casas coladas, hortas cercadas e árvores dentro e fora, com transição em todas as divisas. O roteiro, a montagem e as prévias de antes e depois estão em `docs/arte/2026-12-04-vila-de-tharn-feita-a-mao.md`.

Data: 2026-12-03

Status: **proposta provisória, a revisar pelo Lucas**. Entraram com a issue #146. Tudo aqui é disposição de mapa (semente, rio, posição dos carimbos e dos pontos, contorno da paliçada), gravada em `data/geracao/zonas/vila-de-tharn.json` (com `"provisorio": true`) e transformada em `data/zones/vila-de-tharn.tmj` pelo gerador v2:

```
dotnet run --project tools/Valdren.ZoneGen -- <raiz do repositório> vila-de-tharn
```

Trocar qualquer valor é editar a configuração e rodar o gerador de novo. Substitui o traçado da Vila de `docs/design/2026-12-02-valores-provisorios-vila-e-pastos.md` (o dos Pastos continua lá). Coordenadas em tiles, com (0, 0) no canto superior esquerdo; o retângulo de um carimbo vai do canto (x, y) até (x + largura − 1, y + altura − 1).

## O que é decidido e não muda aqui

- Zona de 96×96 tiles (#137), feita pelo gerador v2 com os carimbos de `tools/carimbos/` (decisão do dono na issue: os rascunhos são usados como estão).
- A Vila é zona segura (`segura = true`), sem monstros, com o renascimento e os nove NPCs (`docs/design/2026-12-01-regiao-campos-de-tharn.md`, seção 3).
- Os pontos mantêm nomes, tipos e ids; a única saída continua `saida_norte`, para os Pastos do Moinho, chegando em (47, 91) desde a #147 (antes (79, 155), no rascunho de 160×160).
- Nenhum carimbo com `lpc-fazenda` (depende da #206).

## Valores

| Valor | Proposta | Motivo |
| --- | --- | --- |
| Semente | `146` | Só precisa ser fixa para o mapa sair sempre igual. |
| Saída norte | `saida_norte` em (46, 0), 4×1, para `pastos-do-moinho`, destino (47, 91) | Mesmo nome e largura de antes, centrada no mapa novo. O destino passou de (79, 155) para (47, 91) com os Pastos do gerador v2 (#147): 4 tiles ao norte da `saida_sul` deles (ver `2026-12-03-valores-provisorios-pastos-do-moinho-v2.md`). |
| Chegada vinda dos Pastos | (47, 3), destino da `saida_sul` dos Pastos, gravado em `data/geracao/zonas/pastos-do-moinho.json` desde a #147 | Logo ao sul da saída, no caminho de terra; antes era (79, 4). |
| Rio | `rio` com os pontos (8, −4), (8, 40), (10, 60), (−4, 72), larguras padrão de `terreno.json` | Desce pela borda oeste e sai por ela, com uma curva que deixa água ao norte da margem sul, que é o lado da água do `cais`. |
| Paliçada (contorno) | de (20, 12) a (75, 64): estacas na coluna 21 (oeste) e 74 (leste), trechos horizontais nas fileiras 12–13 (norte) e 62–63 (sul) | Vila pequena e fechada; o acampamento e o cais ficam do lado de fora. |
| Trechos do norte | `palicada-trecho-horizontal` em x = 21, 29, 37 e 51, 59, 67 (y = 12) | Seis trechos de 8 tiles; o vão de 6 tiles (colunas 45 a 50) é o portão principal, alinhado com a saída. |
| Portão principal | vão das colunas 45 a 50, fileiras 12–13 | O caminho gerado não entra em área de carimbo: com 1 tile de reserva de cada lado, sobram as colunas 46 a 49 para o caminho de até 3 tiles. |
| Trechos do oeste e do leste | `palicada-trecho-vertical` em x = 20 e x = 73, com y = 14, 26, 38 e 50 | Quatro trechos de 12 tiles de cada lado, das fileiras 14 a 61. |
| Trechos do sul | `palicada-trecho-horizontal` em x = 21, 29 e 51, 59, 67 (y = 62); `palicada-portao` em (37, 62) | Cinco trechos e o portão dos fundos (abertura nas colunas 42 a 45), que leva ao acampamento. |
| Tamanho dos trechos | horizontal 8×2; vertical 3×12, estaca na coluna do meio | O lado norte (6 × 8 + 6 de vão = 54) e o sul (14 do portão + 5 × 8 = 54) fecham com a mesma largura. A altura do horizontal ficou em 2, e não 3 como o `palicada-portao`: com a fileira de grama, o canto norte ficava com um tile aberto entre o poste e a estaca do trecho vertical; sem ela, a estaca começa logo abaixo do poste. |
| Templo | `templo-doran` em (27, 15); `doran` em (31, 21), na frente da porta; `renascimento` em (31, 23), no adro | Noroeste, dentro da paliçada; renascimento a 2 tiles do Doran, perto da porta, como prevê a nota do carimbo. |
| Posto da Capitã | `posto-capita` em (53, 15); `mareth` em (56, 21), na frente da porta | Nordeste, logo depois do portão principal. |
| Praça | `praca` em (41, 26); `quadro` em (46, 31), na frente do quadro de avisos (tile 87 de `lpc-vila-decoracoes`); `entrada` em (46, 37) | No centro. A entrada fica 2 tiles ao sul da abertura sul da praça, fora da área reservada: ponto dentro da reserva não recebe caminho, e sem a entrada fora dela o caminho de terra até o portão não seria gerado. |
| Casas | `casa-madeira-1` em (24, 28); `casa-madeira-2` em (66, 37) | Perto das bordas oeste e leste, sem tapar os caminhos. |
| Forja | `forja-olna` em (63, 27); `olna` em (66, 31), ao lado da bigorna | Leste, como no rascunho. |
| Mestres | `mestre-dk` em (26, 48), `mestre-arqueiro` em (35, 48), `mestre-mago` em (51, 48), `mestre-healer` em (59, 48); `bram` (29, 50), `kaela` (38, 50), `velmor` (53, 50), `ilsa` (61, 51), na terra de cada um | Fileira no sul, dentro da paliçada, como o pátio dos mestres do rascunho. |
| Casa do Tobias | `casa-tobias` em (66, 52); `tobias` em (68, 58), na frente da porta | Canto sudeste, longe da estrada. |
| Tendas e barracas | `tendas-desbravadores` em (26, 68); `barracas-desbravadores` em (52, 68) | Fora da paliçada, ao sul, dos dois lados do portão dos fundos: "mais gente chegando do que a vila comporta". |
| Cais | `cais` em (2, 70) | Na margem sul da curva do rio, fora da paliçada, a sudoeste. |
| `clareiras` | nenhuma | A vegetação de campo não fechou nenhuma passagem e o teste de densidade passa sem elas. |

## Limitações (arte em rascunho)

- Paliçada baixa: os tiles 232/233/248/249 de `lpc-vila-cercas` têm 2 tiles de altura.
- Trecho vertical: o tile 219 de `lpc-vila-cercas` (indicado pelo dono) é um mourão fino, não uma estaca de paliçada.
- Cais: a reserva de 1 tile do carimbo deixa uma faixa de grama entre a água desenhada no cais e a água do rio.
- Todos os carimbos da Vila continuam rascunhos (`rascunho = true`) e podem ser ajustados no Tiled sem mudar esta configuração, desde que o tamanho se mantenha.

## Arquivos fora do plano

- `tests/Valdren.Tests/ZoneCollisionTests.cs`: o teste `RealZones_KeepTheirCollisionGrid` passou a pular as zonas que não usam só o tileset provisório (`../tilesets/provisorio.tsj`). Foi necessário porque a Vila, gerada pelo gerador v2, passou a usar os tilesets LPC, em que a água e as bases dos objetos têm `colide`; a grade combinada dela deixa de ser igual à camada `colisao` pintada, que é o que esse teste exige das zonas do rascunho. A colisão da Vila continua coberta em `VilaDeTharnZoneTests`: a grade combinada (`LoadCombined`), a paliçada fechada e o alcance dos pontos a partir da entrada.
