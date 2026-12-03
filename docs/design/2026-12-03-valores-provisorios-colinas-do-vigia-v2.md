# Valores provisórios das Colinas do Vigia (gerador v2)

Data: 2026-12-03

Status: **proposta provisória, a revisar pelo Lucas**. Os valores entraram com a issue #149. Tudo aqui é disposição de mapa: semente, manchas, platôs e rampas, posição dos carimbos, das saídas, dos pontos e das clareiras. Fica gravado em `data/geracao/zonas/colinas-do-vigia.json`, com `"provisorio": true`, e o gerador v2 o transforma em `data/zones/colinas-do-vigia.tmj`:

```
dotnet run --project tools/Valdren.ZoneGen -- <raiz do repositório> colinas-do-vigia
```

Para trocar um valor, edite a configuração e rode o gerador de novo.

Este traçado substitui o de `docs/design/2026-12-02-valores-provisorios-colinas-do-vigia.md`. Os ids, as quantidades, os raios, os níveis e os reaparecimentos dos pontos continuam os de lá. Coordenadas em tiles, com (0, 0) no canto superior esquerdo; o retângulo de um carimbo vai do canto (x, y) até (x + largura − 1, y + altura − 1).

## O que é decidido e não muda aqui

- Zona 3 dos Campos de Tharn, níveis 5 a 7: colinas pedregosas, ruína de uma torre de vigia do antigo reino, lobos e rastros do culto (`docs/design/2026-12-01-regiao-campos-de-tharn.md`). O ato 3 começa na torre.
- Zona de 96×96 tiles (#137), feita pelo gerador v2. As Colinas **não** são zona segura: o `.tmj` não tem `segura`.
- Os rascunhos `torre-ruina`, `rastros-culto` e `toca-lobos` de `tools/carimbos/` são usados como estão (decisão do dono na issue, 2026-12-03). Nenhum carimbo usa `lpc-fazenda` (depende da #206).
- As três saídas mantêm os nomes e as zonas de destino. Os 14 pontos mantêm os nomes, tipos, ids, quantidades, raios, níveis e reaparecimentos.

## Valores

| Valor | Proposta | Motivo |
| --- | --- | --- |
| Semente | `149` | Só precisa ser fixa para o mapa sair sempre igual. |
| Manchas | `terra` (escala 10, cobertura 0,06), `terra_escura` (escala 9, cobertura 0,06), `grama_florida` (escala 12, cobertura 0,06); sem `cascalho_escuro` | O `cascalho_escuro` é o topo dos platôs; tirá-lo das manchas evita confundir chão solto com platô. |
| Platô da torre (principal, `platos[0]`) | retângulo x 10–41, y 34–61 (32×28); rampas `leste` na fileira 48 e `sul` na coluna 24 | Platô grande a oeste, fora da área de interesse das chegadas, com duas subidas, como as duas rampas da elevação do rascunho. |
| Platô norte (`platos[1]`) | retângulo x 18–34, y 8–26 (17×19); rampa `sul` no meio do lado | Fecha o corredor entre ele e o platô da torre (fileiras 27 a 33). |
| Platô sudoeste (`platos[2]`) | retângulo x 4–24, y 66–80 (21×15); rampa `norte` no meio do lado | Um dos lados da toca dos lobos. Ficou 2 tiles mais largo que a proposta do plano (x 4–22), para a borda ficar a até 6 tiles da toca. |
| Platô sudeste (`platos[3]`) | retângulo x 38–60, y 68–80 (23×13); rampa `oeste` no meio do lado | O outro lado da toca. Começa 2 tiles mais a oeste que a proposta do plano (x 40), pelo mesmo motivo. Entre os dois fica o corredor da toca (x 25–37). |
| Saídas | `saida_sul` em (84, 94), 8×2, para `vau-do-tharn`, destino (15, 4); `saida_granjas` em (94, 44), 2×8, para `granjas-queimadas`, destino (4, 80); `saida_orla` em (84, 0), 8×2, para `orla-da-mata`, destino (15, 91) desde a #151 (antes (40, 155), na Orla de 160×160) | Mesmos nomes, larguras, lados e destinos de antes (o da Orla mudou com a Orla do gerador v2, `docs/design/2026-12-03-valores-provisorios-orla-da-mata-v2.md`). As três ficam no setor de coluna 5 (x ≥ 80), para a área de interesse das chegadas ocupar só a faixa leste (x 64–95) e deixar x 0–63 para os monstros. |
| Chegadas nas Colinas | do Vau em (87, 91); das Granjas em (91, 47); da Orla em (87, 4) | 3 tiles para dentro da saída de volta, na frente dela. Gravadas em `data/geracao/zonas/vau-do-tharn.json` (`saida_colinas`), em `data/geracao/zonas/orla-da-mata.json` (`saida_colinas`, desde a #151) e em `data/geracao/zonas/granjas-queimadas.json` (`saida_colinas`, desde a #150; antes nos destinos de `tools/gerar-zonas-rascunho.cs`). |
| Faixa leste | x 64–95 sem ponto de monstro | Corredor das chegadas entre as três saídas. |
| Carimbo `torre-ruina` (10×9) | canto em (21, 40), `"sobrePlato": true`; retângulo de (21, 40) a (30, 48) | No meio do platô principal, longe da borda. A porta abre ao sul, para a rampa sul. As pedras marcadas ficam nas células (3, 7) e (6, 7) do carimbo, em (24, 47) e (27, 47), e bloqueiam. |
| `local_torre` | `local` `torre-de-vigia`, raio 3, em (25, 44), a célula (4, 4) do carimbo | Na porta da torre, como no rascunho. O `WalkIntoLocal` começa em (25, 48), a célula (4, 8), e a coluna 4 das fileiras 4 a 8 do carimbo é livre. |
| `sinal_torre` | `coleta` `sinal-do-culto`, 30 s, em (26, 43), a célula (5, 3) | Dentro da torre, com o vizinho (26, 44) livre. |
| Carimbo `rastros-culto` (7×5) | canto em (29, 51), `"sobrePlato": true`; retângulo de (29, 51) a (35, 55) | No mesmo platô, a sudeste da torre (2 tiles entre os retângulos), perto dos acólitos. |
| Carimbo `toca-lobos` (7×5) | canto em (28, 70); retângulo de (28, 70) a (34, 74) | No corredor entre o platô sudoeste e o sudeste, logo abaixo da rampa sul do platô da torre: recanto entre as rochas. |
| Acólitos | `acolitos_torre_leste` (35, 45); `acolitos_torre_sul` (20, 54); `acolito_torre_norte` (16, 40) | No topo do platô da torre, em volta da ruína e dos rastros. O do sul subiu 1 tile e o do norte foi 1 tile para sudeste em relação à proposta do plano ((20, 55) e (15, 39)), para a área de surgimento e a proteção ficarem longe da borda irregular. |
| `insignia_rampa_sul` | `coleta` `insignia-do-vigia`, 30 s, em (24, 65) | Ao pé da rampa sul, como no rascunho, fora da reserva da toca. |
| Lobos (níveis subindo do sul para o norte) | `lobos_sul_oeste` (10, 88); `lobos_sul_centro` (32, 83), ao lado da toca; `lobos_sudeste` (56, 88); `lobos_meio_norte` (54, 34); `lobos_meio_leste` (54, 58); `lobos_norte_oeste` (9, 16); `lobos_norte_centro` (44, 18); `lobos_nordeste` (57, 9) | Todos em x ≤ 57 (vagar até x 63), dentro da grade e fora dos platôs. Alguns andaram 1 ou 2 tiles em relação à proposta do plano, para a área de vagar caber na grade e longe dos platôs. Os nomes ficam mesmo onde a posição não bate mais com eles (por exemplo, `lobos_meio_norte` fica abaixo de `lobos_norte_centro`, e `lobos_meio_leste` fica no meio, não no leste). |
| Clareiras | quadrados de 9×9 centrados em cada ponto de lobo (raio + 1); a faixa do platô da torre entre a ruína e a rampa sul (x 22–27, y 49–62); a frente de cada saída (8×6 ou 6×8) | A proteção do gerador cobre só 3 tiles; evita árvore na área de surgimento, no caminho da rampa sul e na chegada. |
| Vegetação | a de `terreno.json` (sem campo `vegetacao` na configuração) | Árvores e arbustos esparsos combinam com colinas; trocar depois é editar a configuração. |

## O que conferir no Tiled ou no cliente

- Os quatro platôs, a borda bloqueada e as rampas (duas no platô da torre, uma em cada um dos outros).
- Os corredores entre os platôs e os becos onde eles encostam na floresta da borda.
- A torre no topo do platô principal, sem fosso em volta, com a porta ao sul e as pedras marcadas.
- Os rastros do culto no mesmo platô, a sudeste da torre.
- A toca dos lobos no corredor entre os platôs do sul.
- As três saídas e as chegadas na frente delas.

## Limitações de arte

- O topo dos platôs segue com `cascalho_escuro`: não há penhasco catalogado.
- Os rastros do culto ficam sem ossos (sem arte catalogada).
- Os carimbos ainda são rascunhos (`rascunho` = `true`).
- Todos os platôs têm a mesma altura: a torre fica no topo do platô principal, sem nível acima dele.
- Nenhum tile dos carimbos destas Colinas tem `luz`: não há fogueira acesa.
- Os nomes de alguns pontos não batem mais com a posição.
