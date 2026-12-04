# Contas (usuário e senha)

Contas com usuário e senha guardadas no PostgreSQL, com hash **Argon2id**, criadas na tarefa 2.2. Aplica as decisões **decididas** do plano técnico (`docs/tecnico/2026-12-01-plano-primeiro-entregavel.md`): item 2 (login próprio com usuário e senha, Argon2id, sem e-mail) e item 7 (EF Core com Npgsql, banco nunca na thread do ciclo, `DbContext` curto pela fábrica, esquema só por migração). A tabela está em `docs/tecnico/banco.md`.

Desde a tarefa 2.3, o login aceito leva à **seleção de personagem** (listar, criar, entrar); só a entrada com personagem põe a sessão no mundo, com o nome do personagem. Ver `docs/tecnico/personagens.md`.

## Fluxo

1. O cliente conecta e envia `ClientHello(versão)` (tag 0). Versão diferente: `ServerReject(VersionMismatch)` e a conexão fecha. O `ClientHello` precisa chegar em **5 s**.
2. Com a versão certa, o servidor espera `CreateAccountRequest(usuário, senha)` (tag 2) ou `LoginRequest(usuário, senha)` (tag 3). Qualquer outra mensagem fecha a conexão.
3. O `HandshakeGate` (thread do ciclo) confere o formato com `AccountRules`. Fora das regras: `AccountResult(op, false, InvalidCredentials)` na hora, sem consultar o banco (no login, conta como tentativa errada).
4. Com o formato válido, a sessão passa a **verificando** e o pedido vai ao `IAccountAuthenticator`, que roda o `AccountService` fora do ciclo (`Task.Run`). Ao terminar, o resultado (sem a senha) volta ao ciclo pela `CommandQueue` como o item `AccountCompleted`. O gate nunca espera o hash nem o banco. Durante a verificação, qualquer mensagem do cliente (inclusive um segundo pedido) fecha a conexão.
5. Resposta (`AccountResult`, tag 106):
   - **Criar conta**: `AccountResult(CreateAccount, true)` ou `UsernameTaken`; a sessão volta a esperar um pedido. Criar conta **não** entra no jogo. Desde a #153, o cliente **fecha a conexão** depois da criação aceita e volta ao login com o usuário preenchido e a senha vazia, para o jogador digitar a senha e entrar numa conexão nova; nenhum `LoginRequest` sai sozinho. O servidor e o protocolo não mudaram: o servidor continua aceitando um `LoginRequest` na mesma conexão depois da criação, e também a conexão ser fechada.
   - **Login aceito**: se a conta já está dentro do jogo em outra sessão, `AccountResult(Login, false, AccountInUse)` e a sessão volta a esperar; senão `AccountResult(Login, true)` e a sessão passa à seleção de personagem (ver `docs/tecnico/personagens.md`), ainda fora do mundo. A checagem de conta em uso é feita na chegada do resultado, na thread do ciclo, para cobrir dois logins simultâneos. A conta fica reservada até o `Disconnected` da sessão.
   - **Login errado** (senha errada, usuário inexistente ou formato inválido, todos com a mesma resposta): `AccountResult(Login, false, InvalidCredentials)` e uma tentativa a mais na conexão. Na **5ª**, o servidor envia `ServerReject(TooManyAttempts)` e fecha.
   - **Falha do banco**: `AccountResult(op, false, Unknown)`, sem contar tentativa; o log tem o tipo e a mensagem do erro, sem a senha e sem a string de conexão.
6. A sessão precisa ter o login aceito em até **60 s** desde a conexão; senão é fechada. Depois do login, vale o prazo da seleção de personagem (5 min, em `docs/tecnico/personagens.md`). Resultado que chega para sessão desconhecida, fechada ou sem pedido em curso é descartado.

`Protocol.Version` subiu para **4** com essas mensagens. Os motivos novos de `RejectReason` são `UsernameTaken = 4`, `InvalidCredentials = 5`, `AccountInUse = 6` e `TooManyAttempts = 7`; `InvalidName` e `NameInUse` valem para os personagens. A versão **5** (personagens, tags 4 a 6, 107 e 108 e motivos 8 a 11) está em `docs/tecnico/personagens.md`.

## Regras (`AccountRules`, em `Valdren.Shared`)

- **Usuário**: de 3 a 20 caracteres, só `A-Z`, `a-z`, `0-9` e `_`. Único **sem diferença de caixa**: o banco guarda também o usuário normalizado (`ToUpperInvariant`, seguro porque o usuário é só ASCII) com índice único. O usuário é mostrado como foi digitado na criação.
- **Senha**: de 8 a 128 caracteres, qualquer caractere.
- O cliente valida com as mesmas regras antes de conectar; o servidor valida de novo.
- Na criação de conta, o cliente mostra uma dica ao vivo abaixo de cada campo (usuário, senha e confirmação), com `AccountFormValidation` e `AccountFormTexts` (em `Valdren.Shared`, com teste), e só libera Criar com tudo válido e a confirmação igual à senha. `AccountFormValidation` aceita exatamente o que `AccountRules` aceita.

## Preferências do login no cliente

