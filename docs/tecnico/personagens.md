# Personagens (criar, listar, entrar e salvar)

Personagens das contas guardados no PostgreSQL, criados na tarefa 2.3. Cada conta tem até 4 personagens; depois do login, a sessão lista, cria ou escolhe um personagem e entra no mundo na zona e no tile salvos. Aplica a decisão 7 do plano técnico (`docs/tecnico/2026-12-01-plano-primeiro-entregavel.md`, **decidida**): banco nunca na thread do ciclo, salvamento com uma cópia imutável tirada no ciclo e gravada fora dele, ao desconectar, ao trocar de zona, a cada minuto e na parada limpa. As classes da base (DK, Arqueiro, Mago e Healer) são **decididas** em `docs/design/2026-11-30-base-do-jogo.md`. A tabela está em `docs/tecnico/banco.md`; o login, em `docs/tecnico/contas.md`.

## Fluxo

1. Handshake e login como em `docs/tecnico/contas.md`. O login aceito (`AccountResult(Login, true)`) **não** põe a sessão no mundo: ela passa a **selecionando personagem**.
2. Selecionando personagem, o servidor só aceita:
   - `ListCharactersRequest` (tag 4) → `CharacterList(CharacterSummary[])` (tag 107), com nome, classe, nível e zona de cada personagem **da conta**, na ordem de criação.
   - `CreateCharacterRequest(nome, classe)` (tag 5) → `CharacterResult(Create, sucesso, motivo)` (tag 108). Criar não entra no mundo.
   - `EnterWorldRequest(nome)` (tag 6) → `CharacterResult(Enter, sucesso, motivo)` e, aceito, o `ServerWelcome` e os `EntitySpawned` com o **nome do personagem**.
   Qualquer outra mensagem (inclusive `MoveIntent`, `ClientHello` ou um pedido de conta) fecha a conexão.
3. O `HandshakeGate` (thread do ciclo) entrega o pedido ao `ICharacterRequests`; o `QueuedCharacterRequests` roda o `CharacterService` fora do ciclo (`Task.Run`) e devolve o resultado pela `CommandQueue` como o item `CharacterCompleted`. Durante o pedido (**pedido de personagem em curso**), qualquer mensagem do cliente fecha a conexão, como na verificação da conta. Falha inesperada vira `RejectReason.Unknown`, com log só do tipo da exceção.
4. Falha ao **listar** (erro do banco) não tem resposta própria: o servidor envia `ServerReject(Unknown)` e fecha. Nas outras falhas, a sessão continua selecionando.
5. Entrada aceita: o gate confere, na chegada do resultado, se o personagem já está no jogo em outra sessão (`CharacterInUse`), como a conta em uso. O personagem fica reservado até o `Disconnected` da sessão. Então o `GameStep` põe a sessão no mundo com `GameWorld.JoinAt` e a registra em `OnlineCharacters`.
6. Dentro do jogo, mensagens de entrada ou de personagem repetidas fecham a conexão.
7. Prazos: o login continua com **60 s** desde a conexão; a seleção tem prazo próprio, de **5 min** desde o login aceito (inclusive com pedido em curso).

`Protocol.Version` subiu para **5**. Motivos novos de `RejectReason`: `CharacterLimitReached = 8`, `InvalidClass = 9`, `CharacterInUse = 10` e `CharacterNotFound = 11`; `InvalidName` e `NameInUse` passam a valer para o nome do personagem. Enum novo `CharacterOperation` (`Create = 0`, `Enter = 1`). `CharacterSummary` é `[MemoryPackable]`, mas não é mensagem (fica fora da união). As tags 0 a 3 e 100 a 106 não mudaram, e o `ClientHello` continua só com a versão.

## Regras

- **Nome**: as regras de `CharacterNameRules` (3 a 16 caracteres, só `A-Z`, `a-z`, `0-9`). Único no **servidor inteiro** sem diferença de caixa: o banco guarda o nome normalizado (`CharacterNameRules.Normalize`, `ToUpperInvariant`, seguro porque o nome é só ASCII) com índice único. `Ana` e `ANA` em contas diferentes: a segunda criação recebe `NameInUse`. A corrida de duas criações ao mesmo tempo é decidida pelo índice.
- **Classe**: `CharacterClasses` (em `Valdren.Shared`) aceita exatamente `dk`, `arqueiro`, `mago` e `healer`, com comparação exata; `DK`, vazio ou qualquer outro texto dá `InvalidClass`. A lista fica em código até a tarefa 3.1, que a passa para `data/`.
- **Limite por conta**: `CharacterNameRules.MaxCharactersPerAccount` (4), conferido por contagem antes de inserir; o 5º recebe `CharacterLimitReached`. Não há corrida dentro da mesma conta: a conta só tem uma sessão por vez, e a sessão só um pedido em curso.
- **Personagem novo**: nível 1, experiência 0, zona `vila-de-tharn`, no tile do ponto `entrada` dessa zona (lido do mundo carregado ao subir), `CreatedAt` e `LastSeenAt` em UTC.
- **Entrar**: o personagem precisa ser da conta; de outra conta, inexistente ou com nome fora das regras dá `CharacterNotFound`. O nome do pedido é comparado sem diferença de caixa.
- **Posição na entrada**: a zona e o tile salvos, se a zona está carregada e o tile está dentro da grade e livre; senão, a `entrada` da zona inicial (`vila-de-tharn`).
- **Último acesso** (`LastSeenAt`): atualizado ao entrar no mundo e a cada gravação.

