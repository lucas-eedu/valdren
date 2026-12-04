# Valores provisórios da Vila de Tharn e dos Pastos do Moinho

Data: 2026-12-02

> **Nota (2026-12-03, issue #146):** o traçado da Vila de Tharn abaixo foi substituído pelo de `docs/design/2026-12-03-valores-provisorios-vila-de-tharn-v2.md`: a Vila agora sai do gerador v2, com 96×96 tiles, e não é mais gravada pelo script de rascunho. O traçado dos Pastos continua valendo, com uma mudança: a `saida_sul` chega na Vila nova em (47, 3), logo ao sul da saída norte dela, no lugar de (79, 4).

> **Nota (2026-12-03, issue #147):** o traçado dos Pastos do Moinho abaixo também foi substituído, pelo de `docs/design/2026-12-03-valores-provisorios-pastos-do-moinho-v2.md`: os Pastos agora saem do gerador v2, com 96×96 tiles, e não são mais gravados pelo script de rascunho. Os nomes e ids dos pontos e das saídas, as quantidades, os raios, os níveis e os reaparecimentos continuam valendo; as posições, o moinho, as cercas e a carroça mudaram.

Status: **proposta provisória, a revisar pelo Lucas**. Entraram com a tarefa 8.1e (issue #76). Tudo aqui é disposição de mapa (posições, tamanhos e quantidades), gravada por `tools/gerar-zonas-rascunho.cs` em `data/zones/vila-de-tharn.tmj` e `data/zones/pastos-do-moinho.tmj`. Os dois mapas levam a propriedade `provisorio`; trocar qualquer valor é mudar o script e rodá-lo de novo (`dotnet run tools/gerar-zonas-rascunho.cs -- <raiz do repositório>`). A arte continua provisória, de cor sólida, com o mesmo tileset provisório (`data/tilesets/provisorio.png`; tinha cinco cores na tarefa 8.1e e hoje tem 7 tiles). Retângulos em tiles, inclusivos.

## O que é decidido e não muda aqui

- Zonas de 160×160 tiles de 32 px.
- A Vila de Tharn é zona segura, com o renascimento e os NPCs (`docs/design/2026-12-01-regiao-campos-de-tharn.md`).
- NPCs e papéis da região: a Capitã Mareth Ivenn, o Irmão Doran (templo, renascimento e cura), Olna, a ferreira, o Velho Tobias, o quadro de avisos e os quatro mestres de classe.
- Monstros dos Pastos e faixas de nível: coelho-de-chifre, javali do campo e saqueador, zona de níveis 1 a 3; saqueadores em grupos de 2 ou 3.
- Tabela de passagens da issue: a saída norte dos Pastos (tarefa 1.6) leva ao Vau do Tharn, chegando no meio da passagem sul do Vau.

Nada abaixo contradiz isso.

## Vila de Tharn

Mantidos do rascunho anterior: chão de grama; rio nas colunas 0 a 11; paliçada de madeira de (40, 40) a (119, 119) com portão nas colunas 78 a 81 da fileira 40; terreiro de terra de (70, 70) a (89, 89); entrada (80, 80); saída norte (78, 0, 4×1) para os Pastos, com chegada em (79, 155). A estrada de terra (colunas 78 a 81) agora vai da fileira 0 à 94, até o pátio dos mestres.

Cada NPC fica no tile logo na frente da sua construção; o tile "atrás" dele é da construção (bloqueado).

| Elemento | Construção (bloqueia) | Ponto | Motivo |
| --- | --- | --- | --- |
| Posto da Capitã | madeira (84, 56)–(93, 64); chão de terra (86, 65)–(90, 69) | `mareth-ivenn` em (88, 65) | Ao norte do terreiro, junto da estrada do portão: quem comanda o posto fica no caminho de quem chega e de quem volta dos campos. |
| Templo do Irmão Doran | parede (63, 56)–(72, 64); adro de terra (64, 65)–(71, 69) | `irmao-doran` em (67, 65); `renascimento` em (69, 67) | Do outro lado da estrada, simétrico ao posto. De pedra, para diferenciar do resto em madeira: era a capela antiga. O renascimento fica no adro, a 2 tiles do Doran. |
| Forja da Olna | madeira (96, 74)–(103, 81); caminho de terra (90, 76)–(95, 78) | `olna-ferreira` em (95, 77) | A leste do terreiro, como uma forja de canto, com caminho até ela. |
| Casa do Velho Tobias | madeira (98, 96)–(104, 102) | `velho-tobias` em (97, 99) | No canto sudeste, quieta, longe do movimento da estrada. |
| Quadro de avisos | madeira (83, 70)–(85, 70) | `quadro-de-avisos-tharn` em (84, 71) | Na borda norte do terreiro, à direita de quem desce a estrada, a 9 tiles da entrada. |
| Pátio dos mestres | cerca de madeira no contorno de (66, 94) a (93, 108), aberta só nas colunas 78 a 81 da fileira 94; chão de terra (67, 95)–(92, 107); postes de treino 1×1 em (70, 103), (75, 103), (84, 103) e (89, 103) | `mestre-bram` (70, 102), `mestra-kaela` (75, 102), `mestre-velmor` (84, 102), `irma-ilsa` (89, 102) | Um espaço para os quatro mestres: pátio de treino ao sul do terreiro, na linha da estrada, cada mestre na frente do seu poste. |

A disposição deixa livres a coluna 80 da fileira 0 à 80, a fileira 80 da coluna 41 à 80 e a fileira 0 da coluna 12 à 80 (caminhos usados pelos testes de caminhada). Nenhum NPC ocupa o tile de outro ponto.

## Pastos do Moinho

Mantidos: grama; trilha de terra nas colunas 78 a 81 de ponta a ponta; moinho de parede em (100, 60)–(105, 65); as três cercas caídas com falhas; saída sul (78, 159, 4×1) para a Vila com chegada em (79, 4) (desde a #146, em (47, 3) da Vila nova); saída norte (78, 0, 4×1) para o Vau, reservada até a tarefa 8.1a (issue #72) e ativa desde então.

- **Cercado caído do moinho:** contorno de madeira de (94, 54) a (111, 71), com aberturas em (100–103, 54), (100–103, 71), (94, 61–64) e (111, 61–64). Motivo: "moinho abandonado e cercas caídas com aberturas". O cercado não toca a trilha nem o raio de vagar de nenhum ponto.
- **Chegada no Vau:** a saída norte aponta para `vau-do-tharn` em **(80, 155)** (antes (79, 155)) e ficou `reservada` até o Vau existir. Motivo: a tabela da issue põe a passagem sul do Vau centrada em x = 80 (colunas 76 a 83, fileiras 158 e 159) e a chegada no meio da passagem, 4 tiles para dentro da borda: coluna 80, fileira 159 − 4 = 155. O retângulo da saída dos Pastos continua o da tarefa 1.6. Com a tarefa 8.1a (issue #72) o Vau passou a existir e a saída deixou de ser reservada (ver `docs/design/2026-12-02-valores-provisorios-vau-do-tharn.md`).

### Pontos de monstro

| Id de objeto | Nome | Ponto (tile) | `id` | `quantidade` | `raio` | `nivel` | Motivo |
| --- | --- | --- | --- | --- | --- | --- | --- |
| 3 | `coelhos_leste` | (110, 142) | `coelho-de-chifre` | 3 | 3 | 1 | Perto da vila, a leste da trilha |
| 4 | `coelhos_oeste` | (30, 140) | `coelho-de-chifre` | 3 | 3 | 1 | Perto da vila, a oeste da trilha |
| 5 | `coelhos_cerca` | (130, 125) | `coelho-de-chifre` | 3 | 3 | 2 | Um pouco mais longe, a leste, além da cerca |
| 6 | `coelhos_noroeste` | (20, 110) | `coelho-de-chifre` | 2 | 3 | 2 | Um pouco mais longe, a oeste |
| 7 | `javalis_oeste` | (40, 85) | `javali-do-campo` | 2 | 3 | 2 | Meio da zona, oeste (mantido da 3.4) |
| 8 | `javalis_trilha` | (60, 100) | `javali-do-campo` | 2 | 3 | 2 | Meio da zona, perto da trilha |
| 9 | `javalis_moinho` | (125, 70) | `javali-do-campo` | 2 | 3 | 3 | Meio da zona, leste, junto do moinho (mantido da 3.4) |
| 10 | `javalis_leste` | (140, 100) | `javali-do-campo` | 2 | 3 | 3 | Meio da zona, leste |
| 11 | `saqueadores_oeste` | (30, 25) | `saqueador` | 2 | 2 | 2 | Norte, oeste, acima da cerca |
| 12 | `saqueadores_cerca` | (60, 20) | `saqueador` | 3 | 2 | 2 | Norte, acima da cerca (mantido da 3.4) |
| 13 | `saqueadores_vau` | (110, 25) | `saqueador` | 2 | 2 | 3 | Norte, perto do caminho para o Vau (mantido da 3.4) |
| 14 | `saqueadores_moinho` | (130, 40) | `saqueador` | 3 | 2 | 3 | Norte, leste, acima do cercado do moinho |

São 12 pontos e 29 monstros (11 coelhos, 8 javalis, 10 saqueadores; eram 6 pontos e 14 monstros), para uma zona de até 60 jogadores. O raio de vagar de cada ponto (`raio` + 3) é todo livre, não toca cerca, moinho, cercado nem saída, e fica fora da área de interesse da chegada da Vila (79, 155): colunas 48 a 95 com fileiras 128 a 159. Os níveis ficam dentro das faixas dos monstros (coelho 1–2, javali 2–4, saqueador 2–7) e da zona (1–3).

## Onde é conferido

- `tests/Valdren.Tests/TharnDraftZonesTests.cs`: posições, construções atrás de cada NPC, renascimento perto do templo, pátio dos mestres, cercado do moinho e distribuição dos monstros.
- `tests/Valdren.Tests/ZoneContentTests.cs`: integridade de todas as zonas de `data/zones/` (pontos e saídas livres, passagens com volta, ids resolvidos nos dados e alcance a partir da entrada e das chegadas).

## Fica para depois

- Arte final das construções e do chão (a arte continua de cor sólida).
- Nada das outras zonas dos Campos: o Vau do Tharn (tarefa 8.1a, `docs/design/2026-12-02-valores-provisorios-vau-do-tharn.md`), as Colinas do Vigia (tarefa 8.1b, `docs/design/2026-12-02-valores-provisorios-colinas-do-vigia.md`), as Granjas Queimadas (tarefa 8.1c, `docs/design/2026-12-02-valores-provisorios-granjas-queimadas.md`) e a Orla da Mata (tarefa 8.1d, `docs/design/2026-12-02-valores-provisorios-orla-da-mata.md`) já existem.
