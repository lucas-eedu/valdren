# Valores provisórios do chat

Data: 2026-12-02

Status: **proposta provisória, a revisar pelo Lucas**. Entraram com a tarefa 7.1 (issue #69). As constantes ficam no código, em `src/Valdren.Shared/Chat/ChatRules.cs` e `src/Valdren.Shared/Chat/ChatTexts.cs`, marcadas como `PROVISÓRIO` (como o `PartyRules`); não há arquivo novo em `data/`. As regras técnicas estão em `docs/tecnico/chat.md`.

O que já é **decidido** e não muda aqui: "chat local e chat de grupo" está no design da base (`docs/design/2026-11-30-base-do-jogo.md`, Multijogador) e no plano técnico (`docs/tecnico/2026-12-01-plano-primeiro-entregavel.md`, tarefa 7.1).

| Valor | Escolha | Motivo |
| --- | --- | --- |
| Alcance do chat local | 20 tiles, Chebyshev, mesma zona, a partir do tile atual de quem fala (`ChatRules.LocalRangeTiles`) | Pedido da issue; Chebyshev é a distância do resto do jogo (`TileDistance`). |
| Tamanho máximo | 200 caracteres (`string.Length`, UTF-16) depois da limpeza (`ChatRules.MaxLength`) | Pedido da issue; contar `char` é simples e previsível para o cliente da 7.3. |
| Acima do tamanho | Recusa com `TooLong`, sem cortar | Cortar em silêncio mudaria o que o jogador escreveu; o cliente da 7.3 já vai limitar a caixa de texto. |
| Limpeza | Remove `char.IsControl` (inclusive quebra de linha e tab) e os caracteres invisíveis e de direção (U+200E, U+200F, U+202A a U+202E, U+2066 a U+2069, U+200B a U+200D, U+2060, U+FEFF, U+2028 e U+2029), sem virar espaço, depois apara as pontas; vazio é ignorado sem resposta | Pedido da issue; quebra de linha no chat abriria espaço para mensagens falsas de várias linhas. Os caracteres invisíveis e de direção: decisão do Lucas em 2026-12-02 (#130). |
| Limite de mensagens | 5 entregues numa janela deslizante de 5 s por jogador (`ChatRules.RateLimitCount`, `ChatRules.RateLimitWindow`) | Pedido da issue; janela deslizante evita a rajada de 10 na virada de uma janela fixa. |
| O que conta no limite | Só mensagens entregues; vazias e recusadas não contam (`NotInParty` vem antes do limite) | Erro de canal, de tamanho ou falta de grupo não pune quem errou; o limite mira o spam que chega aos outros. |
| Aviso do limite | `ChatRejected(RateLimited)` só para quem mandou | Pedido da issue. |
| Ordem dos destinatários | Local por id de entidade; grupo na ordem do grupo | Deixa os testes determinísticos. |
| Morto fala e ouve | Sim, sem restrição | Nada no design restringe; troca-se mudando uma regra. |
| Mensagens de sistema do grupo | Entrou, saiu (inclusive por desconexão), foi expulso e novo líder; canal `Party`, `IsSystem = true` | A issue pede "por exemplo, entrou no grupo"; os quatro eventos são os que já mudam o `PartyState`. |
| Texto: entrou | "<nome> entrou no grupo." (`ChatTexts.PartyJoined`) | Neutro, no tom sério do mundo. |
| Texto: saiu | "<nome> saiu do grupo." (`ChatTexts.PartyLeft`) | Idem; a desconexão usa o mesmo texto. |
| Texto: expulso | "<nome> foi expulso do grupo." (`ChatTexts.PartyKicked`) | Idem. |
| Texto: novo líder | "<nome> agora lidera o grupo." (`ChatTexts.PartyNewLeader`) | Idem. |

Nenhum desses valores contradiz o decidido.
