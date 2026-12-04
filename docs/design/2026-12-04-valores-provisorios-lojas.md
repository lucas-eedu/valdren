# Valores provisórios das lojas de jogador e do ouro

Data: 2026-12-04

Status: **proposta provisória, a revisar pelo Lucas.** Valores, textos e escolhas da issue #237 (lojas de jogador, estilo L2). O item `ouro` fica em `data/items.json`, que já está marcado com `"provisorio": true`. O resto não tem arquivo de dados: são regras do servidor e textos do cliente, em constantes marcadas `PROVISÓRIO` em `src/Valdren.Shared/Shops/ShopRules.cs` (alcance, limites, título, preço e taxa), `src/Valdren.Shared/Economy/EconomyRules.cs` (`GoldPerMonsterLevel`), `src/Valdren.Shared/Chat/ChatCommandParser.cs` (`ShopCommand`) e nos textos de `src/Valdren.Shared/Shops/ShopTexts.cs`, `src/Valdren.Shared/Items/ItemTooltip.cs` (`CurrencyType`) e `src/Valdren.Shared/Chat/ChatClientTexts.cs` (o comando desconhecido). As cores da placa ficam em `client/Main.cs` e a do ícone em `tools/gerar-icones-provisorios.cs`. Como funciona está em `docs/tecnico/2026-12-04-lojas-de-jogador.md`.

## O que foi decidido e o que é proposta

