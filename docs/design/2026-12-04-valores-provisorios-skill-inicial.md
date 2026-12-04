# Valores provisórios da skill inicial

Data: 2026-12-04

Status: **proposta provisória, a revisar pelo Lucas**. Issue #230.

O que é **decidido** (pelo Lucas, em 2026-12-03, no corpo da issue #230): todo personagem novo nasce com a skill 1 da classe já aprendida, no espaço 1 da barra e pronta para usar contra os mobs iniciais. O personagem antigo, criado antes disso, também a recebe.

O que segue é **decidido por delegação, a revisar** (comentário "Missão: decisão" da issue, 2026-12-04): qual é a skill inicial do Healer, a ordem da barra, as escolhas dos mestres, a correção na entrada, o custo, a recarga e o título da tela de criação. Os números estão em `data/classes.json` (campo `startingSkill`) e `data/skills.json`, os dois com `"provisorio": true`, e trocam editando só `data/`. Regras técnicas em `docs/tecnico/mestres-e-barra-de-skills.md`, `docs/tecnico/personagens.md` e `docs/tecnico/formato-de-dados.md`.

## Valores

Poder, porcentagem do ataque, alcance e descrições não mudam (alcance e descrições do DK como a #229 deixou).

| Valor | Escolha | Motivo |
| --- | --- | --- |
| Skill inicial do DK | `talho-firme` | Já é a skill de dano do nível 1 da classe; depois da #229 é golpe físico à distância (alcance 3). |
| Skill inicial do Arqueiro | `flecha-certeira` | Dano físico do nível 1, alcance 6. |
| Skill inicial do Mago | `seta-de-brasa` | Dano mágico em alvo único do nível 1, alcance 5. |
| Skill inicial do Healer | `lampejo-do-cetro`, com `requiredLevel` 5 → 1 | A skill do nível 1 do Healer é a cura e não mata mob. O lampejo é a única skill de dano da classe. Decidido por delegação, a revisar. |
| `talho-firme` | mana 6 → 3; recarga 4000 → 2000 ms | Ataque padrão contra os mobs iniciais: custo e recarga baixos, como pede a issue. |
| `flecha-certeira` | mana 6 → 3; recarga 4000 → 2000 ms | Mesmo motivo. |
| `seta-de-brasa` | mana 8 → 4; recarga 3000 → 2000 ms | Mesmo motivo; um pouco mais cara porque o Mago tem a maior mana (80). |
| `lampejo-do-cetro` | mana 8 → 3; recarga 4000 → 2000 ms | Mesmo motivo. |
| Escolhas dos mestres | Sem a skill inicial; Bram, Kaela e Velmor com as skills dos níveis 5 e 10; Ilsa com Toque de Alívio (1) e Guarda Partilhada (10) | O F no mestre não cai na recusa `AlreadyKnown`. Decidido por delegação, a revisar. |
| Título da lista de skills na tela de criação | "Skill inicial (já vem aprendida, no espaço 1 da barra)", antes "Skill inicial (aprendida com o mestre da classe)" | O personagem não aprende mais a skill inicial com o mestre. Decidido por delegação, a revisar. |
| Conta de conferência (nível 1, coelho nível 2 com 36 de vida, pior variação −10 %) | DK cerca de 17 por uso (3 usos); Arqueiro cerca de 19 (2); Mago cerca de 22 (2); Healer cerca de 13 (3) | Todas matam o coelho em até 3 usos e gastam no máximo 9 de mana, contra 30 a 80 de mana no nível 1. Numa luta de 10 s, o gasto fica entre 15 (DK, Arqueiro e Healer) e 20 (Mago). Conferido por `StartingSkillTests`. |
| Dano por segundo no nível 1 | DK cerca de 19, Arqueiro 24, Mago 24, Healer 16 (antes 13,6; 17,7; 19,1; 7,1) | Sobe de propósito nos níveis iniciais. |

A conta usa os atributos do nível 1 sem equipamento e a fórmula de `docs/design/2026-12-02-valores-provisorios-skills.md`: `power + ataque do tipo × attackPercent / 100 − defesa do alvo`, com a variação mínima de −10 %.

## Escolhas decididas por delegação, a revisar

1. **Skill inicial do Healer.** O Lampejo do Cetro desce para o nível 1. O Healer fica com duas skills no nível 1 (o lampejo e a cura) e nenhuma nova no 5. Alternativas descartadas:
   - trocar os níveis da cura e do lampejo: o Healer ficaria sem cura até o nível 5, contra o papel decidido da classe;
   - criar uma skill nova: gastaria uma das 5 vagas da classe e seria mecânica e conteúdo novos.
2. **Ordem da barra.** A skill inicial de qualquer classe vem sempre primeiro (`GameData.InBarOrder`); só depois vale a ordem por nível e, no empate, a ordem do arquivo. É o jeito de garantir o espaço 1 sem mexer na ordem de `data/skills.json`. No Healer, o lampejo fica antes do Toque de Alívio, mesmo os dois sendo do nível 1.

   Nota (#233): desde a barra de ação de 24 espaços, o "espaço 1" é o espaço 0 da barra (tecla `1`). Ele é montado pela barra padrão (`ActionBar.DefaultFor`, com a mesma `InBarOrder`) só quando o personagem não tem nenhuma linha da barra salva; depois disso, a barra é a que o jogador arrumou. Ver `docs/tecnico/barra-de-acao.md`.
3. **Mestres.** Os mestres não oferecem mais a skill inicial, só as seguintes. A ação `ensinar-skill` continua recusando com `AlreadyKnown` se for chamada para ela.
4. **Correção na entrada.** O personagem antigo sem a skill inicial a recebe ao entrar no mundo, sem linha de log e sem gravar na hora (não é erro de dados). A próxima cópia de salvamento a grava, pelo caminho de sempre. Não há migração do banco.
5. **Título da tela de criação.** O título da lista de skills (`PlayerMessages.StartingSkillsTitle`) passa a ser "Skill inicial (já vem aprendida, no espaço 1 da barra)", porque o texto antigo mandava aprender com o mestre.

## Pontos para revisar

- O nível 5 do Healer fica sem skill nova até existirem as skills dos níveis 15 e 20.
- Para DK, Arqueiro e Mago abaixo do nível 5, o F no mestre (primeira opção) agora cai na recusa `LevelTooLow` da skill do nível 5, em vez da `AlreadyKnown`.
- A recarga menor vale em todos os níveis: o dano por segundo sobe também nos níveis 5 e 10. As tabelas de comparação de `docs/design/2026-12-02-valores-provisorios-skills.md` são anteriores à #230.
- O título da lista de skills na tela de criação (`client/PlayerMessages.cs`) foi trocado para "Skill inicial (já vem aprendida, no espaço 1 da barra)", decidido por delegação, a revisar.
