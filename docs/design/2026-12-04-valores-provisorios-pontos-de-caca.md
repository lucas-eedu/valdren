# Valores provisórios dos pontos de caça (níveis 20 a 30)

Data: 2026-12-04

Status: **proposta provisória, a revisar pelo Lucas.** Valores, textos e escolhas da issue #239: os dois primeiros pontos de caça do grind de depois da cadeia principal, dentro do teto atual (nível 30). Os números ficam em `data/monsters.json` (os quatro monstros novos, com `drops`) e nas configurações do gerador `data/geracao/zonas/pedreira-velha.json` e `data/geracao/zonas/guarnicao-caida.json`, todos com `"provisorio": true`. Como funciona está em `docs/tecnico/monstros.md` (loot dos monstros), `docs/tecnico/grupo.md` (bônus de grupo da zona), `docs/tecnico/formato-de-zona.md` e `docs/tecnico/2026-12-03-gerador-de-zonas.md`.

## O que foi decidido e o que é proposta

- **Decidido por delegação** (2026-12-04, #239, **a revisar**): as escolhas abaixo.
- **Proposta** (2026-12-04, **a revisar**): os nomes das zonas e dos monstros, as posições, os níveis, os números dos monstros, os `drops` e os valores do bônus de grupo.

## Escolhas (decididas por delegação, 2026-12-04, #239, a revisar)

1. **Onde as zonas se ligam.** A Pedreira Velha se liga à Orla da Mata, a última zona de Tharn (níveis 8 a 10), por uma saída nova na borda leste da Orla. A Guarnição Caída se liga à Pedreira, e não direto a uma zona de Tharn: o grupo passa pelo top spot para chegar à zona difícil. É o mais simples porque mexe numa zona só de Tharn, e a borda leste da Orla é a única sem monstros na área de interesse da chegada nova. As duas zonas formam um ramal sem volta, como a Vila. As outras opções eram ligar a Guarnição também às Granjas (a chegada cairia na área de interesse dos mortos e saqueadores do leste) ou usar a saída reservada do Bosque de Ysmer, que é da região seguinte e continua reservada.
2. **Tabela de loot por monstro.** Até aqui o loot de monstro eram as quedas de item de missão e, desde a #237, o ouro do abate. Sem tabela, "loot maior para grupo" não tem o que aumentar. Entra a forma mínima: uma lista `drops` por monstro, com item, chance e quantidade; cada sucesso sai pelo `Zone.DeliverLoot` de hoje (auto-loot, chão quando não cabe). Sem raridade, sem filtro, sem equipamento: só os dois tônicos que já existem.
3. **Quem sorteia o loot.** Cada elegível do abate (quem recebe e os membros do grupo dele que dividem a experiência) sorteia os próprios `drops`, na ordem dos elegíveis, como já acontece com as quedas de item de missão e com o ouro. Ajudante chamado por chefe não tem loot. Chefe pode ter `drops` pelos dados, mas nenhum tem.
4. **Como o bônus de grupo funciona.** O bônus é da zona: as propriedades de mapa `bonus_grupo_xp` e `bonus_grupo_loot` (pontos percentuais, de 0 a 500), gravadas pelo gerador a partir do campo `bonusGrupo` da configuração. Vale só com 2 ou mais elegíveis no abate: a experiência total soma o bônus da zona ao bônus por membro de hoje, e a chance de cada `drops` é multiplicada por (100 + bônus de loot) / 100, com teto de 100. Solo, nada muda em zona nenhuma.
5. **Ouro.** O ouro do abate continua pela regra da #237 (`EconomyRules.GoldShare`, dividido entre os elegíveis), para os monstros novos como para todos, e o bônus de grupo não mexe nele. Os `drops` não incluem o item `ouro`. Ordem por elegível no abate: missões, ouro, `drops`.
6. **PvP nas zonas novas.** As duas zonas não são seguras, como toda zona fora da Vila: pela regra da #238 (`docs/tecnico/pvp.md`), o PvP vale nelas entre jogadores do nível 20 em diante, e o karma cai 5 por monstro abatido que dá experiência. Nenhuma regra de PvP muda. Consequência conhecida: o top spot solo é também lugar de PvP.
7. **Ajustes fechados depois da implementação** (emenda de 2026-12-04, decidido por delegação, a revisar):
   - `tests/Valdren.Tests/ItemDataLoaderTests.cs` entra nos arquivos da issue: o teste aplica o auxiliar `WithoutMonsterDrops` ao `monsters.json`, para continuar conferindo só os itens que ele já conferia.
   - A lista `Drops` do `MonsterData` é comparada por referência, como `Skills` e `Phases`.
   - Duas regras de `GameDataContentTests.Monsters_BehaviorsComeFromTheData` foram ajustadas: o ataque menor que o do Guardião vale só para os monstros de Tharn, e a lista de monstros com tamanho de grupo inclui `cavaleiro-morto` e `besteiro-morto`.
   - Os besteiros vão dos níveis 27 a 30 (`minLevel` 27), e não de 26 a 30.
   - Os documentos de valores anteriores `docs/design/2026-12-04-valores-provisorios-auto-loot.md` e `docs/design/2026-12-03-valores-provisorios-orla-da-mata-v2.md` foram atualizados por coerência, com a tabela de loot e a saída nova da Orla.

## Zonas

| Zona | Id | Níveis | Saídas | Motivo |
| --- | --- | --- | --- | --- |
| Pedreira Velha | `pedreira-velha` | 20–27 | oeste → Orla da Mata, chegando em (91, 80); norte → Guarnição Caída, chegando em (48, 91) | Pedreira do antigo reino de onde saía a pedra trabalhada que os saqueadores levam no ato 1; os mortos que se levantam (ato 3) ocupam o lugar. Epíteto descritivo, sem nome próprio novo |
| Guarnição Caída | `guarnicao-caida` | 26–30 | sul → Pedreira Velha, chegando em (48, 4) | Quartel avançado da guarda do antigo reino, caído na Noite das Cinzas; antecipa os "cavaleiros mortos do antigo reino" das Ruínas de Caldris sem usar o nome da região |

- **Orla da Mata:** saída nova `saida_pedreira` em x = 94, y de 76 a 83 (2×8), chegando na Pedreira em (4, 48), com uma clareira de 6×8 na frente dela, em (88, 76). A chegada vinda da Pedreira, (91, 80), fica fora da área de interesse dos acólitos da trilha leste (76, 56) e da travessa sul (40, 76). As outras três saídas, os pontos e o carimbo da Orla não mudaram; a regeneração mudou o traçado da vegetação e dos caminhos perto da borda leste.
- **Pedreira Velha:** semente 239, sem luz ambiente e sem água; manchas `cascalho_escuro` (escala 8, cobertura 0,20) e `terra` (escala 10, cobertura 0,10); dois platôs de pedreira, em (10, 60) de 18×16 e em (58, 8) de 18×16, longe dos pontos, com rampas; vegetação rala (`densidadeFloresta` 0,25, `densidadeCampo` 0,02) de `arvore_seca`, `tronco_cortado` e `arbusto_grande_2`; clareiras na frente das saídas e de 15×15 em volta de cada ponto; sem carimbo (não há arte de pedreira catalogada).
- **Guarnição Caída:** semente 2391, luz ambiente cinzenta `#ff8c8c9a` (luminância de cerca de 0,56, não escura), sem água; manchas `cascalho_escuro` (escala 8, cobertura 0,18) e `terra_escura` (escala 12, cobertura 0,08); vegetação de `arvore_seca` e `tronco_cortado`, como nas Granjas; a ruína de torre (carimbo `torre-ruina`, que já existia em `tools/carimbos/`) em (60, 70); clareiras na frente da saída e em volta de cada ponto; `bonusGrupo` `{ "experiencia": 30, "loot": 50 }`.

## Pontos de monstro

Os pontos ficam fora da área de interesse (setores vizinhos) das chegadas, somando o raio de vagar, como nas zonas de Tharn.

| Zona | Monstro | Pontos | Quantidade | Raio | Níveis | Total | Motivo |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Pedreira | `cavador-morto` | 10 | 4 | 3 | 20 a 24, subindo com a distância da chegada oeste | 40 | Densidade alta: mais que o dobro de monstros por ponto das Granjas |
| Pedreira | `capataz-morto` | 5 | 3 | 3 | 23 a 27, um no noroeste e quatro na borda leste, o 27 no nordeste | 15 | Degrau para o 27 |
| Guarnição | `cavaleiro-morto` | 6 | 3 ou 4 | 2 | 26 a 30, subindo para o norte | 21 | Bando forte, feito para grupo |
| Guarnição | `besteiro-morto` | 4 | 2 ou 3 | 1 | 27 a 30 | 10 | Apoio de longe dos bandos |

A Pedreira tem 55 monstros, com reaparecimento de 12 s (cavador) e 15 s (capataz).

## Monstros (`data/monsters.json`, valor no nível 1 + por nível × (nível − 1))

| Campo | `cavador-morto` | `capataz-morto` | `cavaleiro-morto` | `besteiro-morto` |
| --- | --- | --- | --- | --- |
| `name` | Cavador morto | Capataz morto | Cavaleiro morto | Besteiro morto |
| `minLevel`–`maxLevel` | 20–24 | 23–27 | 26–30 | 27–30 |
| `behavior` | agressivo | agressivo | agressivo | agressivo |
| `basicAttack` | fisico | fisico | fisico | fisico |
| `maxHp` / por nível | 60 / 9 | 90 / 11 | 200 / 20 | 140 / 14 |
| `physicalAttack` / por nível | 14 / 3 | 16 / 3 | 24 / 4 | 26 / 4 |
| `magicAttack` / por nível | 0 / 0 | 0 / 0 | 0 / 0 | 0 / 0 |
| `physicalDefense` / por nível | 6 / 2 | 8 / 2 | 14 / 3 | 10 / 2 |
| `magicDefense` / por nível | 5 / 2 | 6 / 2 | 10 / 3 | 10 / 2 |
| `attackIntervalMs` | 2000 | 2200 | 1800 | 2000 |
| `attackRangeTiles` | 1 | 1 | 1 | 5 |
| `stepDurationMs` | 450 | 450 | 350 | 350 |
| `perceptionRadiusTiles` | 4 | 4 | 6 | 7 |
| `chaseRadiusTiles` | 8 | 8 | 12 | 12 |
| `respawnMs` | 12000 | 15000 | 30000 | 30000 |
| `experience` / por nível | 20 / 5 | 25 / 6 | 60 / 12 | 50 / 10 |
| `minGroupSize`–`maxGroupSize` | — | — | 3–4 | 2–3 |
| `drops` | tônico de cicatriz 5 % ×1; infusão de vigília 3 % ×1 | tônico 8 % ×1; infusão 5 % ×1 | tônico 12 % ×2; infusão 8 % ×2 | tônico 10 % ×2; infusão 10 % ×2 |

Motivos: no nível 20, o cavador dá 115 de experiência, e o nível 20 pede 22 000, cerca de 190 abates, ritmo de grind com reaparecimento de 12 s; vida e ataque seguem a escala dos monstros de Tharn estendida ao nível 20. O cavaleiro no nível 28 tem 740 de vida e dá 384 de experiência, mais de três vezes o cavador, porque é feito para grupo; os bandos de 3 a 4 seguem o padrão do Lobo das colinas. Os `drops` usam só os dois tônicos que já existem (`tonico-de-cicatriz` e `infusao-de-vigilia`, `maxStack` 50), mais frequentes e em dobro na zona de grupo. O ouro vem da regra da #237 (3 por nível do monstro, dividido entre os elegíveis): um cavador do nível 20 dá 60 de ouro solo; um cavaleiro do nível 28 dá 84, dividido no grupo, sem bônus.

## Bônus de grupo

| Valor | Onde | Motivo |
| --- | --- | --- |
| Experiência +30 pontos percentuais (`bonus_grupo_xp` = 30) | Guarnição Caída, com 2 ou mais elegíveis | Somado aos +10 por membro de hoje: em 2 membros, total de 140 % da base (70 % para cada); em 5, 170 % (34 % para cada) |
| Loot +50 % (`bonus_grupo_loot` = 50) | Guarnição Caída, com 2 ou mais elegíveis | Chance de 12 % vira 18 %; nunca passa de 100 % |
| Ouro sem bônus | todas as zonas | A regra do ouro é da #237 e fica como está |
| Faixa aceita: 0 a 500 | gerador e leitor | Limite de segurança contra erro de digitação |

## O que fica fora

- Equipamento, materiais e raridade no loot de monstro.
- Pontos de caça dos níveis 10 a 20 (o Bosque de Ysmer continua reservado).
- Arte própria de pedreira ou de quartel: a Pedreira não tem carimbo e a Guarnição usa a ruína de torre que já existia.
