# Personagens (criar, listar, apagar, entrar e salvar)

Personagens das contas guardados no PostgreSQL, criados na tarefa 2.3. Cada conta tem até 4 personagens; depois do login, a sessão lista, cria ou escolhe um personagem e entra no mundo na zona e no tile salvos. Aplica a decisão 7 do plano técnico (`docs/tecnico/2026-12-01-plano-primeiro-entregavel.md`, **decidida**): banco nunca na thread do ciclo, salvamento com uma cópia imutável tirada no ciclo e gravada fora dele, ao desconectar, ao trocar de zona, a cada minuto e na parada limpa. As classes da base (DK, Arqueiro, Mago e Healer) são **decididas** em `docs/design/2026-11-30-base-do-jogo.md`. A tabela está em `docs/tecnico/banco.md`; o login, em `docs/tecnico/contas.md`.

## Fluxo

1. Handshake e login como em `docs/tecnico/contas.md`. O login aceito (`AccountResult(Login, true)`) **não** põe a sessão no mundo: ela passa a **selecionando personagem**.
2. Selecionando personagem, o servidor só aceita:
   - `ListCharactersRequest` (tag 4) → `CharacterList(CharacterSummary[])` (tag 107), com nome, classe, nível, zona, equipamento visível e aparência de cada personagem **da conta**, na ordem de criação.
   - `CreateCharacterRequest(nome, classe, aparência)` (tag 5; a aparência, `CharacterLook`, desde a versão 20) → `CharacterResult(Create, sucesso, motivo)` (tag 108). Criar não entra no mundo.
   - `DeleteCharacterRequest(nome, confirmação)` (tag 24, desde a versão 19) → `CharacterResult(Delete, sucesso, motivo)` e, aceito, logo em seguida o `CharacterList` atualizado, já sem o personagem. Nos dois casos a sessão continua selecionando. Regras em **Apagar personagem**, abaixo.
   - `EnterWorldRequest(nome)` (tag 6) → `CharacterResult(Enter, sucesso, motivo)` e, aceito, o `ServerWelcome` e os `EntitySpawned` com o **nome do personagem**.
   Qualquer outra mensagem (inclusive `MoveIntent`, `ClientHello` ou um pedido de conta) fecha a conexão.
3. O `HandshakeGate` (thread do ciclo) entrega o pedido ao `ICharacterRequests`; o `QueuedCharacterRequests` roda o `CharacterService` fora do ciclo (`Task.Run`) e devolve o resultado pela `CommandQueue` como o item `CharacterCompleted`. Durante o pedido (**pedido de personagem em curso**), qualquer mensagem do cliente fecha a conexão, como na verificação da conta. Falha inesperada vira `RejectReason.Unknown`, com log só do tipo da exceção.
4. Falha ao **listar** (erro do banco) não tem resposta própria: o servidor envia `ServerReject(Unknown)` e fecha. Nas outras falhas, a sessão continua selecionando.
5. Entrada aceita: o gate confere, na chegada do resultado, se o personagem já está no jogo em outra sessão (`CharacterInUse`), como a conta em uso. O personagem fica reservado até o `Disconnected` da sessão. A reserva fica em `CharacterReservations` (`src/Valdren.Server/Characters/`), segura entre threads; o `Program.cs` cria uma só instância e a passa ao `HandshakeGate` e ao `CharacterService`, que a consulta ao apagar. Então o `GameStep` põe a sessão no mundo com `GameWorld.JoinAt` e a registra em `OnlineCharacters`.
6. Dentro do jogo, mensagens de entrada ou de personagem repetidas fecham a conexão.
7. Prazos: o login continua com **60 s** desde a conexão; a seleção tem prazo próprio, de **5 min** desde o login aceito (inclusive com pedido em curso).

`Protocol.Version` subiu para **5**. Motivos novos de `RejectReason`: `CharacterLimitReached = 8`, `InvalidClass = 9`, `CharacterInUse = 10` e `CharacterNotFound = 11`; `InvalidName` e `NameInUse` passam a valer para o nome do personagem. Enum novo `CharacterOperation` (`Create = 0`, `Enter = 1`). `CharacterSummary` é `[MemoryPackable]`, mas não é mensagem (fica fora da união). As tags 0 a 3 e 100 a 106 não mudaram, e o `ClientHello` continua só com a versão.

