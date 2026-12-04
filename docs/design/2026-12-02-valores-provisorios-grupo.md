# Valores provisórios do grupo

Data: 2026-12-02

Status: **proposta provisória, a revisar pelo Lucas**. Entraram com a tarefa 7.2 (issue #70). As constantes ficam no código, em `src/Valdren.Shared/Parties/PartyRules.cs`, marcadas como `PROVISÓRIO` (como o `ExperienceRules.ReductionPercents`); não há arquivo novo em `data/`. As regras técnicas estão em `docs/tecnico/grupo.md`.

O que já é **decidido** e não muda aqui: o grupo de até 5 jogadores com experiência e progresso de missão compartilhados está no design da base (`docs/design/2026-11-30-base-do-jogo.md`, Multijogador) e no plano técnico (`docs/tecnico/2026-12-01-plano-primeiro-entregavel.md`, tarefa 7.2); a experiência vem principalmente de missões. A troca de zona em grupo segue fora, como decidido na região. O design da base ainda marca o grupo como *(proposta)*; vale atualizar essa marca ao revisar estes valores.

| Valor | Escolha | Motivo |
| --- | --- | --- |
| Tamanho máximo do grupo | 5 (`PartyRules.MaxMembers`) | Fixado pela issue e pelo design ("até 5"). |
| Expiração do convite | 30 s (`PartyRules.InviteTimeout`) | Pedido da issue (provisório). |
| Uma resposta pendente por convidado | Um convite pendente por vez; o segundo é recusado com `TargetHasInvite` | Evita fila de convites e ambiguidade no `PartyInviteResponse`, que não diz de quem é o convite. |
| Quem convida | Quem está sem grupo ou o líder; membro comum recebe `NotLeader` | A issue dá ao líder o controle do grupo (expulsar, passar a liderança); convidar segue a mesma linha. Troca-se mudando uma regra. |
| Convite por entidade | Só jogador na mesma zona de quem convida | O id de entidade que o cliente conhece é o da área de interesse; quem está em outra zona é convidado pelo nome. |
| Convite por nome | Nome normalizado (`CharacterNameRules.Normalize`), qualquer zona | É a mesma regra da unicidade dos nomes no banco. |
| Desconexão | Sai do grupo na hora; convites pendentes somem | Pedido da issue (provisório); o grupo não é salvo. |
| Novo líder | O membro mais antigo (ordem de entrada) | Pedido da issue. |
| Distância para compartilhar | 30 tiles (Chebyshev) do tile do monstro na morte, mesma zona, vivo (`PartyRules.ShareRangeTiles`) | Pedido da issue; a medida a partir do monstro é a mesma para todos e não depende de quem bateu. Chebyshev é a distância usada no resto do jogo. |
| Bônus por membro | +10 % sobre a experiência base por membro além do primeiro (5 membros: +40 % no total, dividido por 5) (`PartyRules.BonusPercentPerExtraMember`) | "Bônus pequeno" da issue: agrupar rende um pouco mais por abate no total, mas cada um ganha menos que sozinho, e a experiência principal continua vindo de missões (decidido). |
| Arredondamento da parte | Para baixo, mínimo 1 com base > 0, antes da redução por nível de cada membro | Segue o mínimo 1 da 3.5; a redução por diferença de nível continua individual (`ExperienceRules`). |
| Membro no nível 30 | Conta na divisão, mas não ganha (teto da 3.5) | Regra simples; não favorece levar alguém do teto para "não dividir". |
| Quedas de item de missão em grupo | Sorteio independente para cada membro elegível que precisa, com a chance do arquivo | Pedido da issue ("sorteado para cada membro que precisa dele"). |
| Missão repetível em grupo | Conta como qualquer missão ativa: `derrotar` avança para cada membro elegível que a tem ativa | A repetível da #68 é uma missão comum enquanto ativa; não há regra nova. |
| Ordem dos elegíveis | Quem recebe o abate primeiro, depois os membros na ordem do grupo | Deixa o sorteio e as mensagens determinísticos nos testes. |
| Frequência do estado do grupo | 1 vez por segundo (`PartyRules.StateInterval`), e na hora a cada mudança de membros ou de líder | Pedido da issue; a mudança imediata evita o quadro desatualizado por um segundo. |
| Vida e mana no estado | Milésimos (0 a 1000), arredondados para cima enquanto houver valor (só o 0 dá 0) | O cliente já converte milésimos (`HudFractions.FromPermille`); o arredondamento é o mesmo da vida no `EntityDamaged`, para um membro quase morto não aparecer com a barra vazia. |
| Convidado que entrou em outro grupo antes de aceitar | Aceite recusado com `TargetInParty` | Caso que a tabela da issue não cobre (o convidado pode formar o próprio grupo convidando alguém enquanto espera); reaproveita o motivo existente em vez de criar um novo. |

Nenhum desses valores contradiz o decidido.
