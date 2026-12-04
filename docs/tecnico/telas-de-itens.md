# Telas de inventário e equipamento no cliente

Tarefa 5.4 (#63). O cliente ganha a janela de inventário (tecla I, 30 espaços) e a de equipamento (tecla C, 8 espaços com o nome de cada um e os atributos do personagem já com os bônus). **Sem mudança de protocolo nem de servidor**: o cliente usa só as mensagens que já existiam na versão 11 (`InventoryState`, `InventorySlotChanged`, `MoveInventoryItem`, `EquipItem`, `UnequipItem`, `EntityAppearance`, `EquipmentRejected` e `PlayerStatus`). As 8 posições e a regra de duas mãos são **decididas** (`docs/design/2026-11-30-base-do-jogo.md`, `docs/tecnico/equipamento.md`) e aplicadas pelo servidor; o cliente só mostra. Teclas, textos, cores e tamanhos são **provisórios** (`docs/design/2026-12-02-valores-provisorios-telas-de-itens.md`).

## Onde está o código

Lógica testável, em `Valdren.Shared` (com testes em `tests/Valdren.Tests`):

- `Items/ItemTexts.cs`: nome de cada espaço, nome de cada bônus e o texto de cada `EquipmentRejectReason` (`ItemTexts.ForReject`; valor fora do enum cai no texto genérico) (`ItemTextsTests`).
- `Items/ItemUsability.cs`: se o personagem pode usar o item e por quê (classe ou nível) (`ItemUsabilityTests`).
- `Items/ItemTooltip.cs`: o texto da dica (`ItemTooltipTests`).
- `Items/ItemIcons.cs`: a chave do ícone de cada item e a lista das 9 chaves (`ItemIconsTests`).
- `Items/ItemActions.cs`: qual pedido cada gesto envia (`ItemActionsTests`).
- `Items/ClientItemState.cs`: o espelho do inventário e do equipamento do próprio personagem (`ClientItemStateTests`).
- `Stats/StatsPanelText.cs`: as linhas do painel de atributos (`StatsPanelTextTests`).

Cliente (Godot, conferido à mão):

- `client/Screens/ItemSlotControl.cs`: um espaço (fundo, ícone, quantidade), com a dica nativa (`TooltipText`), o clique duplo e o arrastar e soltar nativos do Godot.
- `client/Screens/InventoryWindow.tscn` e `.cs`: a janela de inventário, com a grade de 6 colunas montada com um espaço por posição (a quantidade vem do `SlotCount` do `InventoryState`).
- `client/Screens/EquipmentWindow.tscn` e `.cs`: a janela de equipamento, com os 8 espaços na ordem de `EquipmentSlot` e o painel de atributos.
- `client/ItemIconTextures.cs`: cache das texturas dos ícones, lidas do PNG cru como em `client/LpcTextures.cs`; sem o PNG cru (cliente exportado), usa a textura importada (`ResourceLoader.Exists` + `GD.Load<Texture2D>`).
- `client/Main.cs`: teclas, mensagens, estado espelhado e envio dos pedidos.
- `client/PlayerMessages.cs`: títulos das janelas.

As janelas ficam na camada 6 (`WindowsLayer`), acima do HUD (4) e do minimapa (5) e abaixo da tela de morte (8) e da de carregamento (10). O inventário fica encostado à direita e o equipamento à esquerda, os dois centrados na vertical.

## Teclas

- **I** (tecla física, sem eco): abre ou fecha o inventário.
- **C** (tecla física, sem eco): abre ou fecha o equipamento.
- **Esc**: fecha as janelas abertas; sem janela aberta, limpa o alvo como antes (`docs/tecnico/interface-de-combate.md`).
- I e C só funcionam em jogo, sem campo de texto em foco e sem a tela de carregamento. Cada janela também tem um botão de fechar.

## Gestos e o pedido de cada um

| Gesto | Pedido |
| --- | --- |
| Clique duplo num equipamento no inventário | `EquipItem(espaço, slot do item)` |
| Clique duplo num consumível no inventário (#233) | `UseItem(id do item)` |
| Clique duplo num espaço vazio, num item de missão ou num id desconhecido do inventário | nada |
| Clique duplo num espaço ocupado do equipamento | `UnequipItem(slot)` |
| Clique duplo num espaço vazio do equipamento | nada |
| Arrastar do inventário para outro espaço do inventário | `MoveInventoryItem(de, para)` |
| Arrastar do inventário para um espaço de equipamento | `EquipItem(espaço, slot do destino)`, mesmo que o servidor vá recusar, para a recusa aparecer |
| Arrastar do equipamento para um espaço ou para o fundo do inventário | `UnequipItem(slot)` |
| Soltar no mesmo lugar, de equipamento para equipamento ou no fundo a partir do inventário | nada |
| Arrastar um consumível do inventário para um espaço da barra de ação (#233) | `SetActionBarSlot(espaço, Item, id, false)`; equipamento e item de missão não são aceitos pela barra |

Nenhum pedido sai com a tela de carregamento visível, fora do jogo ou sem conexão. Clicar dentro de uma janela não escolhe alvo no mundo: a janela pega o clique (`MouseFilter = Stop`) e ele não chega ao `_UnhandledInput`.

## Quando a tela muda

Só com a resposta do servidor. Nenhum gesto mexe no que aparece na tela:

- `InventoryState` (ao entrar no mundo) troca o inventário inteiro;
- `InventorySlotChanged` troca um espaço (`""` e quantidade 0 esvaziam);
- o `EntityAppearance` da própria entidade troca o equipamento (8 ids, `""` no espaço vazio);
- `PlayerStatus` troca o painel de atributos e o nível usado no destaque.

A classe do personagem vem da última `CharacterList`, pelo nome pedido ao entrar (o `PlayerStatus` não traz a classe). O estado fica no `ClientItemState` mesmo com as janelas fechadas; abrir uma janela mostra o estado do momento.

- A troca de zona mantém o estado e as janelas: o servidor não reenvia o inventário nela.
- Voltar ao login limpa o estado e fecha as janelas; a próxima entrada começa com tudo fechado e preenchido pelo servidor.

## O que cada espaço mostra

- O ícone pela chave de `ItemIcons` (o espaço do equipamento, `missao` ou, desde a #233, `consumivel`), a quantidade em pilhas acima de 1 e a dica de `ItemTooltip`: nome; tipo e espaço (com "duas mãos"); nível exigido; classes; um bônus por linha; no consumível, "Consumível", "Restaura N de vida", "Restaura N de mana" e "Recarga: N s" (#233); quantidade só em item empilhável; e o aviso quando o personagem não pode usar o item.
- Item que o personagem não pode usar (classe ou nível, na mesma ordem do servidor) fica com o fundo vermelho e o ícone avermelhado. Item de missão e consumível nunca ficam vermelhos. Sem a classe (lista não recebida, classe `null` ou vazia), nada fica vermelho e a dica não traz aviso.
- Item desconhecido ou sem dados (id que não está nos dados do cliente): ícone de missão, dica só com o id do item e nenhum destaque vermelho.
- Na janela de equipamento, a mão secundária aparece "(bloqueada)" quando há arma de duas mãos na principal.
- Painel de atributos: os 10 atributos do último `PlayerStatus` (já com os bônus); nos 6 que o equipamento muda, "(+N)" com a soma dos bônus dos itens equipados quando N > 0. Intervalo em segundos, alcance em tiles e regenerações em pontos por segundo, com vírgula decimal sem depender da cultura da máquina.

## Recusas

Cada `EquipmentRejected` mostra o texto de `ItemTexts.ForReject` por 3 s na linha de aviso das janelas abertas. Com as duas fechadas, nada aparece. O `MoveInventoryItem` inválido continua sem resposta do servidor (`docs/tecnico/inventario.md`).

## Ícones

Os 11 ícones (`client/assets/provisorio/icones/<chave>.png`; o `consumivel.png`, `#9050b0`, desde a #233, e o `moeda.png` do ouro, `#e8b830`, desde a #237) são PROVISÓRIOS: quadrados de 32×32 de cor sólida com borda de 2 px na mesma cor a 50 % do brilho, um por chave. São gerados por `tools/gerar-icones-provisorios.cs`, que grava sempre os mesmos bytes, sem nada baixado:

```
dotnet run tools/gerar-icones-provisorios.cs -- <raiz do repositório>
```

O teste `ItemIconsTests` confere que todo item de `data/items.json` tem chave e que cada chave tem um PNG de 32×32. Ícone ausente vira um erro no log (um por caminho) e o espaço mostra só o fundo. Registro em `docs/arte/licencas.md` (sem ativo de terceiros).

## Limitações

- Desequipar arrastando para um espaço do inventário põe o item no **primeiro espaço vazio**, não no espaço onde foi solto: o `UnequipItem` só leva o espaço de equipamento, e a regra é do servidor (`docs/tecnico/equipamento.md`). Depois, o jogador pode arrastar o item para onde quiser.
- Arrastar de um espaço de equipamento para outro não faz nada (cada item só vai no próprio espaço).

## O que fica fora

- Largar item no chão, loja e leilão. Consumíveis e a barra de ação foram feitos na #233 (`docs/tecnico/barra-de-acao.md`); a troca direta entre jogadores, que aceita item arrastado do inventário para a própria oferta, na #236 (`docs/tecnico/2026-12-04-troca-entre-jogadores.md`).
- Arte final dos ícones.
