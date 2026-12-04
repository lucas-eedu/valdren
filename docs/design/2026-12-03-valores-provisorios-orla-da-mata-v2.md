# Valores provisórios da Orla da Mata (gerador v2)

Data: 2026-12-03

Status: **proposta provisória, a revisar pelo Lucas**. Os valores entraram com a issue #151. Tudo aqui é disposição de mapa e clima: semente, luz ambiente, manchas, vegetação, florestas, clareiras, posição do carimbo, das saídas e dos pontos. Fica gravado em `data/geracao/zonas/orla-da-mata.json`, com `"provisorio": true`, e o gerador v2 o transforma em `data/zones/orla-da-mata.tmj`:

```
dotnet run --project tools/Valdren.ZoneGen -- <raiz do repositório> orla-da-mata
```

Para trocar um valor, edite a configuração e rode o gerador de novo.

Este traçado substitui o de `docs/design/2026-12-02-valores-provisorios-orla-da-mata.md`. Os ids, as quantidades, os raios e os níveis dos pontos continuam os de lá. Coordenadas em tiles, com (0, 0) no canto superior esquerdo; o retângulo de um carimbo vai do canto (x, y) até (x + largura − 1, y + altura − 1).

## O que é decidido e não muda aqui

- Zona 5 dos Campos de Tharn, níveis 8 a 10: começo do Bosque de Ysmer, mata fechando, um santuário escondido, culto, o Arauto Cinzento (chefe da região, nível 10, grupo de 2 a 4) e a saída para o Bosque de Ysmer (`docs/design/2026-12-01-regiao-campos-de-tharn.md`).
- Zona de 96×96 tiles (#137), feita pelo gerador v2. A Orla **não** é zona segura: o `.tmj` não tem `segura`.
- O rascunho `santuario-arauto` de `tools/carimbos/` é usado como está, e o chão de mata usa o bloco `mata_escura` (decisão do dono na issue, 2026-12-03). Nenhum carimbo usa `lpc-fazenda` (depende da #206).
- As três saídas mantêm os nomes e as zonas de destino; só a do Bosque é reservada. Desde a #239 há uma quarta, `saida_pedreira`, na borda leste, para a Pedreira Velha (ver `docs/design/2026-12-04-valores-provisorios-pontos-de-caca.md`). Os 14 pontos mantêm os nomes, tipos, ids, quantidades, raios e níveis. Nenhum número de `data/monsters.json` muda.

## Gerador

A Orla é a primeira zona com luz ambiente gravada pelo gerador. Para isso a configuração ganhou o campo opcional `luzAmbiente` (cor do Tiled, `#RRGGBB` ou `#AARRGGBB`), gravado como a propriedade de mapa `luz_ambiente` do tipo `color`, entre `gerador` e `provisorio`. Sem o campo nada muda: a Vila e o Vau saem com os mesmos bytes, e as Colinas mudam só no destino da `saida_orla`. Detalhes em `docs/tecnico/2026-12-03-gerador-de-zonas.md`.

## Valores

| Valor | Proposta | Motivo |
| --- | --- | --- |
| Semente | `151` | Só precisa ser fixa para o mapa sair sempre igual. |
| Luz ambiente | `luzAmbiente` `#ff5a6478` (RGB 90, 100, 120), luminância por volta de 0,39 | Azul-acinzentado de mata fechada, abaixo do limiar 0,5: a zona é escura e o jogador ganha a luz fraca (#143); os braseiros laranja do santuário se destacam. |
| Manchas | `mata_escura` (escala 14, cobertura 0,45), `terra` (escala 10, cobertura 0,04), `grama_florida` (escala 12, cobertura 0,03); sem `cascalho_escuro` | Chão de mata escura em boa parte da zona (o teste exige pelo menos 15% das células fora do santuário com `mata_escura` no `chao_2`, e passa); o `cascalho_escuro` fica só no clarão do santuário. |
| Vegetação | `bordaFloresta` 6, `densidadeFloresta` 0,5, `densidadeCampo` 0,05; `objetosFloresta`: `carvalho` 3, `arvore_pequena` 3, `arbusto_grande_2` 2, `tronco_cortado` 1; `objetosCampo`: `arvore_pequena` 3, `arbusto_grande_2` 3, `carvalho` 1, `tronco_cortado` 2 | Mata mais fechada que o padrão (0,35 e 0,015), com arbustos e tocos. Sem `pinheiro_copa` (sem base) e sem objetos fora da grade de 32 px. |
| Florestas (mata fechando de sul para norte) | norte: retângulo x 0–95, y 0–31; meio: elipses de centro (10, 44) e raios 10×8, (48, 52) e 12×8, (86, 40) e 10×8; sul: nenhuma (só campo) | Campo ralo ao sul, manchas de floresta no meio e floresta fechada no norte. O teste confere que a fração de tiles bloqueados (fora do santuário, das saídas e da borda de 6 tiles) cresce: fileiras 64–89 < 32–63 < 6–31. |
| Saídas | `saida_colinas` em (12, 94), 8×2, para `colinas-do-vigia`, destino (87, 4); `saida_granjas` em (76, 94), 8×2, para `granjas-queimadas`, destino (40, 4); `saida_bosque` em (76, 0), 8×2, para `bosque-de-ysmer`, destino (47, 91), `"reservada": true` | Mesmos nomes, larguras e lados de antes; Colinas a sudoeste e Granjas a sudeste, como no mapa da região. A do Bosque fica a nordeste para o noroeste (x 0–47, y 0–31) ficar fora da área de interesse da chegada futura e livre para o santuário. O destino do Bosque passou de (80, 155), que não cabe numa zona de 96×96, para o meio da passagem sul de um Bosque de 96×96, 4 tiles para dentro, provisório até o Bosque existir. |
| Chegadas na Orla | das Colinas em (15, 91) (`saida_orla` de `data/geracao/zonas/colinas-do-vigia.json`); das Granjas em (79, 91) (`saida_orla` de `data/geracao/zonas/granjas-queimadas.json`, desde a #150; antes de `Draft.GranjasQueimadas()` em `tools/gerar-zonas-rascunho.cs`); futura, do Bosque, em (79, 4) | 3 tiles para dentro da saída de volta, na frente dela, como no Vau e nas Colinas. |
| Chegadas nas vizinhas | nas Colinas em (87, 4) e nas Granjas em (40, 4), as mesmas de antes | Só o destino da `saida_orla` das Colinas e das Granjas mudou. |
| Áreas de interesse das chegadas | x 0–31 e x 48–95 nas fileiras 64–95; x 48–95 nas fileiras 0–31 | Pela regra de 1 setor de 16 tiles. Os monstros ficam fora delas: livres a faixa y 32–63 inteira, x 32–47 no sul e x 0–47 no norte. |
| Carimbo `santuario-arauto` (12×11) | canto em (12, 10); retângulo de (12, 10) a (23, 20); reserva de (11, 9) a (24, 21) | Clareira no meio da floresta fechada do noroeste, fora de todas as áreas de interesse e a mais de 10 tiles de qualquer saída. Os braseiros (células (3, 3) e (8, 3), tiles (15, 13) e (20, 13)) bloqueiam e acendem (tile 776, `luz` `#FFB45A`, raio 3). |
| `arauto_cinzento` | (18, 16), a célula (6, 6) do carimbo, nível 10 | Centro do pátio de cascalho, de frente para o altar: o lugar dos mortos que ele levanta. Único ponto de monstro dentro do carimbo. |
| `local_santuario` | `local` `santuario-da-orla`, raio 2, em (17, 24) | Logo ao sul do carimbo, fora da reserva (que acaba na fileira 21), para o caminho chegar até ele. O `WalkIntoLocal` começa em (17, 27), e a coluna 17 das fileiras 24 a 27 é livre. |
| Guardiões | `guardiao_entrada_oeste` (13, 25) e `guardiao_entrada_leste` (22, 25), nível 10; `guardiao_anel_oeste` (7, 15) e `guardiao_anel_leste` (29, 15), nível 9; `guardiao_anel_sudoeste` (8, 28) e `guardiao_anel_sudeste` (28, 28), nível 8 | Em volta do santuário, a até 8 tiles dele; os dois de nível 10 na frente da entrada, a até 6 tiles do local. O vagar de 3 tiles fica livre, fora da reserva e dentro de x ≤ 47, y ≤ 31. |
| Acólitos | `acolitos_trilha_oeste` (20, 56), `acolitos_trilha_leste` (76, 56) e `acolitos_travessa_sul` (40, 76), nível 8; `acolitos_travessa_oeste` (34, 42) e `acolitos_travessa_leste` (62, 40), nível 9; `acolitos_trilha_norte` (40, 20), nível 10 | Nível subindo de sul para norte, como antes; todos nas faixas livres das áreas de interesse. |
| Clareiras | quadrados de 11×11 centrados em cada acólito (vagar de 4 tiles mais 1); quadrados de 9×9 (ou 9×8 no sul, para não passar da fileira 31) em volta de cada guardião (vagar de 3 mais 1); a frente de cada saída (8×6) | A proteção do gerador cobre só 3 tiles; sem as clareiras a mata fechada entraria na área de vagar. |
| Nomes dos pontos | os de antes, mesmo onde a posição não bate mais (por exemplo, `acolitos_trilha_leste` fica longe de uma trilha a leste, e os guardiões do "anel" não formam anel fechado) | Mantém os ids pedidos pela issue. |

## Divergências em relação ao plano

- Nenhuma no estado do `develop`: a #150 ainda não entrou, e as Granjas seguem saindo do script de rascunho. (Nota de 2026-12-03: a #150 entrou depois; as Granjas vêm do gerador v2, com a `saida_orla` no mesmo lugar e a mesma chegada (40, 4) vinda da Orla, ver `2026-12-03-valores-provisorios-granjas-queimadas-v2.md`.)
- O vagar do Arauto (raio 0 mais 3 tiles) cai sobre estátuas, a pedra e os braseiros do carimbo. O teste confere o vagar livre só para os pontos fora do santuário; o do Arauto fica dentro da grade, fora das saídas e fora das áreas de interesse, como os outros.
- Os textos de missão do ato 3 falam de "uma passagem estreita entre as árvores" a oeste e do "centro do santuário escondido". O santuário novo fica no noroeste, numa clareira, e se chega a ele pelas trilhas do gerador (2 a 3 tiles de largura), sem corredor exclusivo nem muro. Os textos não foram mudados; cabe ao Lucas decidir se mudam.

## O que conferir no Tiled ou no cliente

- A mata fechando de sul para norte: campo ralo perto das saídas do sul, manchas de floresta no meio e floresta fechada no norte.
- O chão de mata escura (`mata_escura`) em boa parte da zona.
- As trilhas de terra entre as saídas, os acólitos e o santuário.
- O santuário escondido na clareira do noroeste, com os dois braseiros acesos e a luz em volta deles.
- O escuro da zona inteira, com a luz fraca do jogador.
- A trilha seguindo mata adentro até a saída reservada do Bosque, a nordeste.
- As três saídas e as chegadas na frente delas (das Colinas em (15, 91), das Granjas em (79, 91)).

## Limitações de arte

- Raízes e troncos caídos não têm arte catalogada: a mata só tem tocos (`tronco_cortado`).
- Pinheiros fora de uso: `pinheiro_copa` não tem `base`, e `pinheiro_tronco` está fora da grade de 32 px.
- A luz ambiente é uma só para a zona inteira (o formato não tem luz por área): a parte sul, mais aberta, também fica escura.
- O carimbo `santuario-arauto` ainda é rascunho (`rascunho` = `true`).
- O santuário é menor que o do rascunho (12×11 contra o interior de 35×23 de antes).
- As trilhas têm a largura padrão do gerador (2 a 3 tiles), sem trilha mais estreita para a mata.
- Os nomes de alguns pontos não batem mais com a posição.
