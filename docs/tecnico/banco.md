# Banco de dados (PostgreSQL com EF Core)

O servidor guarda os dados num **PostgreSQL** acessado pelo **EF Core** com o provedor Npgsql, com o esquema mantido por migrações do próprio EF Core (decisão 7 de `docs/tecnico/2026-12-01-plano-primeiro-entregavel.md`, **decidida**). Os testes de banco usam PostgreSQL real com Testcontainers (**decidido** em 2026-12-01). Versões e licenças em `docs/tecnico/dependencias.md`.

Tabelas atuais (contexto `ValdrenDbContext`; migrações `InitialCreate`, vazia, `AddAccounts`, `AddCharacters`, `AddCharacterVitals`, `AddCharacterItems`, `AddCharacterEquipment`, `AddCharacterSkills`, `AddCharacterQuests`, `AddCharacterAppearance`, `AddCharacterActionBar` e `AddCharacterKarma`):

| Tabela | Colunas | Observação |
| --- | --- | --- |
| `Accounts` | `Id` (`bigint`, identidade), `Username` (até 20), `NormalizedUsername` (até 20, **índice único**), `PasswordHash` (`text`), `CreatedAt` (`timestamp with time zone`, UTC) | Contas da tarefa 2.2. A unicidade sem diferença de caixa vem do índice único em `NormalizedUsername` (usuário em maiúsculas), sem `citext`. Fluxo, regras e hash em `docs/tecnico/contas.md`. |
| `Characters` | `Id` (`bigint`, identidade), `AccountId` (`bigint`, chave estrangeira para `Accounts`, sem apagar em cascata, **com índice**), `Name` (até 16), `NormalizedName` (até 16, **índice único**), `ClassId` (até 16), `Level` (`integer`), `Experience` (`bigint`), `ZoneId` (até 64), `X`, `Y` (`integer`), `CurrentHp`, `CurrentMp` (`integer`, **nulo permitido**), `GenderId`, `SkinToneId`, `HairstyleId`, `HairColorId` (até 64, não nulos, com valor padrão), `Karma` (`integer`, não nulo, padrão 0), `CreatedAt`, `LastSeenAt` (`timestamp with time zone`, UTC) | Personagens da tarefa 2.3. Nome único no servidor inteiro sem diferença de caixa pelo índice em `NormalizedName`. Vida e mana atuais entraram na tarefa 3.2 (migração `AddCharacterVitals`): personagem novo grava os máximos do nível 1 da classe; nulo só aparece em personagens criados antes da coluna, que entram com vida e mana cheias. A aparência entrou na issue #155 (migração `AddCharacterAppearance`): os quatro ids de `data/appearance.json` escolhidos na criação, fixos depois dela (a gravação periódica não os toca); o valor padrão das colunas é a aparência padrão de `CharacterLookDefaults` (`masculino`, `pele-clara`, `penteado-liso`, `cabelo-castanho`), que os personagens anteriores à migração recebem nela. O karma do PvP entrou na issue #238 (migração `AddCharacterKarma`): os personagens anteriores recebem 0; a cópia de salvamento (inclusive a gravação conjunta da troca e da loja) grava o valor (ver `docs/tecnico/pvp.md`). Fluxo, regras e salvamento em `docs/tecnico/personagens.md`. |
| `CharacterItems` | `CharacterId` (`bigint`, chave estrangeira para `Characters`, **apaga em cascata**), `Slot` (`integer`), `ItemId` (até 64), `Quantity` (`integer`); **chave primária `(CharacterId, Slot)`** | Inventário da tarefa 5.1 (migração `AddCharacterItems`): uma linha por espaço ocupado, sem linha para espaço vazio. O item não existe sem o personagem, por isso a cascata. A gravação troca o inventário inteiro na mesma transação do personagem. Regras em `docs/tecnico/inventario.md`. |
| `CharacterEquipment` | `CharacterId` (`bigint`, chave estrangeira para `Characters`, **apaga em cascata**), `Slot` (`integer`, o valor de `EquipmentSlot`, 0 a 7), `ItemId` (até 64); **chave primária `(CharacterId, Slot)`** | Equipamento da tarefa 5.2 (migração `AddCharacterEquipment`): uma linha por espaço de equipamento ocupado, sem linha para espaço vazio. A gravação troca o equipamento inteiro na mesma transação do personagem e do inventário; a criação grava o personagem e o equipamento inicial numa transação. Personagens anteriores à migração ficam sem equipamento. Regras em `docs/tecnico/equipamento.md`. |
| `CharacterSkills` | `CharacterId` (`bigint`, chave estrangeira para `Characters`, **apaga em cascata**), `SkillId` (até 64); **chave primária `(CharacterId, SkillId)`** | Skills aprendidas com o mestre de classe, tarefa 4.3 (migração `AddCharacterSkills`): uma linha por skill aprendida. A skill aprendida não existe sem o personagem, por isso a cascata. A gravação troca o conjunto inteiro na mesma transação do personagem, do inventário e do equipamento. Personagens anteriores à migração ficam sem skill aprendida. Desde a #230, a entrada no mundo acrescenta a skill inicial da classe que faltar, e a próxima gravação a grava. Regras em `docs/tecnico/mestres-e-barra-de-skills.md`. |
| `CharacterQuests` | `CharacterId` (`bigint`, chave estrangeira para `Characters`, **apaga em cascata**), `QuestId` (até 64), `Progress` (`integer[]`, não nulo); **chave primária `(CharacterId, QuestId)`** | Missões **ativas**, tarefa 6.2 (migração `AddCharacterQuests`): uma linha por missão ativa, com o valor de cada objetivo na ordem de `objectives`. O `integer[]` é mapeado pelo provedor Npgsql para `int[]`, sem dependência nova. A gravação troca o conjunto inteiro na mesma transação do personagem, do inventário, do equipamento e das skills. Regras em `docs/tecnico/missoes.md`. |
| `CharacterCompletedQuests` | `CharacterId` (`bigint`, chave estrangeira para `Characters`, **apaga em cascata**), `QuestId` (até 64); **chave primária `(CharacterId, QuestId)`** | Missões **concluídas** (entregues), tarefa 6.2 (migração `AddCharacterQuests`), trocadas na mesma transação. Personagens anteriores à migração ficam sem missão. |
| `CharacterActionBar` | `CharacterId` (`bigint`, chave estrangeira para `Characters`, **apaga em cascata**), `Slot` (`integer`, 0 a 23), `Kind` (`smallint`: 1 skill, 2 item), `RefId` (até 64), `AutoUse` (`boolean`); **chave primária `(CharacterId, Slot)`** | Barra de ação da #233 (migração `20261204120000_AddCharacterActionBar`, escrita à mão no formato das anteriores): uma linha por espaço ocupado. A gravação troca a barra inteira na mesma transação do personagem. Personagens anteriores à migração ficam sem linha e entram com a barra padrão. Regras em `docs/tecnico/barra-de-acao.md`. |

