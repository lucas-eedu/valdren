# Formato dos dados do jogo (`data/*.json`)

Data: 2026-12-02

Status: formato da tarefa 3.1; aplica o item 9 do plano técnico (`docs/tecnico/2026-12-01-plano-primeiro-entregavel.md`), **decidido**: o jogo é data-driven, com os dados em JSON em `data/`, um `record` C# por formato na biblioteca compartilhada e validação na carga.

Os arquivos ficam em `data/` na raiz do repositório e valem igual para o servidor e o cliente. O código fica em `src/Valdren.Shared/Data/`:

- `ClassData`, `MonsterData`, `MonsterBehavior` e `LevelData`: um `record` (ou enum) por formato. Os atributos da classe são dois `CharacterStats` (`src/Valdren.Shared/Stats/`).
- `GameData`: o conjunto carregado, com as coleções na ordem dos arquivos e consultas por id (comparação exata): `Classes`, `Monsters`, `Levels`, `TryGetClass`, `IsClass`, `ClassDisplayName`, `TryGetMonster`, e por nível: `ExperienceToNext`, `DeathLossPercent`.
- `GameDataLoader`: lê e valida; entrada por conteúdo (`Load`, nome do arquivo → texto) ou por pasta (`LoadDirectory`). Devolve um `GameDataLoadResult` com os dados ou com a lista completa de erros.
- `DataFileSpec` e `DataFieldSpec`: a especificação de cada arquivo (campos, tipos, obrigatórios, valores permitidos, referências).
- `DataError`: um erro, com arquivo, id (ou posição) e campo.

Só `System.Text.Json` (`JsonDocument`), que já vem no framework; nada de API do .NET 9 ou mais novo, porque a biblioteca compartilhada é `net8.0`.

## Envelope

Todo arquivo é um objeto com exatamente duas chaves:

```json
{
  "provisorio": true,
  "classes": [ ... ]
}
```

- `provisorio`: obrigatório e booleano. `true` marca que os valores do arquivo ainda podem mudar (nomes de trabalho, números de teste); hoje os três arquivos estão com `true`.
- A coleção: uma lista de objetos, com a chave igual ao nome do arquivo sem extensão (`classes.json` → `classes`, `monsters.json` → `monsters`, `levels.json` → `levels`).

Qualquer outra chave no envelope é recusada.

## Convenção de nomes

- Nomes de campo em inglês, em camelCase (`minLevel`), como os identificadores do código.
- A chave `provisorio` e os valores de `behavior` e de `basicAttack` ficam em português.
- Todo elemento tem `id`, obrigatório e único na coleção, no formato `^[a-z0-9]+(-[a-z0-9]+)*$`: letras minúsculas sem acento, algarismos e hífen simples entre as partes, sem hífen no começo ou no fim (`coelho-de-chifre`). O id é fixo: é o que o servidor grava (por exemplo, a classe do personagem) e o que outros arquivos referenciam. Comparação sempre exata: `DK` não é `dk`.

## `data/classes.json`

As classes jogáveis, na ordem em que aparecem na tela de criação (a primeira vem marcada). Textos da tabela **decidida** de `docs/design/2026-11-30-base-do-jogo.md`.

| Campo | Tipo | Regra |
| --- | --- | --- |
| `id` | texto | Convenção de id; gravado no personagem. |
| `name` | texto | Não vazio. Nome de exibição ("DK" é nome de trabalho). |
| `role` | texto | Não vazio. Papel no grupo. |
| `weapon` | texto | Não vazio. Arma da classe. |
| `basicAttack` | texto | `fisico` ou `magico` (`AttackType.Physical`, `Magic`). Tipo do ataque básico: qual ataque da classe e qual defesa do alvo entram no dano (ver `docs/tecnico/combate.md`). |
| `maxHp` / `maxHpPerLevel` | inteiro | Vida máxima no nível 1 (pelo menos 1) / ganho por nível (pelo menos 0). |
| `maxMp` / `maxMpPerLevel` | inteiro | Mana máxima no nível 1 (pelo menos 1) / ganho por nível (pelo menos 0). |
| `physicalAttack` / `physicalAttackPerLevel` | inteiro | Ataque físico (pelo menos 0) / ganho (pelo menos 0). |
| `magicAttack` / `magicAttackPerLevel` | inteiro | Ataque mágico (pelo menos 0) / ganho (pelo menos 0). |
| `physicalDefense` / `physicalDefensePerLevel` | inteiro | Defesa física (pelo menos 0) / ganho (pelo menos 0). |
| `magicDefense` / `magicDefensePerLevel` | inteiro | Defesa mágica (pelo menos 0) / ganho (pelo menos 0). |
| `attackIntervalMs` / `attackIntervalMsPerLevel` | inteiro | Intervalo do ataque básico em milissegundos (pelo menos 100) / ganho (pelo menos 0). |
| `attackRangeTiles` / `attackRangeTilesPerLevel` | inteiro | Alcance do ataque básico em tiles (pelo menos 1) / ganho (pelo menos 0). |
| `hpRegenTenths` / `hpRegenTenthsPerLevel` | inteiro | Regeneração de vida em **décimos de ponto por segundo** (`20` = 2,0/s; pelo menos 0) / ganho (pelo menos 0). |
| `mpRegenTenths` / `mpRegenTenthsPerLevel` | inteiro | Regeneração de mana em décimos de ponto por segundo (pelo menos 0) / ganho (pelo menos 0). |