`Protocol.Version` subiu de 18 para **19** (issue #154): entra `DeleteCharacterRequest(Name, ConfirmName)` (tag 24), `CharacterOperation` ganha `Delete = 2`, `RejectReason` ganha `DeleteConfirmationMismatch = 12` e `CharacterSummary` passa a levar `VisibleEquipment`. Nenhuma tag nem valor antigo mudou.

`Protocol.Version` subiu de 19 para **20** (issue #155): entra o record `CharacterLook(GenderId, SkinToneId, HairstyleId, HairColorId)` (`[MemoryPackable]`, fora da união, como o `CharacterSummary`) no `CreateCharacterRequest` (`Look`), no `CharacterSummary` (`Look`, último campo) e no `EntityAppearance` (`Look`), e `RejectReason` ganha `InvalidAppearance = 13`. Nenhuma tag nem valor antigo mudou (inclusive `DeleteConfirmationMismatch = 12` e a tag 24 do `DeleteCharacterRequest`).

## Aparência (issue #155)

As opções são **decididas** (#135, `docs/design/2026-11-30-base-do-jogo.md`): gênero, tom de pele, penteado e cor do cabelo, escolhidos na criação e **fixos** depois dela. Os valores ficam em `data/appearance.json` (formato em `docs/tecnico/formato-de-dados.md`); os ids e nomes são provisórios (`docs/design/2026-12-03-valores-provisorios-aparencia.md`). O banco e o protocolo guardam e mandam os **ids**; o valor `lpc` de cada id só serve ao cliente para achar a pasta da camada (`AppearancePaths`).

- **Criação**: `CharacterService.CreateAsync(conta, nome, classe, aparência)` confere, depois da classe e antes do limite por conta (sem consultar o banco), se a aparência não é nula e se cada um dos quatro ids existe em `data/appearance.json` **na opção certa**, com comparação exata (`CharacterLooks.IsValid`): `Masculino` não é `masculino`, e o id de uma pele no campo do gênero também é recusado. Qualquer falha dá `CharacterResult(Create, false, InvalidAppearance)` e nada é gravado. Aceita, grava os quatro ids nas colunas de `Characters`. Ordem completa das recusas: nome, classe, aparência, limite, nome em uso.
- **Lista**: cada `CharacterSummary` leva o `Look` do personagem.
- **Entrada**: o `LoadedCharacter` leva o `Look`; o `GameStep` o põe no `PlayerCombatant`, a entidade da zona o guarda, e o `EntityAppearance` (enviado logo depois do `EntitySpawned` de cada jogador e a cada troca de equipamento, como antes) o leva junto com os 8 espaços. Troca de zona e renascimento preservam o `Look` (vai no `PlayerCombatant` da saída). Não há mensagem nova.
- **Id salvo que sumiu de `data/`** (alguém tirou a opção do arquivo): na listagem e na entrada, o id vira o padrão da opção (`CharacterLooks.Sanitize`, padrões em `CharacterLookDefaults`), com uma linha de log por id (`Aparência '<id>' do personagem <n> trocada pelo padrão: ...`). Não recusa a listagem nem a entrada, porque mudar `data/` não pode trancar o personagem, e o banco **não** é reescrito.
- **Gravação**: a aparência não muda depois da criação. A gravação periódica (`SaveSnapshotAsync`) não toca essas colunas e o `CharacterSnapshot` não mudou; apagar o personagem apaga a linha inteira.
- **Personagens antigos**: a migração `AddCharacterAppearance` acrescenta as quatro colunas `NOT NULL` com o valor padrão (ver `docs/tecnico/banco.md`), então quem foi criado antes fica com a aparência padrão.
- **Cliente**: até a tela de criação nova (#157), o cliente manda a aparência padrão (`CharacterLookDefaults.Look`) e não usa o `Look` recebido; o desenho do boneco com a aparência fica para a #158.

## CharacterSummary

`CharacterSummary(Name, ClassId, Level, ZoneId, VisibleEquipment, Look)`. `VisibleEquipment` são **8 ids** de item, na ordem de `EquipmentSlot` (mão principal, mão secundária, elmo, torso, perna, luva, bota, capa), para a tela de seleção desenhar o boneco com o que ele usa. O id entra só se o item existe em `data/items.json`, é do tipo equipamento e tem `visual` (o que o `CharacterLayers.Compose` desenha); espaço vazio, item inexistente e item sem `visual` viram `""`. A regra é a função pura `VisibleEquipment.FromEntries` (`src/Valdren.Shared/Items/`). A igualdade do record compara o conteúdo do array (ordinal).

- A listagem lê o equipamento de **todos** os personagens da conta numa única consulta (`ICharacterRepository.LoadEquipmentByAccountAsync`, junção de `CharacterEquipment` com `Characters` filtrada pela conta), sem uma consulta por personagem.
- Equipamento salvo inválido **não** derruba a listagem: linha com espaço fora de 0–7 é ignorada e item inválido vira `""`, sem log. Só a entrada no mundo recusa equipamento inválido, como antes.
- Um personagem recém-criado lista o equipamento inicial da classe.
- `Look` é a aparência do corpo (gênero, pele, penteado e cor do cabelo), escolhida na criação (seção **Aparência**, acima). A igualdade do record também compara o `Look`.

## Apagar personagem

`CharacterService.DeleteAsync(conta, nome, confirmação)`, nesta ordem:

1. Nome fora de `CharacterNameRules`: `CharacterNotFound`, sem consultar o banco.
2. Confirmação diferente do nome: `DeleteConfirmationMismatch`, sem consultar o banco. A comparação é por `CharacterNameRules.Normalize`, sem diferença de caixa (a mesma regra do nome); nula ou vazia também é diferença.
3. Personagem inexistente ou de outra conta: `CharacterNotFound` (não revela que o nome existe noutra conta).
4. Personagem reservado como no mundo (`CharacterReservations`): `CharacterInUse`. Não há corrida entre essa conferência e o apagar: a conta só tem uma sessão, e essa sessão está com o pedido em curso, então nenhum personagem da conta entra no mundo nesse meio-tempo.
5. Espera as gravações pendentes dele (`CharacterSaver.WaitForAsync`), como na entrada, para uma cópia atrasada não gravar depois do apagar.
6. `ICharacterRepository.DeleteAsync`: apaga a linha de `Characters` (`ExecuteDeleteAsync`); inventário, equipamento, skills e missões ativas e concluídas saem pela cascata do banco (ver `docs/tecnico/banco.md`). Se a linha já não existia, `CharacterNotFound`.
7. Lista de novo e devolve a lista atualizada, que o gate envia como `CharacterList` logo depois do `CharacterResult(Delete, true, Unknown)`.

Falha do banco vira `RejectReason.Unknown`, com a linha de log `Falha no banco ao apagar personagem: <tipo>: <mensagem>` (sem a string de conexão). Apagar não tem volta. `DeleteCharacterRequest` dentro do jogo fecha a conexão, como os outros pedidos de entrada, e qualquer mensagem durante o pedido em curso também.

## Regras

- **Nome**: as regras de `CharacterNameRules` (3 a 16 caracteres, só `A-Z`, `a-z`, `0-9`). Único no **servidor inteiro** sem diferença de caixa: o banco guarda o nome normalizado (`CharacterNameRules.Normalize`, `ToUpperInvariant`, seguro porque o nome é só ASCII) com índice único. `Ana` e `ANA` em contas diferentes: a segunda criação recebe `NameInUse`. A corrida de duas criações ao mesmo tempo é decidida pelo índice.
- **Classe**: só os ids de `data/classes.json` (hoje `dk`, `arqueiro`, `mago` e `healer`), com comparação exata; `DK`, vazio ou qualquer outro texto dá `InvalidClass`. O `CharacterService` recebe o `GameData` carregado ao subir o servidor (ver `docs/tecnico/formato-de-dados.md`).
- **Limite por conta**: `CharacterNameRules.MaxCharactersPerAccount` (4), conferido por contagem antes de inserir; o 5º recebe `CharacterLimitReached`. Não há corrida dentro da mesma conta: a conta só tem uma sessão por vez, e a sessão só um pedido em curso.
- **Personagem novo**: nível 1, experiência 0, zona `vila-de-tharn`, no tile do ponto `entrada` dessa zona (lido do mundo carregado ao subir), vida e mana cheias (`CurrentHp` e `CurrentMp` gravados com os máximos do nível 1 da classe, pelo `StatCalculator`), `CreatedAt` e `LastSeenAt` em UTC. Desde a tarefa 5.2, nasce vestindo o `startingEquipment` da classe (`data/classes.json`), com o inventário vazio, e a vida e a mana cheias já incluem os bônus desse equipamento; o personagem e o equipamento inicial são gravados numa única transação (ver `docs/tecnico/equipamento.md`).
- **Entrar**: o personagem precisa ser da conta; de outra conta, inexistente ou com nome fora das regras dá `CharacterNotFound`. O nome do pedido é comparado sem diferença de caixa.
- **Posição na entrada**: a zona e o tile salvos, se a zona está carregada e o tile está dentro da grade e livre; senão, a `entrada` da zona inicial (`vila-de-tharn`).
- **Último acesso** (`LastSeenAt`): atualizado ao entrar no mundo e a cada gravação.

## Atributos, vida e mana (tarefa 3.2)

Atributos fixos por classe e nível, sem distribuição de pontos (decisão da base, estilo Lineage 2, **decidida** em `docs/design/2026-11-30-base-do-jogo.md`). Os números ficam em `data/classes.json` e são provisórios (`docs/design/2026-12-02-valores-provisorios-atributos.md`).

- **Cálculo**: `StatCalculator.Compute(classe, nível, modificadores)` em `src/Valdren.Shared/Stats/`, puro (sem rede, banco nem relógio): `nível 1 + ganho × (nível − 1) + soma dos modificadores`, com nível de 1 a 30 (fora disso, `ArgumentOutOfRangeException`). Depois da soma, vida e mana máximas, intervalo e alcance do ataque têm piso 1 e os demais piso 0. Os modificadores são `CharacterStats`; desde a 5.2, o servidor passa a soma dos bônus do equipamento (`Equipment.TotalBonuses`) na entrada, ao equipar ou desequipar e na subida de nível (ver `docs/tecnico/equipamento.md`).
- **Entrada**: o `CharacterService.EnterAsync` leva `CurrentHp` e `CurrentMp` salvos no `LoadedCharacter`. Classe que não existe mais em `data/` ou nível fora de 1..30 recusa a entrada com `RejectReason.Unknown` e uma linha de log (o `GameStep` repete a conferência e, se falhar, fecha a sessão sem pôr no mundo, para nunca deixar exceção escapar no ciclo). No `GameStep`, os atributos são calculados e a vida e a mana viram um `Vitals`: nulo (personagem anterior à coluna) entra cheio, acima do máximo é cortado, 0 ou negativo fica em 0 (e, desde a 3.5, quem entra com vida 0 vai para o ponto de renascimento cheio; ver abaixo). O estado fica no `OnlineCharacter`, não na entidade da zona; por isso a troca de zona não precisa levar nada novo.
- **Regeneração**: a cada `GameStep.RegenInterval` (1 s pelo relógio do ciclo, **PROVISÓRIO**), cada personagem em jogo recebe um pulso. Em unidades de 1/40 de ponto, o acumulador ganha `regenTenths × 4` fora de combate e `regenTenths × 1` em combate (um quarto, **PROVISÓRIO**, `Vitals.InCombatFactor`); a cada 40 unidades, +1 ponto. Fora de combate o ganho é `regenTenths / 10` por segundo. Ao chegar no máximo, o valor fica no máximo e o acumulador zera. O combate é o `InCombat` da entidade na zona, lido no momento do pulso (hoje só mudado por `Zone.SetInCombat` nos testes).
- **`PlayerStatus` (tag 109)**: nível, experiência, vida e mana atuais e máximas, ataque físico e mágico, defesa física e mágica, intervalo e alcance do ataque e as duas regenerações. Enviado logo depois do `ServerWelcome` (e dos `EntitySpawned` da entrada) e, no fim de cada passo, só para o personagem cujo estado mudou naquele passo: regeneração, dano de monstro, ganho de experiência, subida de nível, morte e renascimento. Um passo sem mudança não envia nada, e a troca de zona por saída não reenvia. O cliente ainda ignora a mensagem (as barras são da tarefa 3.6).
- **Experiência** (tarefa 3.5): é sempre a experiência **dentro do nível atual**, de 0 até `experienceToNext(nível) − 1` de `data/levels.json`; no nível 30 fica 0. Vale para o `OnlineCharacter`, o `PlayerStatus`, a cópia de salvamento e a coluna `Characters.Experience` (sem migração nova: personagens existentes estão no nível 1 com experiência 0). Ganho, subida de nível, morte e renascimento estão em `docs/tecnico/progressao.md`.
- **Entrar com vida 0** (desconectou morto, tarefa 3.5): o personagem entra direto no ponto de renascimento do mundo (o primeiro ponto `renascimento` da zona inicial; sem ele, a `entrada`), com vida e mana cheias e sem nova perda de experiência (a perda já foi aplicada e salva na morte).
- `Protocol.Version` subiu para **6** na 3.2 e hoje está em **20** (issue #155, aparência do personagem). As tags 0–6 e 100–108 não mudaram.

## Salvamento

- O ciclo monta uma cópia imutável, `CharacterSnapshot` (id, zona, x, y, nível, experiência, vida e mana atuais, momento, o inventário inteiro, um array de `InventoryEntry` montado no ciclo por `Inventory.ToEntries`, nunca a lista viva, o equipamento inteiro, um array de `EquipmentEntry` montado por `Equipment.ToEntries`, e as skills aprendidas, `LearnedSkills`, um array de ids em ordem ordinal), com os dados de `OnlineCharacters` e a posição do `GameWorld`, e a entrega ao `CharacterSaver`. As skills aprendidas com o mestre passam da zona ao `OnlineCharacter` no fim do passo (`GameWorld.LearnedSkills`); a cópia junta também as que a zona tem e o personagem em jogo ainda não copiou (aprendeu e desconectou no mesmo passo). O banco nunca é chamado no `GameStep`, no `HandshakeGate`, no `GameWorld` nem no `FixedTickLoop`.
- **Gatilhos**:
  1. `Disconnected` de sessão em jogo: a cópia sai antes de a sessão deixar a zona.
  2. Troca de zona: o `GameWorld.Step` expõe as sessões transferidas (`Transfers`) e o `GameStep` tira a cópia com a zona e o tile de chegada.
  3. A cada `GameStep.CharacterSaveInterval` (60 s, pelo relógio do ciclo): cópia de todos os personagens em jogo.
  4. Progresso (tarefa 3.5): subida de nível, morte (já com a experiência depois da perda e vida 0) e renascimento (já no ponto de renascimento, cheio).
  5. Missões (tarefa 6.2): aceitar, entregar e abandonar missão salvam no passo em que acontecem (`GameWorld.QuestSaveSessions`); o avanço de objetivo vai nos gatilhos de sempre. A cópia leva as missões ativas com o progresso (`ActiveQuests`) e as concluídas (`CompletedQuests`); ver `docs/tecnico/missoes.md`.
  6. Parada limpa (Ctrl+C): depois que o ciclo para e antes de `server.StopAsync()`, `ShutdownSave.RunAsync` tira a cópia de todos (`GameStep.SnapshotAll`) e espera o gravador (`CharacterSaver.FlushAsync`) até o prazo; o console mostra quantos foram salvos e, se o prazo acabar, quantos ficaram sem salvar.
- **A mais nova vence**: por personagem, há no máximo uma gravação em andamento e uma única cópia "próxima"; uma cópia nova substitui a que ainda não começou. As gravações do mesmo personagem rodam em série; personagens diferentes, em paralelo. Cada gravação abre um `DbContext` curto e **uma transação**: atualiza zona, tile, nível, experiência, `CurrentHp`, `CurrentMp` e `LastSeenAt` do personagem e troca o inventário, o equipamento, as skills aprendidas e as missões inteiros (apaga as linhas de `CharacterItems`, `CharacterEquipment`, `CharacterSkills`, `CharacterQuests` e `CharacterCompletedQuests` do personagem e insere as da cópia). Personagem inexistente desfaz tudo e devolve `false`; qualquer erro no meio desfaz tudo (nada fica gravado pela metade) e sobe para o `CharacterSaver`, que registra a falha. Mover item no inventário, equipar, desequipar e aprender skill não salvam na hora: a cópia sai nos gatilhos acima.
- **Sair e entrar logo em seguida**: a carga para entrar espera as gravações pendentes daquele personagem (`CharacterSaver.WaitForAsync`) antes de ler o banco, então nunca lê posição velha nem inventário velho.
- **Inventário salvo inválido** (item que não existe em `data/items.json`, espaço fora de 0–29, espaço repetido, quantidade menor que 1 ou maior que a pilha do item): a entrada é recusada com `RejectReason.Unknown` e uma linha de log com o id do personagem e o problema. O item nunca é descartado em silêncio, porque a próxima gravação o apagaria do banco. Regras do inventário em `docs/tecnico/inventario.md`.
- **Equipamento salvo inválido** (espaço fora de 0–7 ou repetido, item que não existe ou não é equipamento, item de outro espaço, mão secundária com arma de duas mãos): mesma regra do inventário, com o log `equipamento inválido`. Regras em `docs/tecnico/equipamento.md`.
- **Skills aprendidas** (tarefa 4.3): a entrada lê as linhas de `CharacterSkills` (`ICharacterRepository.LoadSkillsAsync`, em ordem ordinal) depois das gravações pendentes e as entrega no `LoadedCharacter.LearnedSkills`. Ao contrário do inventário, id que não existe em `data/skills.json` ou que é de outra classe **não recusa a entrada**: é descartado com uma linha de log (`Skill '<id>' do personagem <n> descartada: ...`), porque mudar `data/` não pode trancar o personagem; a próxima gravação o apaga. Na entrada, o jogador recebe o `LearnedSkills` logo depois do primeiro `PlayerStatus` (lista vazia sem nenhuma). Regras em `docs/tecnico/mestres-e-barra-de-skills.md`.
- Falha de gravação é registrada (só o tipo do erro) e não para as gravações seguintes do personagem.

## Cliente (telas da tarefa 2.4)

Três telas, cada uma numa cena própria em `client/Screens/` com script C# próprio, só com controles nativos do Godot. As telas não conhecem a rede: expõem eventos C# e métodos para aviso, lista e travar/destravar botões; `client/Main.cs` instancia as três (em `client/Main.tscn`) e conduz o fluxo. O protocolo e o servidor não mudaram (`Protocol.Version` continua 5).

1. **Login** (`LoginScreen`): Servidor (`127.0.0.1`), Porta (`7700`), Usuário, Senha mascarada, **Entrar** e **Criar conta**. Valida antes de conectar, nesta ordem: servidor vazio, porta 1–65535, `AccountRules.IsValidUsername`, `AccountRules.IsValidPassword`. Enter em qualquer campo = Entrar. Criar conta envia `CreateAccountRequest` e, aceita, o login na mesma conexão. Recusa de conta ou `ServerReject` fecha a conexão e volta ao login com o motivo, com o campo de senha limpo.
2. **Lista** (`CharacterListScreen`): depois do `AccountResult(Login, true)`, o cliente envia `ListCharactersRequest` e mostra cada personagem numa linha de `ItemList` ("Nome — Classe — Nível N — Zona"), com o primeiro selecionado. **Entrar** (ou Enter / duplo clique no item) envia `EnterWorldRequest`; recusa mostra o motivo na lista, e a sessão continua. **Criar personagem** abre a criação; fica desabilitado com `CharacterNameRules.MaxCharactersPerAccount` personagens, com o aviso de limite. Lista vazia mostra que a conta ainda não tem personagem.
3. **Criação** (`CharacterCreateScreen`): Nome (até 16 caracteres) e um botão por classe de `data/classes.json` (embutido no cliente, na ordem do arquivo), criados em código num `ButtonGroup`, cada um com nome, papel e arma dos dados; a primeira classe vem marcada. Sem dados válidos, a tela mostra "Não foi possível ler os dados do jogo." e Criar fica desabilitado. Valida com `CharacterNameRules.IsValid` antes de enviar. Enter no nome = **Criar**; Esc ou **Voltar** volta à lista sem enviar nada. Criação aceita volta à lista refeita, com o personagem novo selecionado (sem diferença de caixa); recusada, fica na criação com o motivo e os campos preservados.
4. **Entrar no mundo**: no `ServerWelcome`, as telas somem e o jogo segue (zona, câmera, minimapa, tecla M); o campo de senha é limpo.
5. **Queda**: `ConnectFailed`, `ConnectionClosed` ou `ServerReject` em qualquer etapa (inclusive o prazo de 5 min da seleção) fecha a conexão e volta ao login com o motivo.
6. Enquanto um pedido espera resposta, os botões da tela atual ficam desabilitados, com o aviso "Aguarde...": um pedido por vez, porque o servidor fecha a conexão se chegar mensagem durante pedido em curso.

Tab passa de campo pela navegação de foco nativa (ordem da cena); cada tela põe o foco no primeiro controle ao abrir. Os textos de recusa ficam em `Valdren.Shared` (`RejectReasonTexts`, com teste de que todo `RejectReason` tem texto); nomes de classe vêm de `data/classes.json` (`ClientGameData`) e nomes de zona, de `ZoneDisplayNames`.

## Valores provisórios

Valores técnicos e textos (nível 1 e experiência 0 vêm da issue). Ficam em constantes marcadas com **PROVISÓRIO** no código; os números de balanceamento dos atributos ficam em `data/classes.json` e no documento de design próprio.

| Valor | Escolha | Onde | Motivo |
| --- | --- | --- | --- |
| Personagens por conta | 4 | `CharacterNameRules.MaxCharactersPerAccount` | Fixado na issue como provisório. |
| Intervalo do salvamento periódico | 60 s | `GameStep.CharacterSaveInterval` | "A cada minuto" da decisão 7 do plano técnico. |
| Pulso da regeneração | 1 s | `GameStep.RegenInterval` | Regeneração "por segundo" literal; no máximo um `PlayerStatus` por segundo pela regeneração. |
| Regeneração em combate | Um quarto da regeneração fora de combate | `Vitals.InCombatFactor` | Fixado na issue como provisório. |
| Atributos das classes | Tabela de `docs/design/2026-12-02-valores-provisorios-atributos.md` | `data/classes.json` | Proposta a revisar pelo Lucas. |
| Prazo do salvamento na parada limpa | 10 s | `ShutdownSave.DefaultTimeout` | Dá tempo de gravar dezenas de personagens com `DbContext` curto sem segurar o Ctrl+C indefinidamente; passado o prazo, o console avisa quantos ficaram sem salvar. |
| Prazo de conexão até o login | 60 s (sem mudança, agora só até o login aceito) | `HandshakeGate.DefaultLoginTimeout` | Mantém a regra de `docs/tecnico/contas.md`; a seleção ganha prazo próprio. |
| Prazo da seleção de personagem | 5 min, desde o login aceito | `HandshakeGate.DefaultCharacterSelectTimeout` | A tela de criação (2.4) exige tempo para digitar; sem prazo, uma sessão autenticada ficaria aberta para sempre fora do mundo. |
| Tamanhos de coluna | `Name`/`NormalizedName` 16 (de `CharacterNameRules.MaxLength`), `ClassId` 16, `ZoneId` 64 | `ValdrenDbContext` | Cobrem as regras atuais com folga. |
| Espaços do inventário | 30 | `Inventory.SlotCount` | Fixado na issue 5.1 como provisório. |
| Tamanho da coluna do item | `ItemId` 64 | `ValdrenDbContext.ItemIdMaxLength` | Igual ao `ZoneIdMaxLength`; cobre os ids de item com folga. |
| Textos de recusa | `InvalidName`: "Nome de personagem inválido. Use de 3 a 16 letras ou números."; `NameInUse`: "Esse nome de personagem já está em uso."; `CharacterLimitReached`: "Essa conta já tem o máximo de personagens."; `InvalidClass`: "Classe inválida."; `CharacterInUse`: "Esse personagem já está no jogo."; `CharacterNotFound`: "Personagem não encontrado."; `Unknown`: "O servidor recusou a entrada." | `src/Valdren.Shared/RejectReasonTexts.cs` | Mesmo tom e forma dos textos de conta; na 2.4 só mudaram de lugar e ganharam teste. |
| Nome, papel e arma das classes | DK: "Tanque e dano corpo a corpo", "Espada e escudo"; Arqueiro: "Dano físico à distância", "Arco (duas mãos)"; Mago: "Dano mágico em área", "Cajado (duas mãos)"; Healer: "Cura e buffs", "Cetro e escudo" | `data/classes.json` | Copiados da tabela de classes **decidida** em `docs/design/2026-11-30-base-do-jogo.md`; "DK" segue como nome de trabalho. Passaram para `data/` na 3.1. |
| Nome de exibição das zonas | `vila-de-tharn` → "Vila de Tharn"; `pastos-do-moinho` → "Pastos do Moinho"; `vau-do-tharn` → "Vau do Tharn"; `colinas-do-vigia` → "Colinas do Vigia"; `granjas-queimadas` → "Granjas Queimadas"; `orla-da-mata` → "Orla da Mata"; outro id → o próprio id | `src/Valdren.Shared/ZoneDisplayNames.cs` | Nomes **decididos** em `docs/design/2026-12-01-regiao-campos-de-tharn.md`; o fallback evita quebrar com zonas novas. |
| Linha da lista | "Nome — Classe — Nível N — Zona" | `client/PlayerMessages.cs` | Os quatro campos numa linha só de `ItemList`. |
| Botão de classe na criação | "Classe — Papel — Arma" | `client/PlayerMessages.cs` | Mostra os três textos da classe num controle nativo só. |
| Textos das telas | Lista vazia: "Esta conta ainda não tem personagens. Crie o primeiro."; limite: "Limite de 4 personagens por conta atingido."; nome inválido antes de enviar: "Nome inválido. Use de 3 a 16 letras ou números."; espera: "Aguarde..." | `client/PlayerMessages.cs` | Orientam o próximo passo, no mesmo tom dos outros avisos; o limite e o tamanho do nome saem das constantes de `CharacterNameRules`. |
| Rótulos | "Servidor", "Porta", "Usuário", "Senha", "Entrar", "Criar conta", "Personagens", "Criar personagem", "Nome", "Classe", "Criar", "Voltar" | `client/Screens/*.tscn` | Rótulos diretos em pt-BR. |
| Classe marcada por padrão | A primeira de `data/classes.json` (DK) | `client/Screens/CharacterCreateScreen.cs` | Sempre há uma classe válida escolhida. |
| Depois de criar | Volta à lista com o novo personagem selecionado (não entra direto) | `client/Main.cs` | O jogador confere antes de entrar. |
| Texto de `DeleteConfirmationMismatch` | "O nome digitado não confere com o do personagem." | `src/Valdren.Shared/RejectReasonTexts.cs` | Mesmo tom e forma dos textos de recusa de personagem já existentes. |
| Comparação da confirmação do apagar | Sem diferença de caixa (`CharacterNameRules.Normalize`) | `CharacterService.DeleteAsync` | Mesma regra que o nome já segue em entrar e criar; o jogador não erra por maiúscula. |
| O que conta como "visível" no resumo | Item existente, do tipo equipamento e com `visual`; os outros viram `""` | `VisibleEquipment.FromEntries` | É exatamente o que o `CharacterLayers.Compose` desenha no boneco. |
| Ids e nomes das 18 opções de aparência | Tabela de `docs/design/2026-12-03-valores-provisorios-aparencia.md` (por exemplo `masculino` "Masculino", `pele-clara` "Clara", `cabelo-castanho` "Castanho") | `data/appearance.json` | Ids com o prefixo da opção, únicos e legíveis no banco; nomes descritivos em pt-BR. Proposta a revisar pelo Lucas. |
| Aparência padrão (personagens antigos, cliente até a #157, id sumido de `data/`) | `masculino`, `pele-clara`, `penteado-liso`, `cabelo-castanho` | `CharacterLookDefaults` e o valor padrão das colunas | Repete o boneco de antes (corpo `male`, pele `light`, cabelo `plain`); `chestnut` é o castanho mais neutro das 6 cores. |
| Texto de `InvalidAppearance` | "Aparência inválida." | `src/Valdren.Shared/RejectReasonTexts.cs` | Mesmo tom de "Classe inválida.". |
| Tamanho das colunas de aparência | 64 | `ValdrenDbContext.AppearanceIdMaxLength` | Igual às outras colunas de id. |
| Ordem da conferência na criação | Nome, classe, aparência, limite, nome em uso | `CharacterService.CreateAsync` | Tudo o que não precisa do banco vem antes. |

## Pendências

- A tela de seleção nova (#156) é quem vai usar o apagar, o equipamento visível e a aparência; o cliente atual ainda não mostra nenhum dos três.
- A escolha da aparência na tela de criação é da #157, e o desenho do boneco com ela, da #158; até lá o cliente cria com a aparência padrão.
