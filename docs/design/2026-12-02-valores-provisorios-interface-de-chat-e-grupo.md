# Valores provisórios da interface de chat e grupo

Data: 2026-12-02

Status: **proposta provisória, a revisar pelo Lucas**. Entraram com a tarefa 7.3 (issue #71). Todos são de interface: nenhum número de balanceamento e nenhum arquivo de `data/` muda. As constantes ficam no código, marcadas como `PROVISÓRIO`: `src/Valdren.Shared/Chat/ChatLog.cs`, `src/Valdren.Shared/Chat/ChatClientTexts.cs`, `src/Valdren.Shared/Chat/ChatDisplay.cs` e, no cliente, `client/Screens/ChatWindow.cs`, `client/Screens/PartyFrame.cs`, `client/Screens/PartyInviteDialog.cs` e `client/Minimap.cs`. As regras técnicas estão em `docs/tecnico/interface-de-chat-e-grupo.md`.

O que já é **decidido** e não muda aqui: chat local e de grupo e grupo de até 5 jogadores estão no design da base (`docs/design/2026-11-30-base-do-jogo.md`, Multijogador) e no plano técnico (`docs/tecnico/2026-12-01-plano-primeiro-entregavel.md`, tarefas 7.1 a 7.3). As regras do servidor (`docs/tecnico/chat.md` e `docs/tecnico/grupo.md`) não mudam.

## Valores

| Valor | Escolha | Motivo |
| --- | --- | --- |
| Linhas no histórico | 100 (`ChatLog.Capacity`), a mais antiga sai primeiro | Pedido da issue. |
| Posição do chat | Canto inferior esquerdo, acima das barras do jogador (margem 8 px, como o `CombatHud`; 96 px reservados às barras), 380×160 px de histórico mais a caixa | Pedido da issue; as barras do jogador já ocupam o canto. |
| Posição do quadro do grupo | Canto superior esquerdo, margem 8 px, largura 200 px, uma linha por membro | O alto ao centro é do alvo e a direita é do minimapa e do rastreador. Cobre o rótulo da versão do protocolo em jogo. |
| Posição do convite | Alto ao centro, 88 px abaixo do topo (abaixo do quadro do alvo), 320 px de largura | Visível sem cobrir o chat nem o quadro. |
| Tecla de abrir o chat | Enter e Enter do teclado numérico | Pedido da issue; nenhuma das duas era usada. |
| Teclas na digitação | Enter envia; Esc cancela e limpa; Tab é ignorado | Pedido da issue; Tab mudaria o foco para fora da caixa. |
| Esc fora da digitação | Ordem de hoje sem mudança; o convite não fecha com Esc | O convite exige resposta explícita ou expira. |
| Comandos | `/g`, `/convidar`, `/sair`, sem diferenciar maiúsculas; `/convidar` usa a primeira palavra | Pedido da issue; os nomes são só letras. |
| Tamanho da caixa | 232 caracteres (200 mais 32 de folga para o comando); o limite real é o do parser | Deixa o texto longo chegar ao parser e virar aviso. |
| Cor do local | Branco `#ffffff` | Canal padrão. |
| Cor do grupo | Azul claro `#60c0ff` | Destaca do local sem lembrar dano. |
| Cor do sistema | Amarelo `#f0d040` | Mesma cor dos marcadores de missão (`QuestTracker`). |
| Cor dos avisos e recusas | Laranja-avermelhado `#ff7060` | Lê como erro sem ser o vermelho da vida. |
| Fundo do histórico | Preto com 35% de opacidade | Texto legível sobre o mapa. |
| Formato local | "<nome>: <texto>" | Simples. |
| Formato grupo | "[Grupo] <nome>: <texto>" | Identifica o canal além da cor. |
| Formato sistema | "[Grupo] <texto>" | As mensagens de sistema atuais são todas do grupo. |
| Formato aviso | "<texto>" | Já vem completo. |
| Limpeza de exibição | `char.IsControl`, U+2028 e U+2029 viram espaço; nada mais é removido | Pedido mínimo; o servidor já remove os caracteres invisíveis e de direção (#130), e a troca aqui fica como defesa na exibição. |
| Quadro: o próprio | Aparece na ordem do grupo, marcado "(você)" | Mostra se o próprio é o líder. |
| Quadro: líder | "(líder)" depois do nome | Texto evita arte. |
| Quadro: outra zona | "em <zona>" e linha esmaecida (alfa 0,5) | O estado traz a zona de cada membro. |
| Barras do quadro | 180×8 px, cores de vida e mana do `CombatHud` | Mesma identidade do HUD. |
| Ações de líder | Botão direito na linha de outro membro, só quando o próprio é líder | Pedido da issue; o líder vem do `PartyState`. |
| Confirmação de expulsar ou sair | Nenhuma | Ações refazíveis (convidar de novo); evita janela extra. |
| Membro no minimapa | Ponto 3×3 px azul claro `#60c0ff` com contorno escuro, por baixo do marcador do próprio | Cor do canal de grupo; distingue do NPC (verde) e das saídas (amarelo). |
| Posição do membro no minimapa | A do boneco quando está na área de interesse; senão o tile do último `PartyState` (1 vez por segundo) | Movimento suave perto, sem deduzir nada longe. |
| "Perto" para o clique no quadro | O membro tem boneco na zona atual (está na área de interesse) | O cliente só escolhe alvo que vê. |

## Textos

| Situação | Texto |
| --- | --- |
| Menu do jogador | "Convidar para o grupo" |
| Quadro | Título "Grupo"; botão "Sair do grupo"; menu "Passar a liderança" e "Expulsar do grupo"; marcas "(líder)", "(você)", "em <zona>" |
| Convite recebido | "<nome> convida você para o grupo." (painel e linha de sistema); botões "Aceitar" e "Recusar" |
| Convite enviado | "Convite enviado para <nome>." (o servidor não confirma o envio; a recusa chega como linha) |
| Convite respondido | `Declined`: "<nome> recusou o convite."; `Expired`: "O convite com <nome> expirou."; outros: "O convite com <nome> terminou." |
| `PartyLeft` | `Left`: "Você saiu do grupo."; `Kicked`: "Você foi expulso do grupo."; `Disbanded`: "O grupo se desfez."; outros: "Você não está mais no grupo." |
| `PartyRejected` | `TargetNotFound`: "Jogador não encontrado."; `CannotInviteSelf`: "Você não pode convidar a si mesmo."; `NotLeader`: "Só o líder do grupo pode fazer isso."; `TargetInParty`: "Esse jogador já está em um grupo."; `TargetHasInvite`: "Esse jogador já tem um convite pendente."; `PartyFull`: "O grupo está cheio."; `NoInvite`: "Não há convite pendente."; `InviterUnavailable`: "Quem convidou não está mais disponível."; `NotInParty`: "Você não está em um grupo."; `NotMember`: "Esse jogador não é do seu grupo."; outros: "Não foi possível concluir o pedido do grupo." |
| `ChatRejected` | `InvalidChannel`: "Canal de chat inválido."; `TooLong`: "Mensagem longa demais (máximo de 200 caracteres)."; `RateLimited`: "Mensagens demais em pouco tempo. Aguarde um instante."; `NotInParty`: "Você não está em um grupo."; outros: "Não foi possível enviar a mensagem." (o `TooLong` local usa o mesmo texto) |
| Comandos | Desconhecido: "Comando desconhecido: <cmd>. Use /g, /convidar, /sair, /recolher ou /trocar." (com `/recolher` desde a #231 e `/trocar` desde a #236); `/g` sem texto: "Escreva a mensagem depois de /g."; `/convidar` sem nome: "Escreva o nome depois de /convidar."; `/trocar` sem nome: "Use /trocar <nome>." (#236, ver `docs/design/2026-12-04-valores-provisorios-troca.md`) |
| Membro longe | "Esse membro está longe demais." |

Nenhum desses valores contradiz o decidido.
