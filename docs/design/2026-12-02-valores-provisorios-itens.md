# Valores provisórios de itens e inventário

Data: 2026-12-02

Status: **proposta provisória, a revisar pelo Lucas**. Entraram com a tarefa 5.1 (issue #60). Os itens ficam em `data/items.json` (`"provisorio": true`) e trocam editando só `data/`. O tamanho do inventário (`Inventory.SlotCount`) e a coluna do item (`ValdrenDbContext.ItemIdMaxLength`) ficam no código, marcados como `PROVISÓRIO`. As regras técnicas estão em `docs/tecnico/inventario.md` e o formato em `docs/tecnico/formato-de-dados.md`.

O que já é **decidido** e não muda aqui (`docs/design/2026-11-30-base-do-jogo.md`): os 8 espaços de equipamento e a tabela de classes, com as armas de cada uma (DK: espada e escudo; Arqueiro: arco de duas mãos; Mago: cajado de duas mãos; Healer: cetro e escudo). Os nomes seguem o mundo e o tom de `docs/design/2026-12-01-mundo-e-historia.md` e `docs/design/2026-12-01-regiao-campos-de-tharn.md`.

## Inventário

| Valor | Escolha | Motivo |
| --- | --- | --- |
| Espaços do inventário | 30 (`Inventory.SlotCount`) | Fixado na issue como provisório. |
| `ItemIdMaxLength` | 64 | Igual ao `ZoneIdMaxLength`; cobre os ids de item com folga. |
| Atributos que um bônus pode mudar | `maxHp`, `maxMp`, `physicalAttack`, `magicAttack`, `physicalDefense`, `magicDefense` | São os atributos de combate que equipamento costuma dar. Intervalo, alcance e regeneração ficam de fora; a soma dos bônus entrou na 5.2 (ver `docs/design/2026-12-02-valores-provisorios-equipamento.md`). Trocar depois é acrescentar o nome na lista do carregador (`GameDataLoader.ItemBonusStatNames`) e no `Equipment.TotalBonuses`. |

## Itens de exemplo

| Id | Nome | Tipo | Detalhes | Motivo |
| --- | --- | --- | --- | --- |
| `espada-de-desbravador` | Espada de Desbravador | equipamento | `mao_principal`, `dk`, nível 1, uma mão, `physicalAttack` +3 | Arma do DK (espada e escudo); "Desbravador" é o nome do jogador no mundo. Bônus pequeno perto do ataque físico 12 do DK no nível 1. |
| `escudo-de-tabuas` | Escudo de Tábuas | equipamento | `mao_secundaria`, `dk` e `healer`, nível 1, uma mão, `physicalDefense` +2 | DK e Healer usam escudo; exemplo de item para mais de uma classe e de mão secundária. |
| `arco-de-freixo` | Arco de Freixo | equipamento | `mao_principal`, `arqueiro`, nível 1, duas mãos, `physicalAttack` +3 | Arco de duas mãos da tabela de classes. |
| `cajado-de-aprendiz` | Cajado de Aprendiz | equipamento | `mao_principal`, `mago`, nível 1, duas mãos, `magicAttack` +3 | Cajado de duas mãos da tabela de classes. |
| `cetro-do-templo` | Cetro do Templo | equipamento | `mao_principal`, `healer`, nível 1, uma mão, `magicAttack` +2, `maxMp` +5 | Cetro do Healer; o templo é o do Irmão Doran, na Vila de Tharn. |
| `gibao-de-tharn` | Gibão de Tharn | equipamento | `torso`, as quatro classes, nível 1, `physicalDefense` +2, `maxHp` +10 | Peça de armadura comum; exemplo de bônus com dois atributos. |
| `capa-de-viagem` | Capa de Viagem | equipamento | `capa`, as quatro classes, nível 5, `magicDefense` +1 | Exemplo de nível exigido acima de 1 (set do nível 5). |
| `carta-do-comprador` | Carta do Comprador | missão | não empilha (pilha 1) | A carta que cai com Brask no ato 2 da região. |
| `pedra-com-marca` | Pedra com Marca do Reino | missão | empilha até 20 | As pedras trabalhadas com marcas do antigo reino do ato 1; exemplo de item de coleta empilhável. |

Desde a tarefa 8.6 (issue #83), os itens de exemplo continuam em `data/items.json` sem mudança, ao lado dos sets e armas dos Campos de Tharn. As armas e o escudo acima seguem sendo as armas do nível 1 de cada classe; o gibão, as calças, as botas e a capa de viagem deixaram de ser o equipamento inicial (que passou a ser o set do nível 1 da classe) e não fazem parte de nenhum set. Ficam para não trancar personagens já criados com elas. Detalhes em `docs/design/2026-12-02-valores-provisorios-equipamento.md`.

## Textos e detalhes escolhidos na implementação

O plano não fixou estes pontos. São escolhas da implementação, todas fáceis de trocar:

- **Mensagens de campo de equipamento num item `missao`.** O plano dava só a de `slot` ("só equipamento tem espaço"). Para os outros quatro campos:
  - `allowedClasses`: "só equipamento tem classes permitidas";
  - `requiredLevel`: "só equipamento tem nível exigido";
  - `twoHanded`: "só equipamento tem duas mãos";
  - `bonuses`: "só equipamento tem bônus".
- **Duas mãos fora da mão principal.** A mensagem cita o espaço que veio: "só a mão principal pode ser de duas mãos, veio mao_secundaria". O exemplo do plano dizia "veio escudo em mao_secundaria".
- **`allowedClasses` que não é lista.** A mensagem é "esperado lista de ids, veio <tipo>".
- **Bônus.** Valor negativo é aceito (só o 0 é recusado), para permitir item com troca de atributo. Chave ausente vale 0.
- **Problemas do inventário salvo** (log da recusa de entrada):
  - "item 'x' no espaço N não existe em items.json";
  - "espaço N fora do intervalo 0 a 29";
  - "espaço N repetido";
  - "quantidade Q do item 'x' no espaço N fora de 1 a M".
- **Mover para uma pilha cheia do mesmo item** troca os dois espaços. Trocar dois conteúdos idênticos é aceito sem mudar nenhum espaço, então não gera nenhum `InventorySlotChanged`.
- **Inventário inválido na entrada do mundo.** O `GameStep` fecha a sessão sem entrar, igual à classe ou ao nível inválidos. O serviço já recusa antes, mas o ciclo nunca deixa exceção escapar.
- **Igualdade das cópias.** `CharacterSnapshot`, `InventoryState` e `EquipmentData` comparam pelo conteúdo das listas (inventário, espaços e classes), não pela referência.
