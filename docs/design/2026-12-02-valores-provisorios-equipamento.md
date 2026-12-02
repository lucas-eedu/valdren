# Valores provisórios de equipamento

Data: 2026-12-02

Status: **proposta provisória, a revisar pelo Lucas**. Entraram com a tarefa 5.2 (issue #61). Os itens novos e o equipamento inicial ficam em `data/items.json` e `data/classes.json` (os dois com `"provisorio": true`) e trocam editando só `data/`. As regras de detalhe ficam no código e estão descritas abaixo. As regras técnicas estão em `docs/tecnico/equipamento.md` e o formato em `docs/tecnico/formato-de-dados.md`.

O que já é **decidido** e não muda aqui: os 8 espaços de equipamento e a arma de duas mãos bloqueando a mão secundária (`docs/design/2026-11-30-base-do-jogo.md`, aplicados pela issue); as armas de cada classe (tabela de classes do mesmo documento); nascer com o set e a arma iniciais já equipados (`docs/design/2026-12-01-regiao-campos-de-tharn.md`). Os sets reais ficam para a tarefa 8.6.

## Itens novos

| Id | Nome | Detalhes | Motivo |
| --- | --- | --- | --- |
| `calcas-de-lavrador` | Calças de Lavrador | `equipamento`, `perna`, as quatro classes, nível 1, uma mão, `physicalDefense` +1 | Peça simples para o set inicial; os Campos de Tharn são terra de lavoura, e o Desbravador começa com roupa comum. |
| `botas-de-couro-cru` | Botas de Couro Cru | `equipamento`, `bota`, as quatro classes, nível 1, uma mão, `physicalDefense` +1 | Mesma lógica; bônus mínimo, menor que o do gibão, para o set inicial não pesar no balanceamento do nível 1. |

## Equipamento inicial

Campo `startingEquipment` de `data/classes.json`, reaproveitando os itens da tarefa 5.1:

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
