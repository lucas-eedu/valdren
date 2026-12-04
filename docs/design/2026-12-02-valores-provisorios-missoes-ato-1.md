# Valores provisórios das missões principais do ato 1, "Chegada"

Data: 2026-12-02

> **Revisto na #222 (cadeia única).** A experiência, os níveis mínimos e a ordem destas missões mudaram, e a `erva-para-o-templo` entrou no ato entre a `coelhos-dos-pastos` e a `a-carroca-roubada`. O que vale agora está em `docs/design/2026-12-03-valores-provisorios-cadeia-principal.md`.

Status: **proposta provisória, a revisar pelo Lucas**. Entraram com a tarefa 8.4a (issue #79). Tudo aqui é dado: `data/quests.json`, `data/items.json` e `data/dialogs.json` (os três com `"provisorio": true`) e os pontos da carroça gravados por `tools/gerar-zonas-rascunho.cs` nos Pastos do Moinho (comentário `PROVISÓRIO, tarefa 8.4a`). Trocar um texto ou número é editar o arquivo de `data/`; trocar um ponto é mudar o script e rodá-lo de novo (`dotnet run tools/gerar-zonas-rascunho.cs -- <raiz do repositório>`). Coordenadas em tiles, (coluna, fileira).

## O que é decidido e não muda aqui

- O ato 1 "Chegada", níveis 1 a 4: o jogador chega à Vila de Tharn, conhece a Capitã Mareth Ivenn, ajuda o posto com comida e limpeza dos Pastos do Moinho, recupera uma carroça de suprimento roubada pelos saqueadores e descobre que eles levam ferro e pedra trabalhada, não comida (`docs/design/2026-12-01-regiao-campos-de-tharn.md`, seção 4).
- 12 missões principais na região, 4 por ato (mesma seção).
- Os papéis dos NPCs: a Capitã dá as principais; a Olna entrega os sets; o Irmão Doran cuida do templo e do renascimento.
- O set do nível 5 é dado pela missão do fim do ato 1 (seção 5 do documento da região).
- **Decidido pelo dono na issue #79:** a recompensa do set varia pela classe do personagem (cada um recebe o set da própria classe). Isso fecha o ponto que `2026-12-02-valores-provisorios-missoes.md` deixou para depois.
- As zonas e as faixas: Vila de Tharn (segura) e Pastos do Moinho (1–3); os monstros dos Pastos; os cinco tipos de objetivo; o tom sério do mundo.

Nada abaixo contradiz isso.

## As 4 missões

Todas `principal`, encadeadas: cada uma exige a anterior (`requiredQuests`), e a primeira não exige nada.

| # | id | Nome | Quem dá → recebe | Nível mín. | Pré-requisito | Objetivos | Exp. | Itens |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 1 | `chegada-a-tharn` | A Leva do Sul | Capitã → Capitã | 1 | nenhum | falar com o Irmão Doran; falar com a Olna | 50 | nenhum |
| 2 | `coelhos-dos-pastos` (já existia) | Carne para a Paliçada | Capitã → Capitã | 1 | `chegada-a-tharn` | derrotar 5 `coelho-de-chifre` | 120 (sem mudança) | nenhum |
| 3 | `a-carroca-roubada` | A Carroça Roubada | Capitã → Capitã | 2 | `coelhos-dos-pastos` | derrotar 6 `saqueador`; ir até `carroca-roubada` | 320 | nenhum |
| 4 | `ferro-e-pedra` | Ferro e Pedra | Capitã → Olna | 3 | `a-carroca-roubada` | coletar 3 `pedra-trabalhada` (pontos de coleta, sem quedas) | 600 | o set do nível 5 da classe |

Motivos: a 1ª apresenta a Capitã e o posto (o templo do renascimento e a forja); a 2ª é a comida (a missão de exemplo da 6.3, que já existia e encaixa no ato sem mudar nome, textos, objetivo nem recompensa; só ganhou o pré-requisito); a 3ª limpa os Pastos dos saqueadores e acha a carroça; a 4ª é a descoberta (pedra e ferro no lugar do grão) e termina com a Olna, que entrega os sets. Os níveis mínimos ficam dentro da faixa dos Pastos (1–3) e da dos saqueadores dos Pastos (2–3). Os quatro tipos usados são `falar`, `derrotar`, `ir_ate` e `coletar`.

### A recompensa da `ferro-e-pedra`

As 24 peças do set do nível 5 (as da tarefa 8.6), `quantity` 1, cada uma com o `classId` da sua classe, na ordem dk, arqueiro, mago e healer; em cada classe: elmo, torso, perna, luva, bota e capa.

| Classe | Peças |
| --- | --- |
| `dk` | `elmo-da-palicada`, `cota-da-palicada`, `perneiras-da-palicada`, `luvas-da-palicada`, `botas-da-palicada`, `capa-da-palicada` |
| `arqueiro` | `capuz-do-rastreador`, `gibao-do-rastreador`, `calcas-do-rastreador`, `luvas-do-rastreador`, `botas-do-rastreador`, `capa-do-rastreador` |
| `mago` | `capuz-do-erudito`, `tunica-do-erudito`, `calcas-do-erudito`, `luvas-do-erudito`, `botas-do-erudito`, `manto-do-erudito` |
| `healer` | `capuz-do-peregrino`, `tunica-do-peregrino`, `calcas-do-peregrino`, `luvas-do-peregrino`, `botas-do-peregrino`, `manto-do-peregrino` |

Na entrega o personagem recebe só as 6 peças da própria classe, direto no inventário (sem escolha). As peças exigem nível 5: quem entrega perto do 4 ou 5 equipa ao chegar ao 5.

**Forma técnica (proposta):** campo opcional `classId` em cada item de `rewards.items` (regra em `docs/tecnico/missoes.md`, seção Recompensas, e formato em `docs/tecnico/formato-de-dados.md`). Prós: é a menor mudança (nenhuma mensagem nova, nenhuma migração, protocolo igual) e serve aos sets do nível 10 da 8.4c. Contra: a lista da missão fica longa (24 linhas). Alternativa não adotada: um campo "set por classe" que apontasse para um grupo de itens; exigiria um conceito novo de set nos dados.

## Experiência e a conta da curva

Regra: principal ≈ 80 % do `experienceToNext` do nível mínimo (a `coelhos-dos-pastos` já estava nessa proporção: 120 de 150), salvo a 1ª, que é só conversa na Vila (50, um pouco acima das secundárias de `falar`, que dão 40). Total do ato: **1 090** (média de 272; abaixo da média de cerca de 600 das principais da região porque o ato 1 é o de níveis mais baixos e a curva é quadrática).

Experiência acumulada para cada nível (`data/levels.json`): nível 2 com 150, 3 com 550, 4 com 1 300, 5 com 2 500.

| Fonte | Exp. | Acumulado | Nível |
| --- | --- | --- | --- |
| As 4 principais | 1 090 | 1 090 | 3 |
| Abates das próprias missões: 5 coelhos nível 1 (5 × 6) e 6 saqueadores nível 2–3 (25 a 30 cada, cerca de 165) | ~195 | ~1 285 | 3, a 15 do 4 |
| Opcionais da Vila e dos Pastos: `a-dobradica-de-tobias` 40, `os-nomes-do-altar` 40, `erva-para-o-templo` 80, `o-moinho-do-pai` 150 | 310 | ~1 595 | 4 |
| Uma volta do quadro: `javalis-nas-cercas` 90 e 6 javalis nível 2–3 (~21 cada) | ~215 | ~1 810 | 4 |
| Caça normal nos Pastos, cerca de 20 min nos níveis 3–4 (2 000 a 2 800 por hora, tabela da 3.5) | ~700 | ~2 510 | 5, recém-alcançado |

Conclusão: só com a linha principal o jogador fecha o ato no limiar do nível 4; com as opcionais da área e a caça normal, perto do 5. Cumpre "termina o ato perto do nível 4 ou 5". As missões ficam com cerca de 70 % do ganho (premissa da 3.5).

## Textos (provisórios, tom sério)

Só com nomes já decididos: Capitã Mareth Ivenn, Irmão Doran, Olna, Pastos do Moinho, Desbravadores e Regência.

`chegada-a-tharn`, "A Leva do Sul":
- oferta: "Mais uma leva do sul, e mais bocas do que a paliçada alimenta. Sou a Capitã Mareth Ivenn; comando este posto pela Regência. Antes de servir, apresente-se ao Irmão Doran, no templo, e à Olna, na forja. Quem cai nos campos acorda com ele; quem quer voltar inteiro passa por ela."
- andamento: "O templo e a forja, Desbravador. Depois volte a mim."
- conclusão: "Agora Tharn sabe o seu nome. Não é muito, mas é por onde se começa. Há trabalho, e ele não espera."

`coelhos-dos-pastos`, "Carne para a Paliçada": textos da 6.3, sem mudança.

`a-carroca-roubada`, "A Carroça Roubada":
- oferta: "A carroça de suprimento que vinha do sul não chegou. Os saqueadores a tomaram nos Pastos do Moinho, a noroeste, além da cerca caída. A vila precisa do grão e da madeira que ela trazia. Abata seis desses ladrões e encontre a carroça."
- andamento: "Seis saqueadores e a carroça, a noroeste dos Pastos do Moinho. Eles andam em dois ou três: não enfrente todos de uma vez."
- conclusão: "O grão espalhado no capim e a madeira queimada, e a carroça carregada de outra coisa? Saqueador com fome leva comida. Isso não me cheira a fome."

`ferro-e-pedra`, "Ferro e Pedra":
- oferta: "Os saqueadores jogaram fora o grão e encheram a carroça de pedra e ferro tirados das ruínas. Volte aos Pastos e traga três dessas pedras trabalhadas que ficaram junto da carroça. Leve-as à Olna: ninguém aqui conhece pedra e ferro como ela."
- andamento: "Três pedras trabalhadas, junto da carroça nos Pastos do Moinho. Depois, a forja da Olna."
- conclusão (Olna): "Pedra de cantaria, cortada por mestre, e ferro de forja do reino. Ninguém rouba isso para comer; rouba para vender a quem paga bem. Conte à Capitã. E leve isto: ela mandou separar para quem trouxesse a carroça de volta. É a armadura do posto. Vista quando estiver pronto."

## Escolhas dos diálogos

Nenhum nó novo; as escolhas que já existiam e o "Até logo." final não mudam.

- `mareth-boas-vindas`, antes das escolhas da `coelhos-dos-pastos`: "Cheguei com a leva do sul." (`aceitar_missao`, `chegada-a-tharn`) e "Falei com o templo e com a forja." (`entregar_missao`, `chegada-a-tharn`); depois delas: "O que houve com as carroças?" (`aceitar_missao`, `a-carroca-roubada`), "Achei a carroça." (`entregar_missao`, `a-carroca-roubada`) e "O que a carroça levava?" (`aceitar_missao`, `ferro-e-pedra`).
- `olna-inicio`, depois das escolhas da `pedra-que-anda` e antes de "Até logo.": "A Capitã mandou mostrar estas pedras." (`entregar_missao`, `ferro-e-pedra`).

## O item

`pedra-trabalhada`, "Pedra Trabalhada", tipo `missao`, `stackable: true`, `maxStack: 20` (mesma regra das coletas da 8.5: empilha quando a missão pede mais de 1). É coletado só pela `ferro-e-pedra`. Item novo em vez da `pedra-com-marca`: esta já é coletada pela missão de teste `teste-coletar` (o mesmo item não pode ser coletado em duas missões) e fica fora das missões reais; as "marcas do antigo reino" só aparecem no ato 2.

## Os pontos nos Pastos do Moinho

A noroeste, entre os saqueadores do oeste (30, 25) e os da cerca (60, 20), ao norte da cerca caída da fileira 40. As coordenadas do plano serviram sem ajuste (tiles livres, fora de saída, alcançáveis da chegada da Vila e sem sobrepor outro ponto).

| Ponto | Tipo | Tile | Detalhe |
| --- | --- | --- | --- |
| Carroça | bloco de `Madeira` | (44, 27) a (47, 28) | 4 × 2 tiles, bloqueiam passagem |
| `local_carroca` | `local` `carroca-roubada` | (45, 30) | raio 3 |
| `pedra_carroca_1` | `coleta` `pedra-trabalhada` | (42, 27) | reaparece em 30 s |
| `pedra_carroca_2` | `coleta` `pedra-trabalhada` | (49, 27) | reaparece em 30 s |
| `pedra_carroca_3` | `coleta` `pedra-trabalhada` | (42, 30) | reaparece em 30 s |
| `pedra_carroca_4` | `coleta` `pedra-trabalhada` | (49, 30) | reaparece em 30 s |

> **Nota (2026-12-03, issue #147):** as posições acima são do rascunho de 160×160. Os Pastos agora saem do gerador v2 (96×96): a carroça é o carimbo `carroca-roubada` e o local e as pedras mudaram de lugar (mesmos ids, raio e reaparecimento). Ver `docs/design/2026-12-03-valores-provisorios-pastos-do-moinho-v2.md`.

O `nextobjectid` dos Pastos subiu de 20 para 25.

## Pendências para o Lucas revisar

Nenhuma bloqueia o jogo; todas se trocam editando `data/` ou o script das zonas.

- A `coelhos-dos-pastos` reaproveitada como 2ª missão do ato, para manter 4 principais no ato e 12 na região.
- A forma da recompensa por classe (campo `classId` em cada item da recompensa) e o set entregue direto no inventário, sem escolha.
- O set do nível 5 entregue a quem pode estar ainda no nível 4 (equipa ao chegar ao 5).
- Os textos, a experiência (1 090 no ato), o item e as coordenadas da carroça e das pedras.