Os 20 campos de atributos (tarefa 3.2) são todos obrigatórios. O valor no nível N é `nível 1 + ganho × (N − 1)`, calculado por `StatCalculator` (`src/Valdren.Shared/Stats/`), que vira um `CharacterStats` (`ClassData.Level1` e `ClassData.PerLevel`). O formato é plano porque o carregador só valida campos de primeiro nível. A regeneração fica em décimos para o ganho por nível ser inteiro, sem ponto flutuante. Os números são provisórios: ver `docs/design/2026-12-02-valores-provisorios-atributos.md`.

O campo `basicAttack` (tarefa 3.3) também é obrigatório. Hoje DK e Arqueiro são `fisico`, Mago e Healer `magico` (provisório: ver `docs/design/2026-12-02-valores-provisorios-combate.md`). Valor fora dos dois é recusado, por exemplo `classes.json: dk: basicAttack: valor 'misto' não é fisico nem magico`.

Hoje: `dk`, `arqueiro`, `mago`, `healer`. O servidor só aceita criar personagem com um desses ids (`InvalidClass` para o resto); o cliente monta a tela de criação e o nome da classe na lista de personagens a partir deste arquivo.

## `data/monsters.json`

Os monstros. Faixas e comportamentos da tabela de monstros **decidida** de `docs/design/2026-12-01-regiao-campos-de-tharn.md`; os números (tarefa 3.4) são provisórios: ver `docs/design/2026-12-02-valores-provisorios-monstros.md`.

| Campo | Tipo | Regra |
| --- | --- | --- |
| `id` | texto | Convenção de id; é o que o ponto `monstro` do `.tmj` referencia (ver `docs/tecnico/formato-de-zona.md`). |
| `name` | texto | Não vazio. Nome de exibição. |
| `minLevel` | inteiro | Pelo menos 1. |
| `maxLevel` | inteiro | Pelo menos `minLevel`. |
| `behavior` | texto | `passivo`, `defensivo` ou `agressivo` (`MonsterBehavior.Passive`, `Defensive`, `Aggressive`). |
| `basicAttack` | texto | `fisico` ou `magico`, como nas classes: qual ataque do monstro e qual defesa do jogador entram no dano. |
| `maxHp` / `maxHpPerLevel` | inteiro | Vida máxima no nível 1 (pelo menos 1) / ganho por nível (pelo menos 0). |
| `physicalAttack` / `physicalAttackPerLevel` | inteiro | Ataque físico (pelo menos 0) / ganho (pelo menos 0). |
| `magicAttack` / `magicAttackPerLevel` | inteiro | Ataque mágico (pelo menos 0) / ganho (pelo menos 0). |
| `physicalDefense` / `physicalDefensePerLevel` | inteiro | Defesa física (pelo menos 0) / ganho (pelo menos 0). |
| `magicDefense` / `magicDefensePerLevel` | inteiro | Defesa mágica (pelo menos 0) / ganho (pelo menos 0). |
| `attackIntervalMs` | inteiro | Intervalo do ataque básico em milissegundos (pelo menos 100); sem ganho por nível. |
| `attackRangeTiles` | inteiro | Alcance do ataque básico em tiles, Chebyshev (pelo menos 1); sem ganho por nível. |
| `stepDurationMs` | inteiro | Duração de um passo reto em milissegundos (pelo menos 50); a diagonal usa o fator da zona (1,4). |
| `perceptionRadiusTiles` | inteiro | Raio em que o agressivo percebe um jogador, em tiles, Chebyshev (pelo menos 0; os outros comportamentos não leem). |
| `chaseRadiusTiles` | inteiro | Distância máxima do ponto de surgimento até onde o monstro persegue ou foge, em tiles (pelo menos 1 e pelo menos `perceptionRadiusTiles`). |
| `respawnMs` | inteiro | Tempo entre a morte e o reaparecimento, em milissegundos (pelo menos 1000). |
| `experience` / `experiencePerLevel` | inteiro | Experiência dada no nível 1 / a mais por nível (pelo menos 0); é a base do abate, antes da redução por diferença de nível (ver `docs/tecnico/progressao.md`). |

