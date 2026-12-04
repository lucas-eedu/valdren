# Valores provisórios: comportamento dos chefes

Data: 2026-12-02

Status: **proposta provisória, a revisar pelo Lucas**. Tarefa 8.7 (issue #84). As mecânicas são as que a própria issue descreve; os números saem de `data/monsters.json` e `data/skills.json` (os dois com `"provisorio": true`) e as regras de código estão marcadas `PROVISÓRIO` no código. As regras técnicas estão em `docs/tecnico/chefes.md`.

O que é **decidido** e não muda aqui: os dois chefes dos Campos de Tharn, Brask, o Meio-Nome (Vau do Tharn, nível 5, "feito para 1 jogador") e o Arauto Cinzento (santuário da Orla, nível 10, "grupo de 2 a 4"), da tabela de `docs/design/2026-12-01-regiao-campos-de-tharn.md`; e o item 9 do plano técnico (comportamento em código, ligado aos dados pelo id do monstro; números em `data/`).

## Brask, o Meio-Nome

- **Fase de 50 %** (uma vez por luta): chama 2 Saqueadores nível 5 a até 2 tiles dele, já perseguindo o alvo dele, e usa a Fúria do Meio-Nome em si.
- **Fúria do Meio-Nome** (`furia-do-meio-nome`): "Brask grita pelos seus e passa a golpear mais depressa por alguns segundos." Intervalo de ataque −35 % por 8 s (1 600 → 1 040 ms, cerca de 3 golpes a mais).
- **Perseguição curta**: 6 tiles do ponto (era 8 até a #148 e 10 antes da 8.7), para não sair do acampamento.
- Alvo e reação à morte do alvo: as da IA comum (persegue quem o provocou; alvo morto, volta ao ponto).

## O Arauto Cinzento

- **Fases de 66 % e 33 %** (cada uma uma vez por luta): 2 Mortos das Granjas nível 8 em volta dele, em cada fase. Um golpe que cruza os dois limiares dispara as duas (4 Mortos).
- **Alvo por dano**: persegue o jogador vivo, na zona, que mais causou dano a ele (empate, quem bateu primeiro); se o alvo morre, passa ao próximo de mais dano; sem ninguém, volta ao ponto.
- **Chuva de Cinzas** (`chuva-de-cinzas`): "O Arauto ergue a mão e faz cair cinza em brasa sobre um ponto do chão." Área no chão, no tile de um jogador sorteado a até 6 tiles e à vista, raio 1, a cada 8 s, sem tirar a vez do ataque básico; fere só jogadores.
- **Reaparece** em 5 min (`respawnMs` 300 000, já nos dados).

## Os dois

- Ao chegar de volta ao ponto: vida cheia, sem efeitos, fases de novo disponíveis, Chuva pronta e os ajudantes chamados somem.
- Na morte: **todo jogador que causou dano** recebe o crédito do objetivo `chefe` (mundo aberto), mais os membros do grupo de quem recebe o abate, uma vez cada. O item de missão do chefe (a `carta-de-brask` e o `fragmento-de-metal-escuro`) vai junto com o crédito, para os mesmos jogadores, uma vez cada (**decidido** pelo dono em 2026-12-02, #132).

## Números

| Valor | Escolha | Motivo |
| --- | --- | --- |
| Fase do Brask | 50 % da vida (`hpPercent` 50), 2 `saqueador` nível 5, uma vez por luta | Pedido da issue; nível 5 é o do Brask e está na faixa do Saqueador (2–7). |
| `furia-do-meio-nome` | Skill de monstro, `proprio`, alcance 0, recarga 0, buff `attackIntervalMs` `porcentagem` −35 por 8 000 ms | "Ataca mais rápido por alguns segundos": 1 600 → 1 040 ms por 8 s, que um jogador do nível 5 aguenta; disparada só pela fase, então a recarga não importa. |
| Perseguição do Brask | `chaseRadiusTiles` 6 (era 8 até a #148; 10 antes da 8.7); percepção 5 sem mudar | "Raio curto, sem sair do acampamento". Desde a #148 (Vau do gerador v2) o Brask fica no tile (7, 6) do carimbo `acampamento-brask` (16×13); o quadrado de raio 6 vai das fileiras 0 a 12 e das colunas 1 a 13, então cabe no carimbo e ele não sai pelo portão (com 8 sairia). Fica igual ao 6 do Guardião de pedra: a regra "persegue mais que o Guardião" vale só para os monstros comuns. Resumo em `docs/design/2026-12-03-valores-provisorios-vau-do-tharn-v2.md`. |
| Fases do Arauto | 66 % e 33 % (`hpPercent` 66 e 33), 2 `morto-das-granjas` nível 8 em cada | Pedido da issue; os Mortos são das Granjas, vizinhas, e o culto os levanta (história do ato 3); nível 8 é o máximo da faixa deles (6–8). |
| `chuva-de-cinzas` | Skill de monstro, `area_no_chao`, alcance 6, raio 1, recarga 8 000 ms, dano `magico` power 6 e attackPercent 80 | "A cada alguns segundos": 8 s. Com ataque mágico 50, tira por volta de 20 de um DK do nível 10 (perto do básico dele); raio 1 pune o grupo amontoado sem apagar ninguém. Alcance 6 = a percepção dele. O nome segue a Noite das Cinzas e a Lança de cinza do Acólito. |
| Raio de surgimento dos ajudantes | Até 2 tiles do tile atual do chefe (`Zone.SummonRadiusTiles`) | "Em volta" do chefe, perto o bastante para entrar na luta no mesmo passo. |
| Máximo de ajudantes por fase | 4 (`summonCount` de 1 a 4 na validação) | Limite de segurança dos dados; os chefes de hoje usam 2. |
| Reaparecimento | Brask 120 000 ms, Arauto 300 000 ms (sem mudar) | Issue: "provisório: 5 minutos". |

## Regras

| Regra | Escolha | Motivo |
| --- | --- | --- |
| Chuva fora da vez do ataque | A Chuva tem relógio próprio (a recarga) e não ocupa a vez do básico; a primeira sai logo no começo da luta | O "a cada alguns segundos" fica previsível, independente do intervalo de ataque. |
| Alvo por dano só no Arauto | Brask segue a IA comum | A issue pede o alvo por dano só no Arauto; o Brask é feito para 1 jogador. |
| Ajudantes | Não reaparecem; sem experiência, queda e progresso de missão; somem no reinício, na morte do chefe e quando perderiam o alvo (em vez de voltar) | Evita farmar ajudantes reiniciando o chefe e evita sobras no acampamento e no santuário. |
| Crédito do `chefe` | Todo jogador com dano > 0 e ainda na zona (vivo ou morto), mais os elegíveis do grupo de quem recebe, uma vez cada; vale mesmo sem quem receba a experiência | Pedido da issue (mundo aberto); quem morreu na luta ainda conta. Experiência e `derrotar` seguem a regra atual; o item de missão vai junto com o crédito. |
| Queda do item de missão do chefe | Vai para todos do crédito do `chefe`, uma vez cada (decisão do dono em 2026-12-02, #132) | Quem recebe o crédito do `chefe` não fica com a missão travada esperando o item. |

## O que revisar

- Se a fase de 50 % e a Fúria deixam o Brask no ponto certo de "feito para 1 jogador" para o Mago e o Healer do nível 5 (agora com 2 Saqueadores a mais no meio da luta).
- Se 4 Mortos nível 8 e a Chuva a cada 8 s deixam o Arauto no ponto de "grupo de 2 a 4".
- Se a Chuva deve ter aviso visual antes de cair (o cliente não muda nesta tarefa).
- Se os ajudantes devem dar experiência ou queda (hoje não dão nada).

## Pendências

- **Percurso do ato 2** (`MainQuestsAct2Tests`): passou sem ajuste com o comportamento do Brask, no mesmo nível 15 e sem a cura do Irmão Doran antes do Brask. Desde a #148 (Vau do gerador v2), o Brask fica no pátio do acampamento, a até 6 tiles dos pontos de dentro, e no nível 15 o mago morria lutando contra ele (`O personagem morreu lutando contra 'brask-o-meio-nome'.`). O teste passou a curar com o Irmão Doran antes de ir ao Brask, mantendo o nível 15; DK, arqueiro e healer passavam sem a cura. Pergunta: com os pontos de dentro tão perto, o Brask ainda é "feito para 1 jogador"?
- **Percurso do ato 3** (`MainQuestsAct3Tests`): ajuste do item 10.2 do plano. Classe: mago. Nível antigo 20, nível novo 25 (o menor de 5 em 5 que passa nas 4 classes). O que matava: no nível 20, o mago morreu lutando contra o Arauto Cinzento (`O personagem morreu lutando contra 'arauto-cinzento'.`), com os 4 Mortos das Granjas chamados e a Chuva de Cinzas; DK, arqueiro e healer passavam no 20. Só o teste mudou (o nível do construtor e o comentário do motivo); dados, comportamento e asserções ficaram como estavam. Pergunta: o Arauto ficou forte demais para um jogador sozinho no nível do ato (7–10), ou isso é esperado de um chefe "para grupo de 2 a 4"?