- **Decidido por delegação** (2026-12-03, no corpo da issue, **a revisar**): abrir loja de venda ou de compra parado em zona segura, com título sobre a cabeça; comprar pelo clique no personagem, com compra atômica; fechar ao mover ou fechar, sem loja offline; a taxa em ouro e o log.
- **Decidido por delegação** (2026-12-04, #237, **a revisar**): as escolhas abaixo.
- **Proposta** (2026-12-04, **a revisar**): a tabela de valores e os textos.

## Escolhas (decididas por delegação, 2026-12-04, #237, a revisar)

- **Moeda:** não existia. O ouro entra como **item do inventário** (`ouro`, tipo `moeda`), não como carteira com coluna no banco. Motivos: sem migração, atomicidade pelo mesmo `Inventory.TryExchange` e pela gravação conjunta da #236, e é o modelo do Lineage 2 (adena). Consequência: o ouro entra na troca da #236 como qualquer item, sem o "campo novo" que a #236 previa.
- **Fonte de ouro:** cada monstro morto dá ouro a quem recebe o abate, pelo ponto único do loot (`DeliverLoot`), dividido entre os elegíveis. Sem ela a loja não teria uso em jogo. O rebalanceamento da economia fica para a issue própria citada na #232.
- **Sem reserva:** abrir a loja não trava os itens; cada negócio confere de novo e falha com `OwnerUnavailable` se o dono não tiver mais. É mais simples que bloquear inventário, troca e uso de item do dono enquanto a loja está aberta.
- **Loja imutável:** para mudar preço ou itens, fecha e abre de novo (id novo). O `ShopDeal` leva id e preço vistos, e a mudança vira `ShopChanged`.
- **Loja de compra:** os itens desejados entram pelo arrasto de um que o dono já tem. Escolher num catálogo de todos os itens fica para depois.
- **Clique no personagem:** é o item "Ver loja" do menu do botão direito, que já existe (grupo e troca), em vez de um clique esquerdo novo. O item fica desativado sobre quem não tem placa.
- **Abrir a loja:** pelo comando `/loja`. Um botão no HUD fica para depois.
- **Pose sentada:** sentado no chão (quadro 0 da `sit`, `CharacterAnimations.SitFrame`), virado para o sul, para todos; capa, escudo e armas ocultos; desde a #272, decidido por delegação, a revisar. A arte da `sit` veio da #258; a coluna 1 (pernas cruzadas) também serve no chão, trocando a constante.
- **Registro (log):** linha de texto no log do servidor, sem tabela no banco (como na troca da #236).
- **Comércio no escopo da base:** "comércio entre jogadores" estava fora da base. A loja de jogador e o ouro entram por esta issue, por delegação e a revisar. Loja de NPC e leilão continuam fora.

## Valores

| Valor | Proposta | Motivo |
| --- | --- | --- |
| Moeda | item `ouro` ("Ouro"), tipo `moeda`, pilha até 1.000.000.000 | Como a adena do L2: sem migração, entra na troca e no loot sem caminho novo; a pilha cabe em `int` com folga. |
| Ouro por monstro | `GoldPerMonsterLevel = 3`: nível × 3, dividido entre os elegíveis do abate (mínimo 1 cada) | Fonte mínima para a loja ter uso. Um javali de nível 2 dá 6; a divisão em grupo segue a lógica da experiência compartilhada e evita multiplicar ouro em grupo. |
| Ouro nos testes | `ZoneOptions.GoldPerMonsterLevel` padrão 0 | Os testes de abate atuais não mudam; só o `Program.cs` liga. |
| Taxa | 2% do total, para baixo, paga por quem recebe o ouro | "Pequena taxa" da issue; venda abaixo de 50 de ouro não paga, para não punir o comércio do começo. |
| Alcance de ver e negociar | 5 tiles (Chebyshev), mesma zona | Igual ao da troca (#236). |
| Máximo de entradas | 8 | Janela legível em 960×540; limita a mensagem. |
| Título | até 24 caracteres, sem caractere de controle | Cabe sobre a cabeça na resolução base. |
| Preço unitário | 1 a 10.000.000; total por entrada até 1.000.000.000 | Evita estouro de `int` e erro de digitação absurdo. |
| Pose do dono | sentado no chão (quadro 0 da `sit`), virado para o sul, para todos; capa, escudo e armas ocultos; desde a #272, decidido por delegação, a revisar | A `sit` existe só no corpo, na cabeça, no cabelo e nas roupas (#258); o sul é a vista mais legível para quem passa. Andar ganha de sentado, e dano ou ataque voltam à pose sentada. |
| Entrada esgotada | fica na lista com 0; a loja fecha quando todas esgotam | Índices estáveis no `ShopDeal`; o fechamento automático é o do L2. |
| Ícone do ouro | chave `moeda`, cor sólida âmbar (`#E8B830`) gerada pelo script | Mesmo padrão dos ícones provisórios atuais. |
| Cor da placa | venda `#F0C040` (dourado), compra `#60C0F0` (azul claro) | Diferencia o tipo de longe, sem conflitar com o nome (branco) nem com o próprio nome (amarelo claro). |
| Janelas | montagem e loja vista com 480×340 px, no centro | Cabem com folga em 960×540, com as 8 entradas e os botões. |
| Item novo na montagem | entra com a quantidade inteira do espaço arrastado (somada à da entrada do mesmo item, até o total do inventário) e preço 1 | Mesmo gesto da troca; o preço é ajustado no campo. |

## Textos

| Uso | Texto |
| --- | --- |
| Menu do botão direito | "Ver loja" |
| Botões | "Abrir loja", "Fechar loja", "Comprar", "Vender" |
| Tipos | "Loja de venda", "Loja de compra" |
| Campos | "Título da loja", "Quantidade", "Preço" |
| Entrada | "Restam {n}", "Esgotado" |
| Dica da montagem | "Arraste itens do inventário para cá." |
| Tipo do item no tooltip | "Moeda" |
| Negócio, para o cliente | "Você comprou {item} x{q} de {dono} por {total} de ouro." ou "Você vendeu {item} x{q} a {dono} por {total} de ouro (taxa {t})." |
| Negócio, para o dono | "{nome} comprou {item} x{q} por {total} de ouro (taxa {t})." ou "{nome} vendeu {item} x{q} por {total} de ouro." |
| `Closed` | "Você fechou a loja." |
| `Moved` | "A loja fechou porque você se moveu." |
| `Died` | "A loja fechou porque você morreu." |
| `Completed` | "Tudo negociado: a loja fechou." |
| Loja vista que fecha | "A loja fechou." |
| Recusas (`ShopRejectReason`, na ordem do enum a partir de `InvalidKind`) | "Tipo de loja inválido.", "Não é possível abrir loja morto.", "Lojas só em zona segura.", "Não é possível abrir loja em combate.", "Sua loja já está aberta.", "Termine a troca antes de abrir a loja.", "Título inválido (até 24 caracteres).", "Coloque pelo menos um item.", "Itens demais (máximo de 8).", "Quantidade inválida.", "Preço inválido (de 1 a 10.000.000).", "Total alto demais.", "Esse item não pode ser negociado.", "Item repetido na loja.", "Você não tem essa quantidade.", "Ouro insuficiente.", "Essa loja não existe mais.", "Longe demais da loja.", "A loja mudou; confira de novo.", "Essa loja é sua.", "Não há tantas unidades.", "O dono da loja não tem mais isso.", "Inventário cheio.", "O inventário do dono está cheio." |
| Comando desconhecido | "Comando desconhecido: {comando}. Use /g, /convidar, /sair, /recolher, /trocar ou /loja." (desde a #244: "... /loja ou /cacar.", ver `docs/design/2026-12-04-valores-provisorios-macro-de-caca.md`) |

Mesmo tom curto da troca e do loot. O ouro recebido do monstro sai pelo texto do loot (`LootTexts`), sem texto novo. Nenhum desses valores contradiz o decidido.