Todos os campos são obrigatórios. O valor no nível N é `nível 1 + ganho × (N − 1)`, calculado por `MonsterData.StatsAt` (vida, ataques e defesas; intervalo e alcance não mudam com o nível), e a experiência por `MonsterData.ExperienceAt`. O monstro não tem mana nem regenera: o `CharacterStats` dele tem mana máxima 1 (o `Vitals` exige pelo menos 1) e regeneração 0, fixas no código, sem campo no JSON. A vida só volta quando o monstro volta ao ponto ou reaparece (ver `docs/tecnico/monstros.md`).

Hoje: `coelho-de-chifre` (1–2, `passivo`), `javali-do-campo` (2–4, `defensivo`) e `saqueador` (2–7, `agressivo`). "Foge" e "anda em grupo" são comportamento do código (`docs/tecnico/monstros.md`), não campos deste arquivo; o grupo vem da `quantidade` do ponto no mapa.

## `data/levels.json`

A curva de experiência (tarefa 3.5), um elemento por nível, do 1 ao 30. Os valores são provisórios: ver `docs/design/2026-12-02-valores-provisorios-progressao.md`. As regras de uso estão em `docs/tecnico/progressao.md`.

| Campo | Tipo | Regra |
| --- | --- | --- |
| `id` | texto | Convenção de id e, além disso, exatamente `nivel-<level>` (`nivel-1`, …, `nivel-30`). |
| `level` | inteiro | Pelo menos 1 e no máximo 30 (`StatCalculator.MaxLevel`). |
| `experienceToNext` | inteiro | Experiência para ir deste nível ao seguinte: pelo menos 1 do 1 ao 29 e **0** no 30 (teto). |
| `deathLossPercent` | inteiro | Porcentagem de `experienceToNext` perdida ao morrer neste nível, de 0 a 100. |

Todos os campos são obrigatórios. Depois que cada elemento passa pela especificação (`GameDataLoader.LevelsSpec`), o carregador confere a curva inteira; essas validações extras só rodam quando o arquivo não teve nenhum outro erro:

- `id` diferente de `nivel-<level>`: `levels.json: nivel-quatro: id: id 'nivel-quatro' diferente de 'nivel-4'`;
- nível acima de 30: `levels.json: nivel-31: level: 31 é maior que o máximo 30`;
- `experienceToNext` diferente de 0 no nível 30: `levels.json: nivel-30: experienceToNext: o nível 30 é o teto e precisa ter 0, veio 500`;
- `experienceToNext` 0 antes do 30: `levels.json: nivel-12: experienceToNext: 0 é menor que o mínimo 1 antes do nível 30`;
- `deathLossPercent` acima de 100: `levels.json: nivel-3: deathLossPercent: 101 é maior que o máximo 100`;
- nível repetido: `levels.json: levels: nível 5 repetido`;
- nível faltando: `levels.json: levels: falta o nível 7`;
- níveis fora de ordem (sem repetição): `levels.json: levels: os níveis precisam estar em ordem crescente`.

O `GameData` guarda a curva em `Levels` (ordem do arquivo) e responde `ExperienceToNext(nível)` e `DeathLossPercent(nível)` (0 para nível fora da curva). Quem monta o `GameData` à mão (testes) pode deixar a curva vazia (parâmetro opcional): com ela a experiência nunca muda, sem ganho nem perda. É só para testes; o carregador sempre exige `levels.json`.

## Como a validação funciona

O carregador lê cada arquivo com `JsonDocument` e confere elemento por elemento contra a especificação do arquivo. Não para no primeiro problema: junta todos os erros de todos os arquivos numa única carga e só monta o `GameData` quando não há nenhum.

Recusa, cada caso com uma mensagem:

