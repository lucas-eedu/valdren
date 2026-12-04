# Valores provisórios de NPCs e diálogo

Data: 2026-12-02

Status: **proposta provisória, a revisar pelo Lucas**. Entraram com a tarefa 6.1 (issue #64). Os textos ficam em `data/dialogs.json` e o NPC em `data/npcs.json` (os dois com `"provisorio": true`) e trocam editando só `data/`. O alcance da conversa fica no código, em `ZoneOptions.NpcInteractRangeTiles`, marcado como `PROVISÓRIO`; a posição da Capitã fica no rascunho da Vila (`tools/gerar-zonas-rascunho.cs`). As regras técnicas estão em `docs/tecnico/npcs-e-dialogos.md` e o formato em `docs/tecnico/formato-de-dados.md`.

O que já é **decidido** e não muda aqui (`docs/design/2026-12-01-regiao-campos-de-tharn.md` e `docs/design/2026-12-01-mundo-e-historia.md`): a Capitã Mareth Ivenn, o nome e o papel dela (comanda o posto da Vila de Tharn pela Regência), os Desbravadores, a Regência, a Noite das Cinzas e o tom sério.

## Regras do diálogo

| Valor | Escolha | Motivo |
| --- | --- | --- |
| Alcance de interação | 3 tiles, Chebyshev, sem linha de visão (`ZoneOptions.NpcInteractRangeTiles`) | Número da issue; sem linha de visão porque o NPC fica parado em vila aberta, e isso evita recusa confusa atrás de cerca. |
| Fechar ao se afastar | mais de 3 tiles, conferido depois do movimento de cada passo | Mesmo número da abertura, regra simples. |
| Nível do NPC no `EntitySpawned` | 1 | NPC não combate; o campo é obrigatório na mensagem. |
| Regra de saída garantida | todo nó precisa de pelo menos uma escolha sem condição | Sem janela de fechar no cliente ainda, o jogador nunca fica preso numa conversa. |
| Condições no exemplo real | nenhuma; `minLevel` e `classId` são exercitados com dados de teste | A issue pede uma fala curta; condição de verdade entra com mestres e missões. |

## A Capitã Mareth Ivenn

| Valor | Escolha | Motivo |
| --- | --- | --- |
| Posição | tile (84, 76) da Vila de Tharn, no terreiro central de terra, a 4 tiles do ponto de entrada (80, 80) | Perto de quem chega, sem ficar em cima da entrada nem do renascimento (72, 72). Posição substituída na 8.1e; ver `docs/design/2026-12-02-valores-provisorios-vila-e-pastos.md`. |
| Nó `mareth-boas-vindas` | "Mais uma leva de Desbravadores. Bom: Tharn precisa de braços, não de heróis. Sou a Capitã Mareth Ivenn e respondo pela Regência neste posto. Dentro da paliçada você está seguro. Lá fora, não." Escolhas: "O que aconteceu com este lugar?" → `mareth-sobre-tharn`; "Estou pronto para servir." → `mareth-pronto`; "Até logo." → ação `fechar` | Boas-vindas curtas aos Desbravadores, tom sério, a Capitã que comanda o posto pela Regência. |
| Nó `mareth-sobre-tharn` | "A Noite das Cinzas. O reino caiu numa só noite, e o norte ficou para os saqueadores e para o que vive nas ruínas. A Regência quer o norte de volta, e começa por esta vila." Escolhas: "Voltar." → `mareth-boas-vindas`; "Até logo." → `fechar` | Premissa "A Coroa Partida", sem antecipar o culto nem os fragmentos. |
| Nó `mareth-pronto` | "Ainda não. Descanse, conheça a vila e volte a falar comigo quando eu chamar." Escolhas: "Voltar." → `mareth-boas-vindas`; "Até logo." → `fechar` | Ponte para a primeira missão da 6.2, sem inventar missão agora. **Trocado na 6.2**: o texto novo e as duas escolhas de missão do nó `mareth-boas-vindas` estão em `docs/design/2026-12-02-valores-provisorios-missoes.md`. |

Nenhum desses valores contradiz o decidido. Para trocar um texto, basta editar `data/dialogs.json`; para trocar a posição, o ponto `mareth` em `tools/gerar-zonas-rascunho.cs` (e rodar o script) ou o `.tmj` no Tiled.
