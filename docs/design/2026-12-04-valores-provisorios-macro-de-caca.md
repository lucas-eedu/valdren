# Valores provisórios do macro de caça

Data: 2026-12-04

Status: **proposta provisória, a revisar pelo Lucas.** Valores, textos e escolhas da issue #232 (o personagem caça sozinho num ponto de farm, o macro oficial). Nenhum vai em `data/`: são regras do cliente, como as da caminhada automática. Ficam em constantes marcadas `PROVISÓRIO` em `src/Valdren.Shared/Hunting/HuntMacro.cs`, `src/Valdren.Shared/Hunting/HuntSettings.cs`, `src/Valdren.Shared/Hunting/HuntTexts.cs`, `src/Valdren.Shared/Chat/ChatCommandParser.cs` (`HuntCommand` e `HuntCommandAccented`), `client/Interface/HuntPreferences.cs` e `client/Screens/AutoHuntWindow.cs`. Como funciona está em `docs/tecnico/macro-de-caca.md`.

## O que foi decidido e o que é proposta

- **Decidido pelo Lucas** (2026-12-03): macro no estilo do Lineage 2; o jogador marca na barra de ação, com o clique direito, as skills, os buffs e os consumíveis de uso automático e liga o macro.
- **Decidido por delegação** (2026-12-03, #232, **a revisar**): só no cliente, com o jogo aberto, pelas mensagens que já existem; o protocolo e o servidor não mudam; liberado desde o nível 1, de graça; raio máximo de 15 tiles do ponto de partida; não ataca monstro fora do raio, não sai do raio, não troca de zona e não liga em zona segura; para ao morrer; sem limite de tempo; o loot vem pelo auto-loot (#231); o painel tem só ligar e desligar, o raio e os limiares de vida e mana; a economia (drop, ouro, curva de XP) não muda, e o rebalanceamento para bots de 24 h fica para uma issue própria.
- **Proposta** (2026-12-04, **a revisar**): a tabela de valores e as escolhas pequenas abaixo.

## Escolhas pequenas (decididas por delegação, a revisar)

- A skill de cura marcada usa o mesmo limiar da poção de vida.
- Com o diálogo aberto (ou a tela de carregamento), o macro pausa, sem parar.
- O alvo escolhido pelo próprio jogador dentro da área é aproveitado.
- Quem atacou o jogador nos últimos 5 s tem prioridade na escolha do alvo.
- Tecla de movimento, clique no chão e duplo clique de missão param o macro; ligar o macro para a caminhada automática.
- O contorno da área aparece no mundo enquanto o macro está ligado.
- Mudar o raio com o macro ligado só vale ao ligar de novo; os limiares valem na hora.
- Fica fora (já decidido): farm com o jogador desconectado, limite de tempo, filtro por tipo de monstro, voltar à cidade com a bolsa cheia, anti-abuso contra puxar monstros para a cidade (a área e a proibição de trocar de zona já impedem) e o rebalanceamento da economia.

## Valores

| Valor | Proposta | Motivo |
| --- | --- | --- |
| Raio | padrão 15, mínimo 3, máximo 15 tiles | Máximo de 15 decidido na issue; mínimo 3 cobre o menor alcance de classe (DK 3). |
| Limiar da poção de vida | 50 % (0 a 95, de 5 em 5) | Metade da vida deixa margem para o tônico agir antes do próximo golpe. |
| Limiar da poção de mana | 30 % (0 a 95, de 5 em 5) | Mana baixa só trava as skills; o ataque básico segue. |
| Limiar da skill de cura | o mesmo da poção de vida | Um ajuste a menos no painel, que fica só com raio e limiares. |
| Antecedência do buff | 3.000 ms antes de acabar | Cobre a latência e um ciclo de decisão sem deixar o buff cair. |
| Intervalo entre decisões | 100 ms | Duas vezes por passo a 20 passos/s, sem custo perceptível. |
| Repetição do mesmo pedido | 600 ms | Maior que a ida e volta esperada; evita inundar o servidor. |
| Memória de quem atacou | 5.000 ms | Prioriza quem bate no jogador sem guardar agressor antigo. |
| Alvo sem caminho ignorado por | 5.000 ms | Evita ficar preso num monstro atrás de obstáculo. |
| Tecla do painel | `` ` `` (tecla física `QuoteLeft`, à esquerda do `1`; no ABNT2, a do apóstrofo) | Fora das teclas aceitas pela barra (A–Z, 0–9, `-`, `=`, F1–F12), então não muda as reservadas nem invalida mapas de teclas já salvos. |
| Comando do chat | `/cacar` e `/caçar` | No padrão do `/recolher`; as duas grafias por causa do cedilha. |
| Texto: comando desconhecido | "... /trocar, /loja ou /cacar." (desde a #244) | O aviso cita todos os comandos do chat; antes o /cacar ficava de fora. |
| Preferências | `user://preferencias.cfg`, seção `caca`, chave `ajustes`, texto `raio,vida,mana` | Por máquina, como as teclas da barra. |
| Bolsa cheia | continua caçando | O auto-loot (#231) já põe no chão o que não cabe. |
| Texto: ligado | "Caça automática ligada (raio de {N} tiles)." | Tom curto dos avisos atuais. |
| Texto: desligado | "Caça automática desligada." | — |
| Texto: zona segura | "Não é possível caçar em zona segura." | Mesmo tom de "Não é possível atacar em zona segura." |
| Texto: morto | "Você não pode caçar enquanto está morto." | — |
| Texto: sem zona carregada | "Não é possível caçar agora." | Caso raro (antes do primeiro `PlayerStatus` ou sem zona); escolhido na implementação. |
| Texto: parou ao morrer | "Caça automática parada: você morreu." | — |
| Texto: trocou de zona | "Caça automática parada: você saiu da zona." | — |
| Texto: fora da área | "Caça automática parada: você saiu da área de caça." | — |
| Painel | título "Caça automática"; "Raio (tiles)", "Usar poção de vida abaixo de", "Usar poção de mana abaixo de", botões "Ligar" e "Desligar"; dica "Marque na barra, com o clique direito, as skills e os itens de uso automático." | Painel só com raio, limiares e ligar e desligar, como decidido. |
| Tamanho do painel | 300 × 230 pixels, no centro | Cabe os três ajustes, a dica e o estado sem rolagem. |
