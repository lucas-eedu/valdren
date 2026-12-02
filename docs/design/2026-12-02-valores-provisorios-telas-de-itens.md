# Valores provisórios das telas de inventário e equipamento

Data: 2026-12-02

Status: **proposta provisória, a revisar pelo Lucas.** Valores de interface e textos da tarefa 5.4 (#63): teclas, camada, grade, posição das janelas, ícones, destaque de item que não pode ser usado, aviso de recusa, nomes e formato da dica e do painel de atributos. Nenhum é número de balanceamento; todos ficam em constantes marcadas `PROVISÓRIO` no código (`Valdren.Shared/Items/ItemTexts.cs`, `ItemTooltip.cs`, `Valdren.Shared/Stats/StatsPanelText.cs`, `client/PlayerMessages.cs`, `client/Screens/ItemSlotControl.cs`, `InventoryWindow.cs` e `tools/gerar-icones-provisorios.cs`). Não vão para `data/`: não são dados de jogo lidos pelo servidor, como os de `docs/design/2026-12-02-valores-provisorios-interface-de-combate.md`.

As 8 posições de equipamento e a regra de duas mãos são **decididas** (`docs/design/2026-11-30-base-do-jogo.md`) e não entram aqui.

Como funcionam, no código: `docs/tecnico/telas-de-itens.md`.

## Valores

| Valor | Proposta | Onde | Motivo |
| --- | --- | --- | --- |
| Teclas | I inventário, C equipamento, Esc fecha (antes de limpar o alvo) | `client/Main.cs` | Pedido da issue; Esc fechar janela primeiro é a convenção do gênero e evita perder o alvo ao fechar |
| Camada das janelas | `CanvasLayer` 6 | `client/Main.cs` | Acima do HUD (4) e do minimapa (5), abaixo da tela de morte (8) e da de carregamento (10) |
| Grade do inventário | 6 colunas × 5 linhas, espaço de 40 px com ícone de 32 px | `InventoryWindow.tscn`, `ItemSlotControl.SlotSize`, `IconSize` | 30 espaços cabem numa janela compacta; o ícone segue o tile de 32 |
| Grade do equipamento | 2 colunas (nome e espaço), 8 linhas na ordem de `EquipmentSlot` | `EquipmentWindow.tscn` (`Slots`, `columns = 2`) | Escolhido na implementação: o nome ao lado de cada espaço deixa claro onde vai cada peça, sem desenhar um boneco |
| Posição das janelas | inventário à direita, equipamento à esquerda, centradas na vertical, a 16 px da borda | `InventoryWindow.ScreenMargin` | As duas abertas juntas não se cobrem nem cobrem o boneco no centro |
| Ícones | 32×32, cor sólida com borda de 2 px na mesma cor a 50 % do brilho; um por chave | `tools/gerar-icones-provisorios.cs` | Cor sólida por tipo, decidido pelo dono; a borda separa o ícone do fundo |
| Cores dos ícones | `mao_principal` `#b0b0b8`, `mao_secundaria` `#8a6a40`, `elmo` `#7080a0`, `torso` `#a05030`, `perna` `#806040`, `luva` `#c09060`, `bota` `#5a4030`, `capa` `#4a6a48`, `missao` `#e0d090` | `tools/gerar-icones-provisorios.cs` | Tons distintos entre si e do fundo escuro; missão em cor de pergaminho |
| Fundo do espaço | `#303030` com borda de 1 px `#606060` | `ItemSlotControl.BackgroundColor`, `BorderColor` | Escolhido na implementação: escuro, separa os espaços sem competir com os ícones |
| Destaque de não utilizável | fundo do espaço `#802020` e ícone modulado `#ff8080` | `ItemSlotControl.UnusableColor`, `UnusableModulate` | "Destacado em vermelho" da issue, sem esconder o ícone |
| Sem a classe do personagem | classe `null` ou vazia não destaca nada e a dica não traz aviso de classe nem de nível | `ItemUsability.Check`, `ItemTooltip.Build` | Escolhido na implementação: antes de a classe chegar do servidor não há como saber; pintar tudo de vermelho sem informação engana mais que não destacar |
| Item desconhecido ou sem dados | ícone de missão, dica só com o id do item, sem destaque vermelho | `ItemSlotControl` | Escolhido na implementação: o espaço continua visível e arrastável e o id ajuda a achar o dado que falta; não há como saber se o item pode ser usado |
| Tempo do aviso de recusa | 3 s | `InventoryWindow.NoticeSeconds` | Igual ao aviso de subida de nível |
| Botão de fechar | "X" no canto do título | `InventoryWindow.tscn`, `EquipmentWindow.tscn` | Escolhido na implementação: pequeno e conhecido; Esc também fecha |

## Textos

| Texto | Proposta | Onde |
| --- | --- | --- |
| Títulos | "Inventário", "Equipamento", "Atributos" | `PlayerMessages.InventoryTitle`, `EquipmentTitle`, `AttributesTitle` |
| Nomes dos espaços | Mão principal, Mão secundária, Elmo, Torso, Perna, Luva, Bota, Capa; "(bloqueada)" na secundária com arma de duas mãos | `ItemTexts.SlotName`, `ItemTexts.OffHandBlocked` |
| Dica | linha 1 o nome; "Equipamento — {espaço}" (+ ", duas mãos"); "Nível exigido: {n}"; "Classes: {A}, {B}" (nomes de `data/classes.json`, na ordem do item); "{atributo} +{n}" por bônus diferente de 0; "Item de missão"; "Quantidade: {q} / {max}" só em empilhável; aviso "Sua classe não pode usar este item." ou "Requer o nível {n}." | `ItemTooltip` |
| Nomes dos atributos | Vida máxima, Mana máxima, Ataque físico, Ataque mágico, Defesa física, Defesa mágica, Intervalo de ataque, Alcance, Regeneração de vida, Regeneração de mana | `ItemTexts`, `StatsPanelText` |
| Painel de atributos | "{atributo} {total}" com " (+{bônus})" quando o bônus é maior que 0; intervalo "{s} s", alcance "{n} tiles", regeneração "{x}/s", com vírgula decimal | `StatsPanelText.Lines` |
| Recusas | InvalidSlot "Espaço inválido."; EmptySource "Não há item nesse espaço."; NotEquipment "Esse item não pode ser equipado."; WrongSlot "Esse item não vai nesse espaço."; WrongClass "Sua classe não pode usar esse item."; LevelTooLow "Seu nível é baixo para esse item."; OffHandBlocked "A arma de duas mãos ocupa a mão secundária."; InventoryFull "Inventário cheio."; Dead "Não é possível trocar de equipamento enquanto morto."; None e valor fora do enum "O servidor recusou o pedido." | `ItemTexts.ForReject` |

## O que fica de fora

- Arte final dos ícones e das janelas.
- Largar item no chão, comércio e consumíveis.
