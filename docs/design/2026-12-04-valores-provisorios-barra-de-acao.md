# Valores provisórios da barra de ação

Data: 2026-12-04

Status: **proposta provisória, a revisar pelo Lucas**. Issue #233.

O que é **decidido** (pelo Lucas, em 2026-12-03, no corpo da issue #233): muitas skills por classe, numa barra de ação grande, salva por personagem no servidor, com skills, buffs e consumíveis colocados por arrastar e soltar; recarga radial com os segundos; contador dos consumíveis; uso automático marcado com o clique direito (o uso de fato é do macro de caça, #232); teclas configuráveis; vida e mana com o valor numérico acima da barra.

O que segue é **decidido por delegação, a revisar**: as quatro escolhas dos comentários "Missão: decisão" da issue (2026-12-03) e as escolhas do plano (2026-12-04). Os números e textos estão em constantes `PROVISÓRIO` (`ActionBar`, `ActionBarKeymap`, `ActionBarLayout`, `ActionBarTexts` e os controles do cliente) e em `data/items.json` e `data/quests.json` (os dois com `"provisorio": true`); trocam editando só esses lugares. Regras técnicas em `docs/tecnico/barra-de-acao.md`.

## Decididas nos comentários da issue (por delegação, a revisar)

| Tema | Escolha |
| --- | --- |
| Espaços | 24, em duas fileiras de 6 de cada lado |
| Espaço central | Sem ação; mostra o nível numa moldura; reservado para a ultimate da classe no futuro |
| Tecla F × F1–F12 | Sem conflito (teclas diferentes) |
| Teclas padrão | `1`–`6` e `F1`–`F6` à esquerda; `7`, `8`, `9`, `0`, `-`, `=` e `F7`–`F12` à direita; configuráveis |
| Uso automático | Clique direito liga e desliga, com marca visível, salvo com a barra; o uso de fato é da #232 |

## Escolhas do plano (decidido por delegação, 2026-12-04, a revisar)

| Valor | Escolha | Motivo |
| --- | --- | --- |
| Ordem dos espaços | 0–5 cima-esquerda, 6–11 baixo-esquerda, 12–17 cima-direita, 18–23 baixo-direita | Números na fileira de cima, F na de baixo, como na referência da issue |
| Mesmo conteúdo em dois espaços | Não; pôr de novo move (o outro espaço esvazia) | Evita ambiguidade no uso automático da #232 |
| Consumível sem estoque na barra | O espaço fica, com contador 0 e ícone esmaecido | O jogador não perde a arrumação ao gastar a última unidade |
| Exigir o item no inventário para pôr na barra | Não | Arrastar já vem do inventário; a validação fica mais simples |
| Barra padrão | Só quando não há nenhuma linha salva: aprendidas em `InBarOrder` a partir do espaço 0 (a skill inicial da #230 cai no 0) | Personagem novo e anterior à migração entram com a skill inicial na tecla `1` |
| Skill aprendida | Vai ao primeiro espaço vazio | O jogador vê a skill nova sem abrir o livro |
| Onde ficam as teclas | No cliente (`user://preferencias.cfg`, seção `teclas`, chave `barra`), por máquina | Tecla é preferência de teclado; a barra (conteúdo) vai ao servidor |
| Teclas permitidas | A–Z (menos as reservadas), 0–9, `-`, `=`, F1–F12, sem modificador | Cobre o padrão e evita conflito com os atalhos do jogo |
| Teclas reservadas | W, A, S, D, F, I, C, L, M, K, Tab, Esc, Enter, Enter do teclado numérico | Já têm função no cliente |
| Livro de skills | Tecla K; janela de 360×320 no centro | Tecla livre, convenção do gênero |
| Clique esquerdo no espaço | Usa, como a tecla | Atalho de mouse comum no gênero |
| Buffs mostrados | Buffs e debuffs da própria entidade, até 9 visíveis (com mais, 8 e "+N"); debuff com borda vermelha `#d03030` | O servidor já manda os dois no `EffectApplied` |
| Tempo do buff | Segundos arredondados para cima; a partir de 60 s, "Nm" | Leitura rápida |
| Tamanhos (960×540) | Espaço 32×32, folga 2; bloco de 6×2 = 202×66; espaço central 44×44; folga de 8 entre os blocos e o centro; barra x 248..712, y 466..532 (margem 8) | 24 espaços cabem sem tocar o chat (x ≤ 388, y ≤ 428) |
| Vida e mana | Barras de 202×14, vida em x 248..450 e mana em x 510..712, y 448..462, texto de 11 px | Logo acima de cada bloco, como na referência |
| Fileira de buffs | Ícones de 20×20 com o tempo embaixo, x 510..712, y 414..444 | Acima da mana, longe do chat |
| Avisos curtos | Duas linhas de x 400 a 712, y 384..406 (aviso) e 360..382 (dica "F — Falar") | Acima dos buffs e fora do chat |
| Base da janela de diálogo | y 410 (era 452) | Fica acima dos buffs; a largura não muda |
| Canto inferior esquerdo | Só o nível e a experiência (x 8..228, base em y 532) | A vida e a mana foram para a barra |
| Fundo da barra | `panel_brown.png` do kit CC0 em 9-slice, margem 16, 4 px em volta dos espaços | Arte do kit já registrada em `docs/arte/licencas.md` |
| Recarga | Setor preto a 60 % que encolhe no sentido horário a partir do topo, com os segundos | Escurecimento radial da issue, mesma cor de antes |
| Moldura do automático | Borda dourada `#e0c050` de 2 px | Contraste com a borda cinza comum |
| Ícone `consumivel` | Quadrado `#9050b0` com borda a 50 % | Distinto das cores de espaço e de missão |
| `tonico-de-cicatriz` | "Tônico de cicatriz"; `restoreHp` 60, `restoreMp` 0, `cooldownMs` 10000, empilha até 50 | Feito da erva-de-cicatriz do templo; 60 é metade da vida do DK no nível 1 |
| `infusao-de-vigilia` | "Infusão de vigília"; `restoreHp` 0, `restoreMp` 40, `cooldownMs` 10000, empilha até 50 | Cerca de metade da mana do Mago no nível 1 |
| De onde vêm os tônicos | `chegada-a-tharn`: 5 de cada; `coelhos-dos-pastos`: 5 tônicos de cicatriz | Recompensa de missão é a fonte mais simples hoje; personagens que já passaram dessas missões não recebem (aceito na fase de testes) |
| Recusa `AlreadyFull` | Recusa sem gastar | Não desperdiçar o tônico |

## Textos

| Uso | Texto |
| --- | --- |
| Item inexistente ou não usável | "Este item não pode ser usado." |
| Sem o item | "Você não tem este item." |
| Recarga | "Item em recarga." |
| Cheio (item misto) | "Vida e mana já estão cheias." |
| Cheio (só vida) | "Sua vida já está cheia." |
| Cheio (só mana) | "Sua mana já está cheia." |
| Tecla reservada | "Esta tecla já tem outra função." |
| Livro: título | "Livro de skills" |
| Livro: botões | "Teclas", "Restaurar padrão", "Fechar" |
| Livro: troca de tecla | "Aperte a nova tecla. Esc cancela." |
| Livro: skill não aprendida | "Aprenda com o mestre da classe." e "Nível N" |
| Dica do automático | "Uso automático: ligado" ou "Uso automático: desligado" |
| Dica do consumível | "Consumível", "Restaura N de vida", "Restaura N de mana", "Recarga: N s" |

## Escolhas de execução (decididas por delegação, 2026-12-04, a revisar)

Valores pequenos que o plano não fixou, escolhidos na implementação e trocáveis nas constantes:

- Fonte da tecla e do contador no espaço: 10 px; dos segundos da recarga: 14 px; do tempo do buff: 9 px.
- Contador do consumível: sempre visível (inclusive 1), para o jogador ver quantos restam; o ícone esmaece a 35 % com 0.
- Arrastar do livro: pelo ícone ou pelo nome da skill aprendida.
- Teclas com Ctrl, Alt ou Meta seguradas não usam a barra (o Alt+Enter continua com a tela cheia).

## Pontos para revisar

- Personagens que já entregaram `chegada-a-tharn` ou `coelhos-dos-pastos` não recebem os tônicos.
- Uma barra que o jogador esvaziou inteira não tem linha salva: na próxima entrada, volta à barra padrão.
- A recarga dos itens não é gravada: sair e entrar zera.
- Os `.uid` dos scripts novos do cliente e o `.import` do `consumivel.png` saem do Godot depois, fora da esteira, junto com a conferência visual (prints em 960×540, arrastar, clique direito, buffs).