- arquivo esperado ausente, ou que não pôde ser lido;
- JSON malformado (com linha e coluna; comentários e vírgula sobrando também são recusados);
- raiz que não é objeto;
- `provisorio` ausente ou não booleano;
- coleção ausente ou que não é lista;
- elemento que não é objeto;
- campo obrigatório faltando;
- tipo errado (texto onde se espera número, número não inteiro ou fora de 32 bits, número onde se espera texto);
- texto obrigatório vazio (ou só com espaços);
- valor fora dos permitidos (`behavior`, `basicAttack`);
- campo desconhecido, no envelope ou no elemento, e campo repetido no mesmo objeto;
- `id` ausente, fora da convenção ou repetido na coleção;
- referência a id que não existe na coleção alvo (campo do tipo referência; nenhum arquivo atual usa, mas o mecanismo existe e é testado);
- `minLevel` menor que 1 ou `maxLevel` menor que `minLevel`;
- atributo de classe abaixo do mínimo (`maxHp`, `maxMp` e `attackRangeTiles` menores que 1, `attackIntervalMs` menor que 100, qualquer outro atributo ou ganho por nível negativo), por exemplo `classes.json: dk: attackIntervalMs: 99 é menor que o mínimo 100`;
- número de monstro abaixo do mínimo (`maxHp`, `attackRangeTiles` e `chaseRadiusTiles` menores que 1, `attackIntervalMs` menor que 100, `stepDurationMs` menor que 50, `respawnMs` menor que 1000, qualquer outro número negativo) ou `chaseRadiusTiles` menor que `perceptionRadiusTiles`, por exemplo `monsters.json: saqueador: respawnMs: 999 é menor que o mínimo 1000` e `monsters.json: saqueador: chaseRadiusTiles: 4 é menor que perceptionRadiusTiles (5)`;
- curva de níveis fora das regras de `data/levels.json` (seção acima).

Cada mensagem traz o arquivo, o id do elemento (ou a posição `[n]` quando o id falta, é inválido ou repetido) e o campo, separados por `": "`:

```text
monsters.json: saqueador: behavior: valor 'bravo' não é passivo, defensivo nem agressivo
classes.json: [3]: id: id 'dk' repetido (já usado em [0])
classes.json: provisorio: campo obrigatório ausente
monsters.json: arquivo ausente
```

### No servidor

O `Program.cs` carrega `data/` (copiada ao lado do executável) **antes** das migrações do banco, por `GameDataSetup.TryLoad`. Com erro, escreve em `Console.Error` uma linha de cabeçalho ("Os dados do jogo em '<pasta>' têm N erro(s):") e um erro por linha, e o servidor sai com código **5**. Os outros códigos de saída: 1 (porta ocupada), 2 (configuração inválida), 3 (zonas inválidas), 4 (banco).

### No cliente

Os mesmos arquivos entram no assembly do cliente como recursos embutidos (nome lógico `data/<arquivo>.json`) e são validados uma vez pelo mesmo carregador (`client/ClientGameData.cs`). Com erro, cada um vai para o log do Godot (`GD.PushError`), a tela de criação mostra "Não foi possível ler os dados do jogo." (texto provisório) e o botão Criar fica desabilitado; a lista de personagens mostra o id da classe no lugar do nome.

### Nos testes

`tests/Valdren.Tests/GameDataContentTests.cs` carrega os arquivos reais de `data/` (copiados para a saída dos testes) e confere o conteúdo: mudar um campo em `data/` para um valor inválido quebra esse teste. `tests/Valdren.Tests/GameDataLoaderTests.cs` cobre cada recusa, com arquivos de casos inválidos em `tests/Valdren.Tests/GameData/` (`varios-erros/`, `malformado/`, `sem-monstros/`; cada pasta tem um `levels.json` válido, para a lista de erros esperada não mudar). `tests/Valdren.Tests/ServerGameDataLoadingTests.cs` cobre a carga do servidor.

## Como acrescentar um arquivo novo

1. Escreva `data/<coleção>.json` com o envelope (`"provisorio": true` enquanto os valores forem de teste) e ids na convenção.
2. Crie o `record` em `src/Valdren.Shared/Data/` (e enum, se houver valores fixos, com os nomes do JSON em português).
3. Crie a `DataFileSpec` em `GameDataLoader` (campos, tipo, obrigatório, `MinValue`, `AtLeastField`, `AllowedValues`, `ReferencedCollection`), acrescente-a em `DefaultSpecs` e monte a coleção no `GameData` (lista na ordem do arquivo e índice por id).
4. Cópia do arquivo: `data\*.json` já entra em `src/Valdren.Server/Valdren.Server.csproj` (copiado para `data\`), em `tests/Valdren.Tests/Valdren.Tests.csproj` (idem) e em `client/Valdren.Client.csproj` (recurso embutido). Arquivo em subpasta de `data/` precisa de linha nova nos três.
5. Testes: o conteúdo esperado em `GameDataContentTests` e os casos de validação novos (valor fora do permitido, referência inexistente etc.) em `GameDataLoaderTests`.
6. Atualize este documento com os campos do arquivo.
