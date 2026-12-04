# Mestres de classe e barra de skills

Data: 2026-12-02

Status: regras técnicas da tarefa 4.3 (issue #59). Aplica o que está **decidido** em `docs/design/2026-12-01-regiao-campos-de-tharn.md` (quatro mestres de classe na Vila de Tharn, que ensinam as skills dos níveis 1, 5 e 10) e em `docs/design/2026-11-30-base-do-jogo.md` (barra nas teclas 1 a 5; área lançada num ponto do chão). Nomes, falas, posições, textos, cores e números de interface são **provisórios**: ver `docs/design/2026-12-02-valores-provisorios-mestres-e-barra-de-skills.md`.

Esta tarefa troca a regra provisória da 4.1 ("o personagem conhece as skills da classe até o nível") por **skills aprendidas**: o personagem conhece só o que aprendeu com o mestre da própria classe, e o aprendido é gravado no banco.

Desde a #230 (decisão do Lucas, 2026-12-03), a exceção é a **skill inicial** da classe (`startingSkill` em `data/classes.json`; `GameData.StartingSkillOf`): o personagem novo já nasce com ela aprendida, gravada na criação, na mesma transação do personagem (`ICharacterRepository.TryAddAsync`, parâmetro `learnedSkills`). O personagem antigo que não a tem a recebe na entrada (`CharacterService.EnterAsync`), sem log e sem gravar na hora; a próxima cópia de salvamento a grava. Não há migração do banco. Valores em `docs/design/2026-12-04-valores-provisorios-skill-inicial.md`.

## Onde está o código

- `src/Valdren.Shared/Skills/SkillLearning.cs`: regra pura de aprender (ordem das recusas abaixo).
- `src/Valdren.Shared/Skills/SkillBar.cs`: estado da barra no cliente (espaços, recargas, mana, ação de cada tecla).
- `src/Valdren.Shared/Skills/AreaAim.cs`: quadrado do raio e alcance da mira.
- `src/Valdren.Shared/Skills/SkillTexts.cs`: textos curtos das recusas e do aprendizado.
- `src/Valdren.Shared/Skills/SkillIcons.cs`: chave do ícone de cada skill (`skills/<id>`).
- `src/Valdren.Shared/Data/GameData.cs`: `UnlockedSkills`/`IsUnlocked` (liberadas pela classe e pelo nível), `StartingSkillOf`/`IsStartingSkill` (skill inicial) e `InBarOrder` (ordem da barra).
- `src/Valdren.Server/World/Zone.Skills.cs`: `Zone.TeachSkill`, as aprendidas da entidade, a validação 2 do uso e `Zone.LearnedSkills`.
- `src/Valdren.Server/World/DialogActionRegistry.cs`: a ação `ensinar-skill`.
- `src/Valdren.Server/GameStep.cs`: `LearnedSkills` na entrada e a cópia das aprendidas para o personagem em jogo.
- `src/Valdren.Server/Characters/` e `src/Valdren.Server/Persistence/`: carga, cópia de salvamento e tabela `CharacterSkills`.
- Cliente: `client/SkillBar.cs`, `client/SkillIconTextures.cs`, `client/AreaAimIndicator.cs`, `client/Screens/DialogWindow.cs` e `client/Main.cs`.

## Liberada e aprendida

- **Liberada**: skill da classe do personagem com `requiredLevel` até o nível dele (`GameData.IsUnlocked`; lista em `GameData.UnlockedSkills`).
- **Aprendida**: ensinada pelo mestre e guardada no personagem (no banco, na zona e no personagem em jogo).
- **Usar** (`UseSkill`/`UseSkillAtPoint`) exige as duas. A validação 2 de `docs/tecnico/skills.md` passa a recusar com `SkillRejected(UnknownSkill)` a skill inexistente, não aprendida, de outra classe ou acima do nível; o resto da validação e o uso aceito não mudaram.

## Os mestres

Quatro NPCs em `data/npcs.json` (Bram, Kaela, Velmor e Irmã Ilsa), um por classe, com um nó em `data/dialogs.json` cada. O nó tem as skills da classe **menos a skill inicial** (desde a #230), em ordem de nível, como escolhas com a ação `ensinar-skill`, o `skillId` e a condição `classId` da classe do mestre (sem `minLevel`, para a recusa por nível aparecer), e por último "Até logo." (`fechar`): Bram, Kaela e Velmor oferecem as dos níveis 5 e 10; Irmã Ilsa, Toque de Alívio (1) e Guarda Partilhada (10). A ação continua recusando com `AlreadyKnown` se for chamada para a skill inicial. Quem é de outra classe só vê "Até logo.". Os pontos `npc` estão na Vila de Tharn, gerados por `tools/gerar-zonas-rascunho.cs` (ids de objeto 5 a 8).

## Aprender (ação `ensinar-skill`)

A escolha chega ao registro de ações com o contexto (`DialogActionContext`: zona, sessão, entidade do NPC e a escolha); a ação chama `Zone.TeachSkill(sessão, NPC, skillId)`. A primeira regra que falha decide; a recusa manda `SkillLearnRejected(skillId, motivo)` **só ao jogador** e não muda nada (o diálogo continua aberto no mesmo nó):

1. Jogador morto ou fora da zona: ignorado, sem resposta.
2. Skill inexistente em `data/skills.json` → `UnknownSkill`.
3. NPC a mais de `ZoneOptions.NpcInteractRangeTiles` (3, Chebyshev; NPC fora da zona conta como longe) → `OutOfRange`.
4. Classe da skill diferente da do personagem → `WrongClass`.
5. `requiredLevel` acima do nível → `LevelTooLow`.
6. Já aprendida → `AlreadyKnown`.

Aceito: a skill entra nas aprendidas da entidade na zona, o jogador recebe `SkillLearned(skillId)` e o diálogo fecha (`DialogClosed`). Na mesma sessão, o `UseSkill` da skill aprendida já é aceito. Aprender não custa nada.

A ordem também está em `SkillLearning.Check`, pura e testável. Pelo diálogo, a regra 3 quase nunca aparece: interagir longe já dá `DialogRejected(OutOfRange)`, afastar-se fecha o diálogo no passo do movimento e a escolha com o NPC longe fecha sem chamar a ação (`docs/tecnico/npcs-e-dialogos.md`).

## Do aprendizado ao banco

- A zona guarda as aprendidas na entidade do jogador. Como os pedidos de diálogo chegam antes do passo, a zona registra cada aprendizado e o expõe em `Zone.LearnedSkills` (sessão, skill) no `Step` seguinte, como o `StatusChangedSessions`; o `GameWorld` junta as das zonas.
- O `GameStep`, depois de avançar o mundo, copia as aprendidas do passo para o personagem em jogo (`OnlineCharacter.Learn`). A cópia de salvamento (`OnlineCharacters.Snapshot`) junta também as que a zona tem e ainda não foram copiadas (aprender e desconectar no mesmo passo não perde a skill).
- Não salva na hora: a skill vai na próxima cópia, nos gatilhos de sempre (`docs/tecnico/personagens.md`).
- O `PlayerCombatant` leva as aprendidas (`LearnedSkills`, conjunto; nulo é nenhuma): vão junto na troca de zona e no renascimento.

## Gravação

- Tabela `CharacterSkills` (migração `20261202180000_AddCharacterSkills`): `CharacterId` (`bigint`, chave estrangeira para `Characters`, apaga em cascata) e `SkillId` (até 64), chave primária `(CharacterId, SkillId)`. Ver `docs/tecnico/banco.md`.
- `CharacterSnapshot.LearnedSkills`: array em ordem ordinal, na igualdade, no hash e no `ToString`.
- `EfCharacterRepository.SaveSnapshotAsync` troca as linhas de `CharacterSkills` do personagem dentro da **mesma transação** do personagem, do inventário e do equipamento; erro no meio desfaz tudo. O banco nunca é chamado na thread do ciclo.
- Carga: `ICharacterRepository.LoadSkillsAsync` (ordem ordinal). `CharacterService.EnterAsync` descarta, com uma linha de log, id que não existe em `data/skills.json` ou que é de outra classe, sem recusar a entrada; a próxima gravação o apaga. Depois, se a skill inicial da classe não está entre as aprendidas, ela é acrescentada à lista (em ordem ordinal), sem log.
- Criação: `CharacterService.CreateAsync` grava a skill inicial da classe (se houver) em `CharacterSkills`, na mesma transação do personagem, do equipamento e da missão inicial.

## Protocolo, versão 13

| Mensagem | Tag | Direção | Conteúdo |
| --- | --- | --- | --- |
| `SkillLearned` | 127 | servidor → só o jogador | `SkillId` |
| `SkillLearnRejected` | 128 | servidor → só o jogador | `SkillId` (como veio na escolha) e `Reason` (`SkillLearnRejectReason`) |
| `LearnedSkills` | 129 | servidor → só o jogador | `SkillIds`: as aprendidas, em ordem ordinal; vazio sem nenhuma; igualdade pelo conteúdo do array |

`SkillLearnRejectReason : byte`: `Unknown = 0`, `UnknownSkill = 1`, `OutOfRange = 2`, `WrongClass = 3`, `LevelTooLow = 4`, `AlreadyKnown = 5`. Na entrada no mundo, a ordem é `ServerWelcome`, os `EntitySpawned`, `PlayerStatus`, **`LearnedSkills`** e `InventoryState`. Nenhuma tag antiga mudou.

## Barra de skills no cliente

O estado fica em `Valdren.Shared.Skills.SkillBar` (puro, testado); o controle `client/SkillBar.cs` só desenha.

- **Espaços**: as aprendidas (do `LearnedSkills` e de cada `SkillLearned`); primeiro as que são skill inicial de alguma classe (assim a inicial fica no espaço 1, desde a #230), depois em ordem de `requiredLevel`, empate pela ordem do arquivo (`GameData.InBarOrder`), no máximo 5. Tecla de espaço vazio não faz nada.
- **Recarga**: começa ao receber `SkillUsed` com `CasterId` igual à própria entidade e dura `cooldownMs` da skill; o espaço fica escurecido com os segundos restantes (arredondados para cima).
- **Falta de mana**: `CurrentMp` do último `PlayerStatus` menor que `manaCost` pinta o espaço de vermelho.
- **Teclas físicas 1 a 5** (mesma posição em qualquer layout), só em jogo, vivo, sem a tela de carregamento e com a janela de diálogo escondida (com ela visível, as teclas 1 a 9 escolhem a opção do diálogo e nunca usam skill; ver `docs/tecnico/interface-de-missoes.md`):
  - `inimigo`: com um monstro no alvo, `UseSkill(skill, alvo)`; sem, recusa local "Selecione um alvo.", sem mandar nada;
  - `aliado`: o alvo se for jogador, senão o próprio;
  - `proprio`: `UseSkill(skill, própria entidade)`;
  - `area_no_chao`: entra no modo de mira.
- **Mira**: `AreaAimIndicator` desenha sob o cursor o quadrado do raio (`2r+1` tiles), branco translúcido no alcance e vermelho fora dele (`AreaAim`, Chebyshev como no servidor). Clique esquerdo no chão manda `UseSkillAtPoint(skill, x, y)` do tile e sai da mira; Esc cancela; a tecla da mesma skill cancela; a de outra skill troca. O servidor continua validando alcance, linha de visão e tile livre.
- **Esc**, em ordem (desde a #227): com a janela de diálogo visível, só a esconde; senão sai da mira; senão fecha o diário de missões; senão fecha as janelas de itens; senão limpa o alvo. Quando a conversa abre com a mira ligada, a mira sai.
- **Avisos**: `SkillRejected`, `SkillLearnRejected`, `DialogRejected`, as recusas locais, a dica da mira e "Você aprendeu <skill>." aparecem como texto curto acima da barra por 3 s (`SkillTexts`).
- **Ícones**: `client/assets/provisorio/icones/skills/<id>.png`, 32×32, gerados por `tools/gerar-icones-de-skills-provisorios.cs` (cores provisórias por classe e nível; rodar de novo grava os mesmos bytes). Licença em `docs/arte/licencas.md`.

## Janela de diálogo

Desde a 6.4, o clique esquerdo num NPC só o escolhe como alvo; o segundo clique no NPC já escolhido manda `InteractWithEntity`. Desde a #227, a tecla F conversa com o alvo (NPC ou item de coleta ao alcance) ou com o NPC mais próximo ao alcance. `DialogShown` abre a `DialogWindow` (nome, fala, um botão numerado por escolha e o rodapé com as teclas); o clique num botão, a tecla do número ou a tecla F (a primeira opção) manda `ChooseDialogOption(i)`, uma escolha por vez até a resposta. No mestre, F tenta ensinar a primeira skill oferecida (desde a #230, a primeira depois da inicial); abaixo do nível dela, o servidor recusa com `LevelTooLow` e a conversa fica aberta. `DialogClosed`, `ZoneChange`, a morte do próprio jogador e a desconexão escondem a janela. Detalhes em `docs/tecnico/npcs-e-dialogos.md` e `docs/tecnico/interface-de-missoes.md`.

## Testes

- `SkillLearningTests`: a regra pura (sucesso, cada recusa e a ordem); a ação na zona sem rede com o Bram e as skills reais (sucesso com `SkillLearned` e `DialogClosed`, classe errada, nível baixo mantendo o diálogo, já aprendida, distância com a ação chamada longe, skill inexistente, morto ou fora da zona); o fluxo do diálogo (interagir longe dá `DialogRejected(OutOfRange)`, afastar-se fecha sem aprender); aprender e usar na mesma sessão; as aprendidas na troca de zona; pelo `GameStep`, o `LearnedSkills` na entrada e a skill na cópia, inclusive aprendendo e desconectando no mesmo passo.
- `StartingSkillTests` (#230): a skill inicial de cada classe nos dados; os mestres sem ela; a inicial no espaço 1 da barra (inclusive no Healer, antes do Toque de Alívio); o combate de cada classe no nível 1 só com a inicial contra o coelho-de-chifre nível 2; a criação gravando a inicial; a correção na entrada (sem skills, com a inicial e outras, com outra e sem a inicial, classe sem inicial) e a inicial chegando à cópia de salvamento pelo `GameStep`.
- `SkillBarTests`: ordem (as iniciais primeiro), desempate, limite de 5, recarga pelo `SkillUsed` próprio, mana, ação por tipo de alvo e a conta da área.
- `SkillTextsTests`: um texto não vazio para cada valor de cada motivo de recusa e os textos provisórios.
- `SkillIconsTests`: um PNG 32×32 para cada skill de `data/skills.json` e nenhum ícone sobrando.
- `Persistence/SkillPersistenceTests` (Testcontainers): salvar e carregar, troca do conjunto, isolamento entre personagens, erro no meio sem gravação parcial, exclusão em cascata, a entrada descartando id inválido com log, o personagem novo criado e entrando com a skill inicial e a criação com nome repetido sem gravar skill. `Persistence/MigrationTests` confere a migração como a última, as colunas, a chave e a cascata.
- Ajustados: `SkillTests` (jogadores com as skills aprendidas e o caso "liberada mas não aprendida"), `DialogActionRegistryTests`, `DialogDataLoaderTests` (`skillId`), `GameDataContentTests` (os mestres), `TharnDraftZonesTests`, `WorldLoaderTests`, `MessageCodecTests`, `ProtocolTests`, `GameStepTests`, `InventoryStepTests`, `CharacterServiceTests` e `CharacterSaverTests`.

## O que fica fora

- Custo para aprender e as skills dos níveis 15 e 20.
- Arrastar skills na barra, mais de 5 espaços e teclas configuráveis.