## Subir o banco local

O `docker-compose.yml` da raiz sobe o serviço `postgres` (imagem `postgres:17-alpine`), com banco `valdren`, usuário `valdren` e os dados no volume nomeado `valdren-pgdata`. A porta 5432 fica publicada só em `127.0.0.1`.

```
docker compose up -d      # sobe o banco em segundo plano
docker compose down       # para o banco (os dados ficam no volume)
docker compose down -v    # para e apaga o volume, zerando o banco
```

A senha vem da variável `VALDREN_DB_PASSWORD`; sem ela, vale `valdren_dev`, que é **senha só de desenvolvimento** (banco local, exposto apenas em 127.0.0.1). Nunca use essa senha num banco acessível pela rede, nem coloque senha real no repositório.

## Conexão do servidor

A string de conexão do servidor vem, nesta ordem de precedência:

1. Argumento `--db <conexão>` ou `--db=<conexão>` (o valor é tudo depois do primeiro `=`).
2. Variável de ambiente `VALDREN_DB` (vazia ou só com espaços conta como ausente).
3. Padrão `Host=127.0.0.1;Port=5432;Database=valdren;Username=valdren;Password=valdren_dev`, que casa com o Compose sem `VALDREN_DB_PASSWORD`.

Se você trocar a senha com `VALDREN_DB_PASSWORD`, informe a mesma senha ao servidor por `VALDREN_DB` ou `--db`. As mensagens do servidor nunca mostram a string de conexão inteira, só host, porta e banco.

Exemplo: `dotnet run --project src/Valdren.Server -- --db "Host=127.0.0.1;Port=5432;Database=valdren;Username=valdren;Password=valdren_dev"`.

## Migrações

O servidor aplica as migrações pendentes **ao subir**, antes de aceitar conexões. Se o banco não responder, ele sai com **código 4** e uma mensagem em português com o host, a porta, o banco e a instrução `docker compose up -d`.

Para criar uma migração, a partir da raiz do repositório (a ferramenta local `dotnet-ef` 11.0.0 fica em `.config/dotnet-tools.json` e só é achada com o terminal dentro do repositório):

```
dotnet tool restore
dotnet tool run dotnet-ef migrations add <Nome> --project src/Valdren.Server --output-dir Persistence/Migrations
dotnet tool run dotnet-ef migrations list --project src/Valdren.Server --no-connect
```