## Salvamento

- O ciclo monta uma cópia imutável, `CharacterSnapshot` (id, zona, x, y, nível, experiência, momento), com os dados de `OnlineCharacters` e a posição do `GameWorld`, e a entrega ao `CharacterSaver`. O banco nunca é chamado no `GameStep`, no `HandshakeGate`, no `GameWorld` nem no `FixedTickLoop`.
- **Gatilhos**:
  1. `Disconnected` de sessão em jogo: a cópia sai antes de a sessão deixar a zona.
  2. Troca de zona: o `GameWorld.Step` expõe as sessões transferidas (`Transfers`) e o `GameStep` tira a cópia com a zona e o tile de chegada.
  3. A cada `GameStep.CharacterSaveInterval` (60 s, pelo relógio do ciclo): cópia de todos os personagens em jogo.
  4. Parada limpa (Ctrl+C): depois que o ciclo para e antes de `server.StopAsync()`, `ShutdownSave.RunAsync` tira a cópia de todos (`GameStep.SnapshotAll`) e espera o gravador (`CharacterSaver.FlushAsync`) até o prazo; o console mostra quantos foram salvos e, se o prazo acabar, quantos ficaram sem salvar.
- **A mais nova vence**: por personagem, há no máximo uma gravação em andamento e uma única cópia "próxima"; uma cópia nova substitui a que ainda não começou. As gravações do mesmo personagem rodam em série; personagens diferentes, em paralelo. Cada gravação abre um `DbContext` curto e atualiza só zona, tile, nível, experiência e `LastSeenAt`.
- **Sair e entrar logo em seguida**: a carga para entrar espera as gravações pendentes daquele personagem (`CharacterSaver.WaitForAsync`) antes de ler o banco, então nunca lê posição velha.
- Falha de gravação é registrada (só o tipo do erro) e não para as gravações seguintes do personagem.

## Cliente (até a tarefa 2.4)

Ajuste mínimo para continuar jogável: depois do `AccountResult(Login, true)`, o cliente envia `ListCharactersRequest`; com a lista vazia, cria um `dk` com o nome derivado do usuário e, criado, entra nele; com lista não vazia, entra no primeiro. Qualquer falha de personagem encerra a sessão com o texto do motivo. As telas de verdade de seleção e criação ficam para a tarefa 2.4.

## Valores provisórios

Valores técnicos e textos, nenhum de balanceamento novo (nível 1 e experiência 0 vêm da issue). Ficam em constantes marcadas com **PROVISÓRIO** no código.

| Valor | Escolha | Onde | Motivo |
| --- | --- | --- | --- |
| Personagens por conta | 4 | `CharacterNameRules.MaxCharactersPerAccount` | Fixado na issue como provisório. |
| Intervalo do salvamento periódico | 60 s | `GameStep.CharacterSaveInterval` | "A cada minuto" da decisão 7 do plano técnico. |
| Prazo do salvamento na parada limpa | 10 s | `ShutdownSave.DefaultTimeout` | Dá tempo de gravar dezenas de personagens com `DbContext` curto sem segurar o Ctrl+C indefinidamente; passado o prazo, o console avisa quantos ficaram sem salvar. |
| Prazo de conexão até o login | 60 s (sem mudança, agora só até o login aceito) | `HandshakeGate.DefaultLoginTimeout` | Mantém a regra de `docs/tecnico/contas.md`; a seleção ganha prazo próprio. |
| Prazo da seleção de personagem | 5 min, desde o login aceito | `HandshakeGate.DefaultCharacterSelectTimeout` | A tela de criação (2.4) exige tempo para digitar; sem prazo, uma sessão autenticada ficaria aberta para sempre fora do mundo. |
| Tamanhos de coluna | `Name`/`NormalizedName` 16 (de `CharacterNameRules.MaxLength`), `ClassId` 16, `ZoneId` 64 | `ValdrenDbContext` | Cobrem as regras atuais com folga. |
| Nome derivado do usuário no cliente (só até a 2.4) | Remove os caracteres fora de `A-Z`, `a-z`, `0-9`, corta em 16 e, com menos de 3, completa com `0` | `client/Main.cs` | O usuário aceita `_` e até 20 caracteres, o nome não; sem isso, contas com `_` não conseguiriam jogar. Nome em uso encerra a sessão com a mensagem do motivo. |
| Textos do cliente (até a 2.4) | `InvalidName`: "Nome de personagem inválido. Use de 3 a 16 letras ou números."; `NameInUse`: "Esse nome de personagem já está em uso."; `CharacterLimitReached`: "Essa conta já tem o máximo de personagens."; `InvalidClass`: "Classe inválida."; `CharacterInUse`: "Esse personagem já está no jogo."; `CharacterNotFound`: "Personagem não encontrado." | `client/PlayerMessages.cs` | Mesmo tom e forma dos textos de conta. |

## Pendências

- Telas de seleção e criação de personagem de verdade na tarefa 2.4 (hoje o cliente entra no primeiro ou cria um `dk` sozinho).
- Lista de classes e atributos em `data/` na tarefa 3.1.
- Apagar personagem não existe ainda (a chave estrangeira para `Accounts` não apaga em cascata).
- Nível e experiência só são gravados e lidos; quem os muda é o combate (marco 3).
