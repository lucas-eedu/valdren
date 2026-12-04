# Valores provisórios de equipamento

Data: 2026-12-02

Status: **proposta provisória, a revisar pelo Lucas**. Entraram com a tarefa 5.2 (issue #61). Os itens novos e o equipamento inicial ficam em `data/items.json` e `data/classes.json` (os dois com `"provisorio": true`) e trocam editando só `data/`. As regras de detalhe ficam no código e estão descritas abaixo. As regras técnicas estão em `docs/tecnico/equipamento.md` e o formato em `docs/tecnico/formato-de-dados.md`.

O que já é **decidido** e não muda aqui: os 8 espaços de equipamento e a arma de duas mãos bloqueando a mão secundária (`docs/design/2026-11-30-base-do-jogo.md`, aplicados pela issue); as armas de cada classe (tabela de classes do mesmo documento); nascer com o set e a arma iniciais já equipados (`docs/design/2026-12-01-regiao-campos-de-tharn.md`); set a cada 5 níveis e arma a cada 10 (`docs/design/2026-11-30-base-do-jogo.md`). Os sets reais dos Campos de Tharn entraram com a tarefa 8.6 (issue #83; seção "Sets e armas dos Campos de Tharn (8.6)").

## Itens novos

| Id | Nome | Detalhes | Motivo |
| --- | --- | --- | --- |
| `calcas-de-lavrador` | Calças de Lavrador | `equipamento`, `perna`, as quatro classes, nível 1, uma mão, `physicalDefense` +1 | Peça simples para o set inicial; os Campos de Tharn são terra de lavoura, e o Desbravador começa com roupa comum. |
| `botas-de-couro-cru` | Botas de Couro Cru | `equipamento`, `bota`, as quatro classes, nível 1, uma mão, `physicalDefense` +1 | Mesma lógica; bônus mínimo, menor que o do gibão, para o set inicial não pesar no balanceamento do nível 1. |

## Equipamento inicial (5.2, substituído pela 8.6)

Desde a tarefa 8.6 o equipamento inicial é o set e a arma do nível 1 da classe (ver "Equipamento inicial desde a 8.6"). O que segue é o registro da 5.2. Campo `startingEquipment` de `data/classes.json`, reaproveitando os itens da tarefa 5.1:

| Classe | Itens | Motivo |
| --- | --- | --- |
| `dk` | `espada-de-desbravador`, `escudo-de-tabuas`, `gibao-de-tharn`, `calcas-de-lavrador`, `botas-de-couro-cru` | Espada e escudo da tabela de classes. |
| `arqueiro` | `arco-de-freixo`, `gibao-de-tharn`, `calcas-de-lavrador`, `botas-de-couro-cru` | Arco de duas mãos (secundária vazia). |
| `mago` | `cajado-de-aprendiz`, `gibao-de-tharn`, `calcas-de-lavrador`, `botas-de-couro-cru` | Cajado de duas mãos (secundária vazia). |
| `healer` | `cetro-do-templo`, `escudo-de-tabuas`, `gibao-de-tharn`, `calcas-de-lavrador`, `botas-de-couro-cru` | Cetro e escudo da tabela de classes. |

Set inicial = torso, perna e bota. Elmo, luva e capa começam vazios (a `capa-de-viagem` já é do nível 5). Efeito no nível 1: +10 de vida máxima (gibão), +4 de defesa física (gibão, calças e botas), mais o bônus da arma e, no DK e no Healer, +2 de defesa física do escudo.

Vida e mana do personagem novo, cheias com o equipamento inicial:

| Classe | Vida | Mana |
| --- | --- | --- |
| `dk` | 130 (120 + 10) | 30 |
| `arqueiro` | 100 (90 + 10) | 40 |
| `mago` | 80 (70 + 10) | 80 |
| `healer` | 95 (85 + 10) | 75 (70 + 5 do cetro) |

## Sets e armas dos Campos de Tharn (8.6)

Status: **proposta provisória, a revisar pelo Lucas** (nomes, bônus e cores). Entraram com a tarefa 8.6 (issue #83), em `data/items.json` e `data/classes.json`, e trocam editando só `data/`. Para cada classe, um set de 6 peças (elmo, torso, perna, luva, bota, capa) nos níveis 1, 5 e 10, e as armas dos níveis 1 e 10 (com escudo no DK e no Healer). Total de itens em `data/items.json`: 98 (87 equipamentos e 11 de missão).

Sem campo novo no formato (`docs/tecnico/formato-de-dados.md` não muda): "set" é só a convenção de nome e o conjunto classe + nível + espaço. Cada peça de set é de uma classe só (`allowedClasses` com um id), uma mão e não empilhável. Bônus de conjunto fica fora.

### Nomes

O id é o nome em minúsculas, sem acento, com `ç` virando `c` e espaço virando hífen (por exemplo "Couraça da Vigília" → `couraca-da-vigilia`). A ordem das peças em cada célula é elmo, torso, perna, luva, bota, capa.

| Classe | Nível 1 | Nível 5 | Nível 10 |
| --- | --- | --- | --- |
| DK | "do Recruta": Elmo, Gibão, Calças, Luvas, Botas, Capa do Recruta | "da Paliçada": Elmo, Cota, Perneiras, Luvas, Botas, Capa da Paliçada | "da Vigília": Elmo, Couraça, Grevas, Manoplas, Botas, Manto da Vigília |
| Arqueiro | "do Batedor": Capuz, Gibão, Calças, Luvas, Botas, Capa do Batedor | "do Rastreador": Capuz, Gibão, Calças, Luvas, Botas, Capa do Rastreador | "da Orla": Elmo, Cota, Perneiras, Braçadeiras, Botas, Capa da Orla |
| Mago | "do Aprendiz": Capuz, Túnica, Calças, Luvas, Botas, Capa do Aprendiz | "do Erudito": Capuz, Túnica, Calças, Luvas, Botas, Manto do Erudito | "da Brasa": Capuz, Veste, Calças, Luvas, Botas, Manto da Brasa |
| Healer | "do Noviço": Capuz, Túnica, Calças, Luvas, Botas, Capa do Noviço | "do Peregrino": Capuz, Túnica, Calças, Luvas, Botas, Manto do Peregrino | "do Relicário": Elmo, Cota, Perneiras, Luvas, Botas, Manto do Relicário |

Motivo: material e nome crescem com a história da região (ato 1 na vila, ato 2 no Vau e na defesa, ato 3 nas colinas, na torre de vigia e na Orla da Mata), sem nome dos jogos de referência. DK de recruta a guarda da paliçada da vila e à vigília; Arqueiro de batedor a rastreador e à Orla da Mata; Mago de aprendiz (casa com o "Cajado de Aprendiz") a erudito e à brasa (ligada à Noite das Cinzas); Healer de noviço do templo do Irmão Doran a peregrino e ao relicário.

### Armas e escudos

| Classe | Nível 1 (sem mudança) | Nível 10 (novo) | Motivo |
| --- | --- | --- | --- |
| DK | `espada-de-desbravador` (`physicalAttack` +3) e `escudo-de-tabuas` (`physicalDefense` +2) | Espada da Vigília `espada-da-vigilia`: `physicalAttack` +10; Escudo da Vigília `escudo-da-vigilia`: `physicalDefense` +6, `maxHp` +20 | Espada e escudo da tabela decidida; o escudo do tanque reforça vida e defesa física. |
| Arqueiro | `arco-de-freixo` (`physicalAttack` +3, duas mãos) | Arco da Orla `arco-da-orla`: `physicalAttack` +12, duas mãos | Um pouco acima da espada porque não há escudo. |
| Mago | `cajado-de-aprendiz` (`magicAttack` +3, duas mãos) | Cajado da Brasa `cajado-da-brasa`: `magicAttack` +12, duas mãos | Mesma lógica do arco. |
| Healer | `cetro-do-templo` (`magicAttack` +2, `maxMp` +5) e `escudo-de-tabuas` | Cetro do Relicário `cetro-do-relicario`: `magicAttack` +8, `maxMp` +20; Escudo do Relicário `escudo-do-relicario`: `magicDefense` +5, `physicalDefense` +3 | Cetro mais fraco em ataque que o cajado, com mana; o escudo do Healer puxa a defesa mágica. |

As armas e o escudo do nível 1 continuam os mesmos itens (id, nome, bônus e visual), porque já são a arma de cada classe da tabela decidida; manter evita mexer em personagens já salvos. O `escudo-de-tabuas` segue das duas classes (DK e Healer).

### Bônus das peças

Cada célula: bônus da peça nos níveis 1 / 5 / 10. V = `maxHp`, M = `maxMp`, AF = `physicalAttack`, AM = `magicAttack`, DF = `physicalDefense`, DM = `magicDefense`.

| Espaço | DK | Arqueiro | Mago | Healer |
| --- | --- | --- | --- | --- |
| elmo | DF1 / DF2 V10 / DF4 V20 | DF1 / DF2 / DF3 V10 | DM1 / DM2 M10 / DM4 M20 | DM1 / DM2 M10 / DM4 M20 |
| torso | DF2 V10 / DF4 V20 / DF7 V40 | DF1 V8 / DF3 V15 / DF5 V30 | DM1 M10 / DM3 DF1 M20 / DM5 DF2 M40 | DM1 V5 M5 / DM3 DF2 V15 M10 / DM5 DF3 V30 M20 |
| perna | DF1 / DF3 V10 / DF5 V20 | DF1 / DF2 V5 / DF4 V10 | DF1 / DF2 DM1 / DF3 DM2 | DF1 / DF2 DM1 / DF3 DM2 |
| luva | AF1 / AF2 DF1 / AF4 DF2 | AF2 / AF3 / AF6 | AM2 / AM3 / AM6 | AM1 / AM2 M5 / AM4 M10 |
| bota | DF1 / DF2 / DF3 V10 | DF1 / DF1 AF1 / DF2 AF2 | DF1 / DF2 / DF3 V10 | DF1 / DF2 / DF3 V10 |
| capa | DM1 / DM3 / DM6 | DM1 / DM2 / DM4 | DM1 / DM3 / DM5 | DM2 / DM4 / DM6 |

Totais por set (só as 6 peças):

| Classe | Nível 1 | Nível 5 | Nível 10 |
| --- | --- | --- | --- |
| DK | V10 AF1 DF5 DM1 | V40 AF2 DF12 DM3 | V90 AF4 DF21 DM6 |
| Arqueiro | V8 AF2 DF4 DM1 | V20 AF4 DF8 DM2 | V50 AF8 DF14 DM4 |
| Mago | M10 AM2 DF2 DM3 | M30 AM3 DF5 DM9 | V10 M60 AM6 DF8 DM16 |
| Healer | V5 M5 AM1 DF2 DM4 | V15 M25 AM2 DF6 DM10 | V40 M50 AM4 DF9 DM17 |

Motivos: bônus pequenos perto dos atributos da classe no mesmo nível (`docs/design/2026-12-02-valores-provisorios-atributos.md`; por exemplo, o set do DK no nível 10 dá +21 de defesa física sobre 37 da classe), crescendo cerca de 2× do 1 ao 5 e de 1,7× a 2× do 5 ao 10; cada classe concentra o bônus no papel **decidido** (DK vida e defesa física, Arqueiro ataque físico, Mago ataque mágico e mana, Healer defesa mágica, mana e um pouco de vida); só os 6 atributos já aceitos; números inteiros e fáceis de revisar. Os testes (`EquipmentSetsTests`) conferem que cada atributo nunca cai de um nível para o seguinte, que a soma cresce, e que cada classe lidera o próprio papel na soma do set em cada nível.

### Visual

Uma cor por set, a mesma nas 6 peças; o material sobe com o nível onde o catálogo tem peça (couro, cota de malha, placas). Peças e cores por set em `docs/design/2026-12-02-valores-provisorios-boneco.md`.

### Equipamento inicial desde a 8.6

| Classe | `startingEquipment` | Vida | Mana |
| --- | --- | --- | --- |
| `dk` | `espada-de-desbravador`, `escudo-de-tabuas` e as 6 peças "do Recruta" | 130 (120 + 10) | 30 |
| `arqueiro` | `arco-de-freixo` e as 6 peças "do Batedor" | 98 (90 + 8) | 40 |
| `mago` | `cajado-de-aprendiz` e as 6 peças "do Aprendiz" | 70 | 90 (80 + 10) |
| `healer` | `cetro-do-templo`, `escudo-de-tabuas` e as 6 peças "do Noviço" | 90 (85 + 5) | 80 (70 + 5 + 5 do cetro) |

Motivo: o documento da região **decide** nascer com o set e a arma iniciais equipados; a 5.2 só tinha torso, perna e bota comuns. Agora os 8 espaços começam ocupados (o Arqueiro e o Mago com a secundária vazia, pela arma de duas mãos). Personagens criados antes da 8.6 continuam com o equipamento que já tinham.

### Peças comuns antigas

`gibao-de-tharn`, `calcas-de-lavrador`, `botas-de-couro-cru` e `capa-de-viagem` ficam em `data/items.json` sem mudança, mas saem do equipamento inicial e não fazem parte de nenhum set. Motivo: a carga do equipamento salvo recusa a entrada de personagem com item que não existe em `items.json` (`docs/tecnico/equipamento.md`), então apagá-las trancaria os personagens já criados (desde a #222, o item inexistente é descartado com log, sem recusar a entrada; ver `docs/tecnico/personagens.md`); vários testes também as usam. Nenhuma missão as entrega. Dá para apagá-las depois editando só `data/`.

### Pontos para o Lucas revisar

- Peças comuns antigas mantidas em `data/items.json`, fora do equipamento inicial.
- Armas do nível 1 iguais às de hoje (sem mudar id, nome, bônus nem visual).
- Cetro do nível 10 com o cajado `simple`, sem a maça (ver o documento do boneco).
- A entrega dos sets pelas missões fica para as tarefas 8.4a e 8.4c. Atualização da 8.4a: o set do nível 5 já é entregue pela missão principal `ferro-e-pedra`, a última do ato 1 (cada personagem recebe só as 6 peças da própria classe; ver `docs/design/2026-12-02-valores-provisorios-missoes-ato-1.md`). O set do nível 10 continua para a 8.4c.

## Regras de detalhe

- **Base dos efeitos em porcentagem.** A "base" que a zona recebe passa a ser classe + nível + equipamento; os `buff`/`debuff` em porcentagem incidem sobre ela. Motivo: o equipamento faz parte dos atributos do personagem, e é a forma mais simples de somar sem mudar o cálculo dos efeitos.
- **O item trocado volta para o espaço do inventário de onde saiu o novo.** A mão secundária expulsa por arma de duas mãos vai para esse espaço se ele ficou vazio, senão para o primeiro espaço vazio. Desequipar usa o primeiro espaço vazio. Motivo: comportamento previsível, e a troca simples nunca falta lugar.
- **Jogador morto não equipa nem desequipa** (`EquipmentRejected(Dead)`), como já não anda nem escolhe alvo morto.
- **Toda recusa de sessão em jogo tem resposta** (`EquipmentRejected` com o motivo), para a tela da 5.4 poder mostrar o motivo. É diferente do `MoveInventoryItem`, que ignora pedido inválido.
- **A carga não reconfere classe nem nível** do item equipado (só existência, tipo, espaço e duas mãos). Se `data/` mudar o nível exigido de um item, o personagem não é barrado na entrada e o item continua equipado.
- **Aparência.** Os 8 espaços são enviados (inclusive a mão secundária), na ordem de `EquipmentSlot`, com `""` no vazio. O próprio jogador usa o `EntityAppearance` da própria entidade como estado do seu equipamento, sem mensagem separada de estado.
- **Personagens anteriores à migração** `AddCharacterEquipment` ficam sem equipamento (sem preenchimento retroativo); só os criados depois nascem equipados.

## Textos escolhidos na implementação

O plano deixou estes textos para a implementação. Todos são fáceis de trocar.

Recusas da carga de `startingEquipment` (`data/classes.json`), no campo `startingEquipment[n]`:

- "item 'x' não é equipamento";
- "a classe 'dk' não está nas classes permitidas do item 'x'";
- "item 'x' exige o nível N; o equipamento inicial precisa ser do nível 1";
- "item 'x' no espaço torso, já ocupado por 'y'";
- "item 'x' na mao_secundaria com a arma de duas mãos 'y'" (no campo do item da mão secundária).

Problemas do equipamento salvo (log da recusa de entrada, `equipamento inválido: <problema>`):

- "espaço N fora do intervalo 0 a 7";
- "espaço torso repetido";
- "item 'x' no espaço mao_principal não existe em items.json";
- "item 'x' no espaço torso não é equipamento";
- "item 'x' no espaço elmo é do espaço torso";
- "item 'x' no espaço mao_secundaria com a arma de duas mãos 'y' no espaço mao_principal".

Criação com equipamento inicial incoerente (só acontece com dados montados à mão, porque a carga de `data/` já recusa): log "Criação recusada: equipamento inicial da classe 'x' inválido: <problema>." e `RejectReason.Unknown`, sem gravar nada.
