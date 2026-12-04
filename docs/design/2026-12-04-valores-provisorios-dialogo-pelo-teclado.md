# Valores provisórios do diálogo pelo teclado

Data: 2026-12-04

Status: **proposta provisória, a revisar pelo Lucas.** Valores e textos da issue #227 (diálogo com NPC pelo teclado). Nenhum é número de balanceamento. Ficam em constantes marcadas `PROVISÓRIO` em `src/Valdren.Shared/Dialogs/`, `client/Main.cs` e `client/Screens/DialogWindow.cs`, e na ordem das escolhas de `data/dialogs.json` (que já tem `"provisorio": true`). Como funciona está em `docs/tecnico/interface-de-missoes.md` (seção "Teclas e cliques") e em `docs/tecnico/npcs-e-dialogos.md`.

## O que foi decidido e o que é proposta

- **Decidido pelo Lucas** (corpo da issue, 2026-12-03): chegar perto do NPC e apertar F abre o diálogo; F de novo avança as falas até aceitar a missão (na entrega, conclui); Esc sai sem aceitar nada.
- **Decidido por delegação** (comentário "Missão: decisão", 2026-12-03, **a revisar**): com a janela aberta, F escolhe a primeira opção visível, que deve ser sempre aceitar ou continuar; as outras ficam no mouse e nas teclas 1, 2, 3...; F não conflita com F1–F12 (#233).
- **Proposta** (esta tabela): os valores abaixo, para cumprir as duas decisões com o conteúdo atual.

## Valores

| Valor | Proposta | Onde | Motivo |
| --- | --- | --- | --- |
| F com o diálogo aberto | escolhe a primeira opção visível (índice 0); as outras pelo mouse e pelas teclas 1–9 | `InteractKey.Resolve`, `DialogWindow.TryChooseFirst` | Decidido por delegação (2026-12-03), a revisar |
| Ordem das escolhas | missão primeiro em todo nó; "Até logo." antes de "Voltar." nos nós de conversa; fechar continua a última do nó inicial | `data/dialogs.json` | Faz a primeira opção ser sempre aceitar, entregar ou continuar, e o F repetido terminar a conversa; troca editando só `data/` |
| Doran sem missão disponível | F cura ("Cuide dos meus ferimentos." vira a primeira escolha sem missão) | `data/dialogs.json` | Consequência da regra de ordem, sem mudar texto; a cura é o serviço principal dele |
| Quem o F escolhe sem diálogo | alvo NPC ou item de coleta ao alcance; senão o NPC mais próximo ao alcance; senão nada | `InteractKey.Resolve`, `Main.PressInteractKey` | A issue pede "NPC mais próximo"; manter o alvo evita conversar com o NPC errado quando dois estão perto |
| Alcance | 3 tiles (Chebyshev), o mesmo do servidor | `NpcInteraction.RangeTiles`, `ZoneOptions.DefaultNpcInteractRangeTiles` | "O mesmo que o servidor aceita hoje" (issue); uma fonte só |
| Desempate do mais próximo | Chebyshev, depois distância euclidiana ao quadrado, depois menor id | `NpcInteraction.Nearest` | Mesma regra do Tab |
| Prazo do portão de resposta | 1000 ms | `DialogReplyGate.ReplyTimeoutMs` | Uma volta ao servidor em rede local cabe com folga; não trava se a resposta se perder |
| Dica de proximidade | "F — Falar", centro inferior, uma linha (24 px) acima da linha de avisos | `DialogKeyTexts.TalkHint`, `Main.CreateTalkHintLabel` | Texto da issue; não cobre o aviso curto |
| Rodapé da janela | "F: primeira opção · 1–9: escolher · Esc: sair", fonte padrão, um pouco apagado | `DialogKeyTexts.WindowHint`, `DialogWindow._Ready` | Mostra as teclas sem arte nova |
| Esc | o diálogo é o primeiro da cadeia do Esc; fecha só no cliente, como antes | `Main._UnhandledInput` | Issue: Esc fecha sem aceitar e não mexe em outro menu |
| F sem NPC ao alcance | nada, sem aviso ("Selecione um NPC." saiu) | `InteractKey.Resolve` | Issue: "sem NPC por perto, F não faz nada" |

## Ordem das escolhas em `data/dialogs.json`

Só a ordem mudou: nenhum texto, ação, `next`, `questId`, `skillId`, `classId` ou condição, e a ordem dos nós é a mesma.

| Nó | Ordem nova |
| --- | --- |
| `mareth-boas-vindas` | as 24 escolhas de missão, na ordem de antes; "O que aconteceu com este lugar?"; "Estou pronto para servir."; "Quem são os Desbravadores?"; "Do que o posto precisa?"; "Até logo." |
| `mareth-sobre-tharn`, `mareth-pronto`, `mareth-desbravadores`, `mareth-suprimentos` | "Até logo."; "Voltar." |
| `doran-inicio` | as 4 escolhas de missão; "Cuide dos meus ferimentos."; "Que templo é este?"; "O que acontece com quem cai lá fora?"; "Até logo." |
| `doran-templo`, `doran-renascimento` | "Até logo."; "Voltar." |
| `olna-inicio` | as 5 escolhas de missão; "Por que falta ferro?"; "O que você forja?"; "Até logo." |
| `olna-ferro`, `olna-sets` | "Até logo."; "Voltar." |
| `tobias-inicio` | as 5 escolhas de missão; "Conte sobre a Noite das Cinzas."; "Até logo." |
| `tobias-noite` | "E o rei?"; "E a vila, depois?"; "Até logo."; "Voltar." |
| `tobias-rei`, `tobias-vila` | "Até logo."; "Voltar." |
| `bram-inicio`, `kaela-inicio`, `velmor-inicio`, `ilsa-inicio`, `quadro-tharn-avisos` | sem mudança |

O teste `tests/Valdren.Tests/DialogKeyOrderContentTests.cs` garante a regra para todos os NPCs: missão primeiro, fechar no fim do nó inicial, "Até logo." antes de "Voltar." e, seguindo a primeira escolha sem condição, a conversa termina numa ação sem repetir nó.

## Observações para o Lucas

- Nos mestres de classe, F tenta ensinar a primeira skill oferecida; se ela já foi aprendida ou pede nível maior, o servidor recusa e a conversa fica aberta (sai com Esc ou "Até logo."). Desde a #230, a skill inicial não é oferecida e a primeira opção é a skill seguinte da classe (ver `docs/design/2026-12-04-valores-provisorios-skill-inicial.md`).
- No Irmão Doran sem missão disponível, F cura e fecha a conversa; em combate o servidor recusa e a conversa fica aberta.
- Esc continua fechando só no cliente; avisar o servidor exigiria uma mensagem nova, fora desta issue.
