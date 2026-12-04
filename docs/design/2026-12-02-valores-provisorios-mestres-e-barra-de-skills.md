# Valores provisórios dos mestres de classe e da barra de skills

Data: 2026-12-02

Status: **proposta provisória, a revisar pelo Lucas**. Entraram com a tarefa 4.3 (issue #59). Os NPCs e as falas ficam em `data/npcs.json` e `data/dialogs.json` (os dois com `"provisorio": true`), as posições no rascunho da Vila (`tools/gerar-zonas-rascunho.cs`), os textos em `src/Valdren.Shared/Skills/SkillTexts.cs`, os números de interface em constantes marcadas como `PROVISÓRIO` no cliente e as cores dos ícones em `tools/gerar-icones-de-skills-provisorios.cs`. As regras técnicas estão em `docs/tecnico/mestres-e-barra-de-skills.md`.

O que já é **decidido** e não muda aqui:

- Quatro mestres de classe na Vila de Tharn, que ensinam as skills dos níveis 1, 5 e 10 (`docs/design/2026-12-01-regiao-campos-de-tharn.md`).
- Barra de skills nas teclas 1 a 5; a skill de área é lançada num ponto do chão (`docs/design/2026-11-30-base-do-jogo.md`).
- Tom sério e a convenção de nomes do mundo (`docs/design/2026-12-01-mundo-e-historia.md`).

## Mestres

Nomes curtos, inventados, sem acento no nome próprio, com epíteto traduzível. "Irmã" combina com o Irmão Doran do templo.

| Id | Nome | Classe | Nó inicial | Ponto na Vila (tile) |
| --- | --- | --- | --- | --- |
| `mestre-bram` | Bram, mestre de armas | `dk` | `bram-inicio` | (74, 86) |
| `mestra-kaela` | Kaela, mestra do arco | `arqueiro` | `kaela-inicio` | (77, 86) |
| `mestre-velmor` | Velmor, mestre de magia | `mago` | `velmor-inicio` | (83, 86) |
| `irma-ilsa` | Irmã Ilsa, mestra curandeira | `healer` | `ilsa-inicio` | (86, 86) |

Posições: fileira 86 do terreiro de terra (colunas 70 a 89), abaixo da entrada (80, 80), longe da Capitã (84, 76) e do renascimento (72, 72), com 3 tiles entre os mestres. Posições substituídas na 8.1e; ver `docs/design/2026-12-02-valores-provisorios-vila-e-pastos.md`.

## Falas

A primeira frase diz a quem o mestre ensina, porque quem é de outra classe só vê "Até logo.".

- Bram: "Só ensino a quem luta de espada e escudo. Quem segura a linha volta para casa; quem foge dela, não."
- Kaela: "Só ensino a quem vive do arco. Respire, mire, solte. Pressa erra o alvo e acerta o companheiro."
- Velmor: "Só ensino a quem estudou a chama e o gelo. Fogo mal contido queima primeiro a mão que o acende."
- Ilsa: "Só ensino a quem carrega o cetro. Curar é segurar a vida dos outros; não é ofício para mãos trêmulas."

Escolhas de cada nó, na ordem: as skills da classe em ordem de nível ("Aprender <skill> (nível N)."), com a ação `ensinar-skill`, a condição `classId` da classe do mestre e **sem** `minLevel`, para a recusa por nível aparecer com o motivo; por último "Até logo." (`fechar`), sem condição.

**Nota (#230, 2026-12-04):** o personagem novo já nasce com a skill inicial da classe aprendida (decisão do Lucas, 2026-12-03), e os mestres deixaram de oferecê-la (decidido por delegação, a revisar): Bram, Kaela e Velmor oferecem as skills dos níveis 5 e 10; Irmã Ilsa, Toque de Alívio (nível 1) e Guarda Partilhada (nível 10). Na barra, a skill inicial fica sempre no espaço 1, antes da ordem por nível. Valores e motivos em `docs/design/2026-12-04-valores-provisorios-skill-inicial.md`.

**Nota (#233, 2026-12-04):** a barra de 5 espaços nas teclas 1 a 5 foi substituída pela barra de ação de 24 espaços, com teclas configuráveis, consumíveis e uso automático (decisão do Lucas, 2026-12-03). Os valores da linha "Barra" e o tempo dos avisos "logo acima da barra" abaixo valem só para a barra antiga; os novos estão em `docs/design/2026-12-04-valores-provisorios-barra-de-acao.md`.

## Regras de detalhe

| Valor | Escolha | Motivo |
| --- | --- | --- |
| Custo para aprender | nenhum | Os documentos não preveem custo; quando este valor foi fixado não havia moeda no jogo (o ouro entrou na #237, sem mudar este custo). |
| Skill inicial | desde a #230, a `startingSkill` da classe já vem aprendida na criação e no espaço 1 da barra; o mestre não a oferece | Decisão do Lucas (2026-12-03, #230); antes, nenhuma, e a do nível 1 se aprendia com o mestre. |
| Alcance para aprender | o mesmo da conversa, `ZoneOptions.NpcInteractRangeTiles` (3) | Uma regra só para falar e aprender. |
| Diálogo depois de aprender | fecha (`DialogClosed`); na recusa continua aberto | Confirmação clara; na recusa o jogador escolhe outra. |
| Skill salva inválida na carga | descartada com log, sem recusar a entrada | Mudar `data/` não pode trancar o personagem. |
| Gravação | nos gatilhos de salvamento de sempre, sem salvar na hora | Mesma regra do inventário e do equipamento. |

## Cliente

| Valor | Escolha | Motivo |
| --- | --- | --- |
| Iniciar conversa | clique esquerdo no NPC escolhe o alvo e já manda `InteractWithEntity` | Convenção do gênero; evita tecla nova. |
| Janela de diálogo | painel no centro inferior (desde a #240, à direita do chat, x 396..784 em 960×540; ver `2026-12-04-valores-provisorios-telas-em-960x540.md`): nome, fala, um botão por escolha; Esc só esconde no cliente | Mínimo para aprender; a 6.4 completa. |
| Barra | 5 espaços de 40×40 px, centro inferior, 8 px da borda, 4 px entre os espaços, número da tecla no canto | Mesma margem do HUD (`CombatHud.Margin`); o espaço entre os espaços não estava no plano e foi escolhido pequeno. |
| Recarga | camada preta a 60 % sobre o ícone e os segundos restantes arredondados para cima | Leitura rápida. |
| Falta de mana | tom `#c03030` a 50 % sobre o ícone | Cor da barra de vida do HUD, para alerta. |
| Mira de área | quadrado de `2r+1` tiles sob o cursor, branco a 30 %; vermelho a 30 % fora do alcance | Chebyshev, igual ao servidor. |
| `aliado` sem jogador no alvo | usa em si | O Healer cura a si mesmo sem trocar de alvo. |
| Tempo dos avisos | 3 s, numa linha logo acima da barra | Igual ao aviso de subida de nível (`CombatHud.LevelUpSeconds`). |
| Ícones | quadrado de cor sólida com borda a 50 % do brilho, por classe e nível (1, 5, 10): DK `#A03030`, `#802828`, `#C05040`; Arqueiro `#3C8A3C`, `#2E6E2E`, `#5AA05A`; Mago `#3C5AB4`, `#C06020`, `#70A0D0`; Healer `#D2B43C`, `#E8E0B0`, `#B09030` | Cor da classe para achar rápido; distintas entre si. |

## Textos

`{skill}` é o nome da skill e `{n}` o nível exigido.

- Aprendeu: "Você aprendeu {skill}."
- Recusa de aprender: classe errada "Este mestre não ensina a sua classe."; nível baixo "Você precisa do nível {n} para aprender {skill}."; já conhece "Você já conhece {skill}."; longe "Chegue mais perto do mestre."; skill inexistente ou motivo desconhecido "Não foi possível aprender esta skill."
- Recusa de usar: não conhece "Você não conhece esta skill."; alvo inválido "Alvo inválido."; zona segura "Não é possível atacar em zona segura."; recarga "Skill em recarga."; mana "Mana insuficiente."; alcance "Alvo fora de alcance."; visão "Sem linha de visão."; desconhecido "Não foi possível usar a skill."
- Recusa do diálogo: longe "Chegue mais perto para conversar."; os demais "Não foi possível conversar."
- Locais: sem alvo "Selecione um alvo."; ao entrar na mira "Clique no chão para lançar. Esc cancela."

## Pontos para revisar

- Custo para aprender (moeda ou item) quando houver economia.
- ~~Se a skill do nível 1 deve vir aprendida na criação~~: decidido pelo Lucas na #230 (vem aprendida, no espaço 1).
- A disposição final dos mestres na vila (tarefa 8.1e) e se cada um fica no lugar da sua classe (quartel, templo).