"Lembrar usuário" guarda **só o nome do usuário** em `user://preferencias.cfg` (pasta de usuário do Godot, fora do repositório), seção `login`, chaves `usuario` e `lembrar`, depois de um login aceito; desmarcado, o nome guardado é apagado. **A senha nunca é gravada.** O mesmo arquivo guarda o servidor e a porta do painel Opções (seção `servidor`, chaves `endereco` e `porta`; padrões `127.0.0.1` e `7700`). Arquivo ausente ou inválido usa os padrões. Código em `client/Interface/LoginPreferences.cs`. Desde a #156, o arquivo também tem a seção `selecao`, com o último personagem usado em cada conta (`client/Interface/SelectionPreferences.cs`); ao gravar, cada classe lê o arquivo e só troca as próprias chaves, então uma não apaga as seções da outra.

## Hash da senha (Argon2id)

- Biblioteca: Konscious.Security.Cryptography.Argon2 1.3.1 (MIT, em `docs/tecnico/dependencias.md`).
- Sal de **16 bytes** por conta, de `RandomNumberGenerator.GetBytes`; hash de **32 bytes**.
- Parâmetros atuais, em constantes de `Argon2Parameters`: **64 MiB** de memória, **3** iterações, paralelismo **1**.
- Formato gravado, estilo PHC, com sal e hash em base64 sem `=`:

  ```
  $argon2id$v=19$m=65536,t=3,p=1$<sal>$<hash>
  ```

- A verificação lê os parâmetros **do texto gravado** (não das constantes), recalcula e compara com `CryptographicOperations.FixedTimeEquals`. Texto malformado ou com parâmetros fora de limites seguros dá `false`, sem exceção. Assim, trocar os parâmetros não invalida as contas antigas.
- `PasswordHasher.NeedsRehash` diz se o hash gravado usa parâmetros diferentes dos atuais.
- Usuário inexistente também calcula um hash (contra um hash fictício feito uma vez ao subir, com os parâmetros atuais), para o tempo de resposta não revelar quem existe.
- Um semáforo limita os hashes simultâneos (`AccountService.MaxConcurrentHashes`), porque cada um usa 64 MiB.

## Senha fora de logs

A senha nunca é registrada: `LoginRequest` e `CreateAccountRequest` imprimem a senha como `***` no `ToString` (e o `IncomingCommand` que os carrega herda isso), o resultado levado pela fila não tem senha e os logs de falha do banco só têm o tipo e a mensagem do erro. No cliente, a senha fica no `ServerConnection` só até o `LoginRequest` sair para a fila, nunca vai ao `GD.Print`, e o campo de senha é limpo ao entrar no jogo.

## Valores provisórios

Valores técnicos (não de balanceamento), em constantes marcadas com **PROVISÓRIO** no código.

| Valor | Escolha | Onde |
| --- | --- | --- |
| Argon2id memória / iterações / paralelismo | 64 MiB / 3 / 1 | `Argon2Parameters` |
| Sal / saída do hash | 16 bytes / 32 bytes | `PasswordHasher.SaltLength`, `HashLength` |
| Logins errados por conexão | 5 | `HandshakeGate.MaxFailedLogins` |
| Prazo da conexão até o login aceito | 60 s | `HandshakeGate.DefaultLoginTimeout` |
| Prazo do `ClientHello` | 5 s (sem mudança) | `HandshakeGate.DefaultTimeout` |
| Hashes simultâneos | 4 (pico perto de 256 MiB) | `AccountService.MaxConcurrentHashes` |
| Textos de recusa | "Usuário ou senha inválidos.", "Esse usuário já existe. Escolha outro.", "Essa conta já está conectada.", "Muitas tentativas. Tente de novo mais tarde." | `src/Valdren.Shared/RejectReasonTexts.cs` |
| Textos de validação no login do cliente | "Usuário inválido. Use de 3 a 20 letras, números ou _.", "Senha inválida. Use de 8 a 128 caracteres." | `client/PlayerMessages.cs` |
| Dicas ao vivo da criação de conta | uma por problema de usuário, senha e confirmação (lista em `docs/design/2026-12-03-valores-provisorios-login-e-conta.md`) | `src/Valdren.Shared/AccountFormTexts.cs` |
| Avisos da tela de entrada | "Conectando…", "Não foi possível conectar ao servidor. Ele pode estar fora do ar. Tente de novo em instantes.", "Conta criada. Digite a senha para entrar." | `client/PlayerMessages.cs` |
| Preferências do login | `user://preferencias.cfg`; servidor padrão `127.0.0.1`, porta `7700`. O mesmo arquivo guarda a seção `selecao` (último personagem por servidor, porta e usuário, desde a #156); cada classe lê o arquivo antes de gravar e preserva as seções da outra | `client/Interface/LoginPreferences.cs`, `client/Interface/SelectionPreferences.cs` |

## Pendências

- **A conexão ainda não é cifrada**: usuário e senha trafegam em texto puro no TCP. Resolver antes do teste com os amigos (marco 9).
- Rehash automático no login quando `NeedsRehash` indicar parâmetros antigos (a função já existe; falta regravar o hash).
- O limite de tentativas é só por conexão: reconectar zera a conta. Limite por conta ou por endereço fica para depois.
