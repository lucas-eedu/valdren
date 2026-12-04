# Valores provisórios da tela do cliente

Data: 2026-12-03

Status: **proposta provisória, a revisar pelo Lucas.** Valores de interface da #220, escolhidos junto com a decisão da tela (tela cheia ao abrir, resolução base 960×540, escala inteira, aspecto `expand` e Alt+Enter, **decididos** em 2026-12-03). Nenhum é número de balanceamento nem texto de jogo; ficam marcados `PROVISÓRIO` em comentário no `client/project.godot` e no `client/DisplayModeToggle.cs` (não são dados de jogo, por isso não vão para `data/`).

## Valores

| Valor | Proposta | Onde | Motivo |
| --- | --- | --- | --- |
| Tamanho da janela no modo janela | 1280×720 | `window/size/window_width_override` e `window/size/window_height_override` em `client/project.godot` | Cabe em telas de 1366×768 para cima com a barra de título; com escala inteira 1× e aspecto `expand`, a viewport vira 1280×720 e mostra mais mundo, sem bordas. 1920×1080 em janela passaria da tela com a barra de tarefas |
| Tipo de tela cheia | `window/size/mode=3` (tela cheia sem borda) em vez de 4 (exclusiva) | `client/project.godot` e `client/DisplayModeToggle.cs` | Alt+Enter troca mais rápido e sem piscar; a decisão diz "tela cheia", sem pedir a exclusiva. Trocar é editar uma chave |
| Modo ao sair da tela cheia pelo Alt+Enter | `Windowed` (não `Maximized`) | `client/DisplayModeToggle.cs` | Volta ao tamanho de janela acima; previsível |

Detalhes técnicos em [resolução e tela cheia](../tecnico/2026-12-03-resolucao-e-tela-cheia.md).