As migrações ficam em `src/Valdren.Server/Persistence/Migrations/`, sempre geradas pelo EF Core em C#, sem SQL escrito à mão. O EF Core aplica as migrações na ordem do id (o carimbo de data e hora no começo do nome); confira que o id da migração nova fica depois do da última. A `InitialCreate` usa o id `20261202120000`, então a `AddAccounts`, gerada antes desse horário, teve só o id ajustado para `20261202130000` (nome dos arquivos e atributo `[Migration]`), sem mudar o conteúdo gerado. Pelo mesmo motivo, a `AddCharacters` (gerada com `20261202051020`) ficou com o id `20261202140000`, a `AddCharacterVitals` (gerada com `20261202062118`) ficou com o id `20261202150000` a `AddCharacterItems` (gerada com `20261202094610`) ficou com o id `20261202160000` a `AddCharacterEquipment` (gerada com `20261202101711`) ficou com o id `20261202170000` a `AddCharacterSkills` (gerada com `20261202124517`) ficou com o id `20261202180000` e a `AddCharacterQuests` (gerada com `20261202134103`) ficou com o id `20261202190000`. A `AddCharacterAppearance` (issue #155) manteve o id gerado, `20261203041014`, que já fica depois do da `AddCharacterQuests`. A `AddCharacterKarma` (issue #238) é a última, com o id `20261204180000`, escrita à mão no mesmo formato (a coluna `Karma`, `integer` não nulo com padrão 0, e o snapshot com a coluna), pelo mesmo motivo da anterior. A `AddCharacterActionBar` (issue #233) tem o id `20261204120000`: a ferramenta 11.0.0 gerou a migração com nome de classe prefixado pelo id e reescreveu o `ValdrenDbContextModelSnapshot.cs` inteiro num formato novo, então os três arquivos foram escritos à mão em C#, no mesmo formato das anteriores, com o conteúdo que a ferramenta gerou (tabela, chave e cascata), sem SQL; o `migrations has-pending-model-changes` confirma que o modelo e o snapshot batem. O `dotnet ef` usa a fábrica `ValdrenDbContextFactory`, que lê `VALDREN_DB` ou a conexão padrão e não precisa do banco no ar para gerar migração. Não é preciso aplicar à mão: basta subir o servidor. O EF Core recusa aplicar migrações se o modelo mudou sem migração nova; nesse caso, gere a migração que falta.

## Regras de uso no código (decisão 7)

- O banco **nunca** é chamado na thread do ciclo (`FixedTickLoop`/`GameStep`). O salvamento roda fora dele, com uma cópia do estado (`CharacterSnapshot`, gravada pelo `CharacterSaver`; ver `docs/tecnico/personagens.md`). As contas e os pedidos de personagem seguem a mesma regra: o `HandshakeGate` entrega o pedido a quem roda fora do ciclo, e o resultado volta pela fila de comandos (ver `docs/tecnico/contas.md`).
- Cada operação abre um `DbContext` **curto**, pedido à fábrica (`DatabaseSetup.CreateFactory`), e o descarta ao terminar. O contexto não é guardado nem compartilhado entre threads.
- O esquema só muda por migração do EF Core.
- Gravação que mexe em mais de uma tabela abre uma transação (`context.Database.BeginTransactionAsync`) e só confirma no fim; o descarte da transação sem `CommitAsync` desfaz tudo. Hoje: `EfCharacterRepository.SaveSnapshotAsync` (personagem, inventário, equipamento, skills aprendidas e missões ativas e concluídas, todos trocados antes do `CommitAsync`) e `EfCharacterRepository.TryAddAsync` (personagem e equipamento inicial).
- **Apagar personagem** (issue #154): `EfCharacterRepository.DeleteAsync` apaga só a linha de `Characters` (`ExecuteDeleteAsync`, uma instrução, sem transação explícita) e devolve `false` se ela não existia. As linhas de `CharacterItems`, `CharacterEquipment`, `CharacterSkills`, `CharacterQuests` e `CharacterCompletedQuests` do personagem saem pela cascata das chaves estrangeiras que já existe no banco; **não houve migração nova** na #154 (a aparência da #155 está nas colunas de `Characters` e sai com a linha). A conta não é tocada (a chave de `Characters` para `Accounts` continua sem cascata). Regras do apagar em `docs/tecnico/personagens.md`.
- **Equipamento da lista de personagens**: `EfCharacterRepository.LoadEquipmentByAccountAsync` lê o equipamento de todos os personagens da conta numa única consulta (junção de `CharacterEquipment` com `Characters` filtrada por `AccountId`), para a listagem não fazer uma consulta por personagem.

## Testes de banco

Os testes em `tests/Valdren.Tests/Persistence/` usam **Testcontainers** com a imagem `postgres:17-alpine`, então **exigem Docker** em execução. Há **um container por coleção do xUnit** (`[Collection("Postgres")]`, com a fixture `PostgresFixture`), não um por teste; cada teste que precisa de banco vazio cria um banco com nome único dentro desse container. O container usa a mesma senha de desenvolvimento e é descartado ao fim da execução.

```
dotnet test Valdren.sln --filter "FullyQualifiedName~Persistence"
```
