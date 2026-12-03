# Valores provisórios do Vau do Tharn (gerador v2)

Data: 2026-12-03

Status: **proposta provisória, a revisar pelo Lucas**. Os valores entraram com a issue #148. Quase tudo aqui é disposição de mapa: semente, rio, travessias, posição dos carimbos, das saídas e dos pontos. Fica gravado em `data/geracao/zonas/vau-do-tharn.json`, com `"provisorio": true`, e o gerador v2 o transforma em `data/zones/vau-do-tharn.tmj`:

```
dotnet run --project tools/Valdren.ZoneGen -- <raiz do repositório> vau-do-tharn
```

Para trocar um valor, edite a configuração e rode o gerador de novo. Os outros dois valores ficam em outros arquivos, também provisórios: a perseguição do Brask, em `data/monsters.json`, e a luz da fogueira, em `data/tilesets/lpc-vila-decoracoes.tsj`.

Este traçado substitui o de `docs/design/2026-12-02-valores-provisorios-vau-do-tharn.md`. Os ids, as quantidades, os raios e os níveis dos pontos continuam os de lá. Coordenadas em tiles, com (0, 0) no canto superior esquerdo; o retângulo de um carimbo vai do canto (x, y) até (x + largura − 1, y + altura − 1).

## O que é decidido e não muda aqui

