# Valores provisórios da seleção de personagem

Data: 2026-12-03

Status: **proposta provisória, a revisar pelo Lucas.** Valores de interface da #156 (tela de seleção de personagem). São textos e valores de layout, não números de balanceamento nem dados lidos pelo servidor. Por isso, como na #152 e na #153, nenhum vai para `data/`. Ficam em constantes marcadas `PROVISÓRIO` (`CharacterListScreen`, `ClassBadges`, `PlayerMessages`, `SelectionPreferences`, `LastCharacterKey`, `CharacterSelection`), em `client/Screens/CharacterListScreen.tscn` e no `client/Interface/ValdrenTheme.tres`.

## Valores

| Valor | Proposta | Onde | Motivo |
| --- | --- | --- | --- |
| Disposição | cartões numa coluna à direita (300 px de largura, margem de 24 px), boneco no foco de luz, barra inferior com "Voltar ao login" à esquerda e "Entrar no mundo" no centro | `CharacterListScreen.tscn` | O foco de luz de `fundo-selecao.png` fica no centro-esquerdo; a coluna à direita cobre o rio, não a praça |
| Ponto dos pés | (432, 336) em pixels da imagem de 960×540, levado à tela por `BackdropScale.MapPoint` | `CharacterListScreen.FeetPoint` | Centro do foco de luz da praça, um pouco abaixo, para a cabeça ficar na luz; conferir na tela |
| Escala do boneco | 3 (o quadro de 64 px vira 192 px) | `CharacterListScreen.PreviewScale` | Inteira, para o pixel ficar nítido; "grande" sem passar da altura do foco |
| Respiração | escala Y de 1 a 1 + 1/46, em seno, período de 2,4 s, a partir dos pés | `CharacterListScreen.BreathSeconds`, `BreathStretch` | O catálogo LPC não tem folha de "parado animado"; um pixel de estiramento lê como respiração, sem arte nova |
| Transição na troca | fade de entrada do boneco em 0,2 s | `CharacterListScreen.SwapFadeSeconds` | "Pequena transição", menor que o fade de tela (0,25 s) |
| Cartão | 300×64 px (era 300×72 até a #240, separação entre cartões 4, era 8; ver `2026-12-04-valores-provisorios-telas-em-960x540.md`); selo de 40×40 à esquerda; normal e passagem do mouse `panel_beige` (margem 16), selecionado `panelInset_beige` (margem 12), foco com a borda dos outros botões, desabilitado cinza; texto `#3B2A1A` | `ValdrenTheme.tres` (`CharacterCard`, `CharacterCardLabel`), `CharacterListScreen.CardSize` | O doc da #140 dá o `panel_beige` aos cartões da seleção; o afundado marca o escolhido |
| Fonte das linhas do cartão | nome 16 px; nível e classe e zona 13 px; "+" da vaga livre 32 px | `CharacterListScreen` | As três linhas cabem nos 56 px internos do cartão de 64 (margem de cima e de baixo 4 desde a #240) |
| Selo da classe (até haver ícone) | `dk` "DK" `#8B2E2E`; `arqueiro` "AR" `#3E7A3A`; `mago` "MA" `#3A4E9A`; `healer` "HE" `#C8A260`; desconhecido "?" `#9A9A9A`; sigla em `#FFF8E8` | `src/Valdren.Shared/Interface/ClassBadges.cs` | O kit não tem ícones de classe (`docs/arte/interface.md`). Cor e sigla distinguem as quatro sem arte nova; "DK" segue como nome de trabalho |
| Linhas do cartão | nome; "Nível N · Classe"; nome da zona | `PlayerMessages.LevelAndClass`, `ZoneDisplayNames` | Os campos pedidos na issue, do mais ao menos importante |
| Cartão vazio | "+" e "Vaga livre"; o clique abre a criação | `PlayerMessages.FreeSlot` | Diz que dá para criar ali |
| "+" grande (conta sem personagens) | botão de 160×160 com "+" no lugar do boneco e "Criar personagem" abaixo; não abre a criação sozinho | `CharacterListScreen.tscn`, `PlayerMessages.CreateCharacter` | Das duas opções da issue, é a que mantém "Voltar ao login" à mão e não esconde a seleção |
| Rótulos | "Personagens", "Entrar no mundo", "Criar", "Apagar", "Voltar ao login" | `PlayerMessages` | Os da issue |
| Carregando | "Carregando personagens…" | `PlayerMessages.LoadingCharacters` | Estado pedido na issue |
| Confirmação de apagar | título "Apagar personagem"; texto "Apagar {Nome} para sempre? Isto não tem volta. Digite o nome do personagem para confirmar."; botões "Apagar" e "Cancelar" | `PlayerMessages` | Deixa claro que não tem volta e o que digitar |
| Personagem apagado | "{Nome} foi apagado." | `PlayerMessages.CharacterDeleted` | Confirma o que aconteceu |
| Comparação do nome digitado | sem diferença de caixa (`CharacterNameRules.Normalize`) | `DeleteConfirmation` | Mesma regra do servidor (`docs/tecnico/personagens.md`) |
| Último personagem usado | `user://preferencias.cfg` (o mesmo arquivo de `LoginPreferences`), seção `selecao`, chave de `LastCharacterKey`; gravado ao chegar o `ServerWelcome` com a zona carregada | `SelectionPreferences` | Guardado por conta e servidor, e só quando a entrada deu certo; um arquivo só de preferências locais |
| Chave da conta | host, porta e usuário normalizado juntos com `_`, tudo em minúsculas e com todo caractere fora de `[a-z0-9_]` trocado por `_` (por exemplo `127_0_0_1_7700_lucas`) | `LastCharacterKey` | Chave segura para o `ConfigFile`, sem diferença de caixa no usuário e no host |
| Precedência da seleção inicial | recém-criado, depois o último usado, depois o primeiro | `CharacterSelection` | Criar e voltar já seleciona o novo, como antes |
| Teclas | Enter entra; setas mudam o cartão (navegação de foco); Esc fecha o diálogo de apagar | `CharacterListScreen` | Pedido da issue, mais a navegação nativa |

## Observação

A conferência visual (posição do boneco no foco de luz, escala, respiração e fade) fica com o Lucas, no Godot. Se o ponto dos pés ou a escala não ficarem bons na tela, trocar `FeetPoint` e `PreviewScale` em `client/Screens/CharacterListScreen.cs`.