- Zona 2 dos Campos de Tharn, níveis 3 a 5: rio largo, ponte quebrada, vau raso e o acampamento dos saqueadores, com Brask, o Meio-Nome (nível 5) como chefe (`docs/design/2026-12-01-regiao-campos-de-tharn.md`).
- Zona de 96×96 tiles (#137), feita pelo gerador v2. O Vau **não** é zona segura: o `.tmj` não tem `segura`.
- Os rascunhos `ponte-quebrada` e `acampamento-brask` de `tools/carimbos/` são usados como estão (decisão do dono na issue). `tenda` e `cerca_madeira` do Atlas2 seguem sem uso, e nenhum carimbo usa `lpc-fazenda` (depende da #206).
- As três saídas mantêm os nomes e as zonas de destino. Os pontos mantêm os nomes, tipos, ids, quantidades, raios, níveis e reaparecimentos.

## Valores

| Valor | Proposta | Motivo |
| --- | --- | --- |
| Semente | `148` | Só precisa ser fixa para o mapa sair sempre igual. |
| Rio | um `rio` com os pontos `[[-4, 56], [30, 58], [52, 56], [58, 62], [58, 76], [64, 82], [100, 84]]`, `larguraMin` 8, `larguraMax` 11 | "Rio largo": o padrão do gerador é 4 a 8. O rio atravessa a zona de oeste a leste em S. O trecho de norte a sul, em x ≈ 58 (fileiras 62 a 76), recebe a ponte, que é horizontal no carimbo. |
| Vau raso | `travessias`: ponto (22, 58), `largura` 8 | Passagem principal, larga para grupo, perto da saída das Colinas, como no rascunho. É por ela que passa o caminho gerado da saída sul até a saída das Colinas. |
| Baixio | `travessias`: ponto (86, 84), `largura` 3 | Segunda passagem, estreita, perto do lado das Granjas. Mantém as duas rotas do rascunho; lá era o tronco caído, que não tem arte. |
| Ponte quebrada | carimbo `ponte-quebrada` (8×5) em (54, 66), com `"sobreAgua": true` | Fica sobre o trecho de norte a sul do rio, à vista de quem vem dos Pastos. O vão de 2 tiles (colunas 57 e 58) é água e bloqueia. A cabeceira oeste encosta na margem oeste: a proteção do ponto `ponte-do-tharn` tira a água entre ela e a margem. Conforme a largura do rio no trecho, a cabeceira leste pode ficar na água. |
| Acampamento | carimbo `acampamento-brask` (16×13) em (64, 38), retângulo de (64, 38) a (79, 50) | Na margem norte, de frente para a ponte. O portão (colunas 70 a 73, fileira 50) abre para o sul. Tudo fica na faixa das fileiras 32 a 63, fora das áreas de interesse das chegadas. |
| Saídas | `saida_sul` em (60, 94), 8×2, para `pastos-do-moinho`, destino (79, 4); `saida_colinas` em (12, 0), 8×2, para `colinas-do-vigia`, destino (87, 91) desde a #149 (antes (120, 155)); `saida_granjas` em (76, 0), 8×2, para `granjas-queimadas`, destino (40, 91) desde a #150 (antes (40, 155)) | Mesmos nomes, larguras, lados e destinos de antes. A saída sul fica fora do meio, para sobrar margem sul do rio fora da área de interesse da chegada. Pastos, Colinas e Granjas continuam no rascunho de 160×160, então as chegadas nelas não mudam. Desde a #149 as Colinas vêm do gerador v2 (96×96, `2026-12-03-valores-provisorios-colinas-do-vigia-v2.md`), e a chegada nelas vinda do Vau passou para (87, 91). Desde a #150 as Granjas também vêm do gerador v2 (96×96, `2026-12-03-valores-provisorios-granjas-queimadas-v2.md`), e a chegada nelas vinda do Vau passou para (40, 91). |
| Chegadas no Vau | dos Pastos em (63, 91); das Colinas em (15, 4); das Granjas em (79, 4) | Cada uma 3 tiles para dentro da saída correspondente, como as de antes. Ficam gravadas nos destinos das saídas das zonas vizinhas: a das Granjas, desde a #150, na `saida_sul` de `data/geracao/zonas/granjas-queimadas.json`; a das Colinas, desde a #149, em `data/geracao/zonas/colinas-do-vigia.json`; a dos Pastos, desde a #147, na `saida_norte` de `data/geracao/zonas/pastos-do-moinho.json`. |
| Brask | `brask` em (71, 44), o tile (7, 6) do carimbo, na entrada da tenda grande; raio 0, nível 5 | O lugar do chefe pedido na issue, num tile livre da `colisao` do carimbo. |
| Perseguição do Brask | `chaseRadiusTiles` 6 (era 8); percepção 5 sem mudar | A partir do tile (7, 6) do carimbo, o quadrado de raio 6 vai das fileiras 0 a 12 e das colunas 1 a 13. Cabe no carimbo, então o Brask não sai do acampamento; com 8, sairia pelo portão. Fica igual ao 6 do Guardião de pedra, e a regra "persegue mais que o Guardião" passa a valer só para os monstros comuns. |
| Pontos dentro do acampamento | `arqueiros_dentro_oeste` em (66, 45), tile (2, 7) do carimbo; `arqueiros_dentro_leste` em (77, 45), tile (13, 7); `saqueadores_dentro` em (72, 47), tile (8, 9) | Tiles livres do pátio, nas fileiras 7 a 10 do carimbo. Os raios são os de antes; o servidor ignora tiles bloqueados no surgimento. |
| Pontos fora do acampamento | `javalis_vau_sul` (16, 72); `javalis_ponte_sul` (12, 84); `javalis_vau_norte` (24, 42); `javalis_ponte_norte` (88, 58); `saqueadores_portao` (72, 56); `arqueiro_portao` (66, 58); `saqueadores_oeste` (42, 40); `saqueadores_leste` (88, 44); `saqueadores_norte` (40, 20); `arqueiros_norte` (56, 40) | Segue a regra da área de interesse das chegadas, a mesma do rascunho, num mapa menor. Com setores de 16 tiles, a área de vagar (raio + 3) fica: na margem norte, nas fileiras 32 a 63, ou nas colunas 32 a 47 acima delas; na margem sul, só a oeste da coluna 32 ou a leste da 79. Os nomes ficam mesmo onde a posição não bate mais: os dois javalis do sul ficam a oeste, perto do vau, porque a margem sul a leste não cabe a área de vagar. O javali "da ponte" do norte fica na margem leste, ao norte do baixio. Os do portão ficam na frente do portão. |
| `ponte-do-tharn` | ponto `local` em (51, 68), raio 2 | Na margem oeste, a 3 tiles da cabeceira oeste da ponte e fora da reserva do carimbo (retângulo mais 1 tile), para receber caminho. A proteção de 3 tiles do ponto tira a água até a cabeceira. |
| Juncos | os 4 `coleta` `junco-do-vau` em (19, 53), (25, 53), (19, 62) e (25, 62), reaparecimento 30 s | Na areia do vau raso ou a até 2 tiles dela, como no rascunho. |
| `acampamento-do-vau` | ponto `local` em (61, 52), raio 3 | Fora da paliçada, perto do canto sudoeste do carimbo, a 3 tiles do retângulo e fora da reserva, para receber caminho. |
| Clareiras | nenhuma | A proteção de 3 tiles do gerador já deixa livre a área de surgimento de todos os pontos de monstro de fora do acampamento: os raios vão até 3. |
| Luz da fogueira | tile 776 de `lpc-vila-decoracoes.tsj` (coluna 8, fileira 48 do atlas): `luz` `#ffffb45a`, `luz_raio` 3 | Mesma cor e raio da chama da tocha (#143). As duas fogueiras do acampamento ficam nos tiles (4, 8) e (11, 8) do carimbo, com GID 2313 no carimbo, cuja primeira GID do tileset é 1537. A ponta da chama (tile 760, fileira 7) não ganhou `luz`, para cada fogueira dar uma luz só. |

## Quem mais usa o tile da fogueira

O tile 776 de `lpc-vila-decoracoes.tsj` também aparece nos carimbos abaixo. Todos passam a iluminar onde forem colados, e a cor e o raio são os mesmos, porque é a mesma fogueira.

| Onde | Uso |
| --- | --- |
| `tools/carimbos/acampamento-brask.tmj` | 2 fogueiras (o Vau) |
| `tools/carimbos/forja-olna.tmj` | 1 tile |
| `tools/carimbos/santuario-arauto.tmj` | 2 braseiros, nas células (3, 3) e (8, 3) do carimbo: a Orla da Mata passa a ter 2 luzes de fogueira desde a #151 (`OrlaDaMataZoneTests.Shrine_BraziersAreLights`) |
| `tools/carimbos/tendas-desbravadores.tmj` | 1 tile |
| `data/zones/vila-de-tharn.tmj` (primeira GID 3585, GID 4361) | 2 tiles, os da `forja-olna` e das `tendas-desbravadores`: a Vila passa a ter 2 luzes de fogueira. Nenhum teste da Vila conta luzes. |

## O que conferir no Tiled ou no cliente

- O rio largo em S, o vau raso (areia larga perto das Colinas) e o baixio (areia estreita perto das Granjas).
- A ponte quebrada sobre a água, com o vão no meio e a cabeceira oeste na margem.
- O acampamento na margem norte, com o portão para o sul e as duas fogueiras acesas.
- Os pontos dentro e fora do acampamento.

## Limitações de arte

- Os carimbos ainda são rascunhos (`rascunho` = `true`).
- Conforme a largura do rio no trecho, a cabeceira leste da ponte pode cair na água. A oeste encosta na margem, pela proteção do ponto `ponte-do-tharn`.
- A ponte não tem margem de areia em volta: a reserva do carimbo não recebe areia.
- `tenda` e `cerca_madeira` do Atlas2 seguem sem uso.
- A Vila passa a iluminar nas duas fogueiras que já tinha.
