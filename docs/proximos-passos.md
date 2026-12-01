# Valdren — próximos passos e questões em aberto

Atualizado em 2026-11-30. Este é o ponto de partida de qualquer nova conversa sobre o projeto.

## Onde estamos

- Repositório criado (`lucas-eedu/valdren`, privado).
- Design da base aprovado em conversa: `docs/design/2026-11-30-base-do-jogo.md`.
- Stack escolhida (caminho A): `docs/tecnico/2026-11-30-como-construir.md`.
- Pesquisa de kanban e agentes feita: `docs/pesquisa/2026-11-30-kanban-e-agentes.md`.
- Kanban criado no GitHub Projects: `docs/processo/2026-11-30-kanban.md`.

## Decisões já tomadas

| Tema | Decisão |
| --- | --- |
| Gênero | MMORPG 2D em pixel art, visão de cima, mundo em tiles |
| Objetivo | Produto comercial, construído como hobby, testado com amigos durante o desenvolvimento |
| Referências | MU, Lineage 2, Perfect World, Karos, Ravendawn — sem cópia |
| Escopo do jogo | Nível 1–50; missões até o 30; PvP e grinding depois do 30 |
| Escopo da base | Nível 1–30, só missões, sem crafting; três regiões (1–10, 10–20, 20–30) |
| Equipamento | Set a cada 5 níveis, arma a cada 10; visível no boneco em camadas |
| Skills | 5 por classe |
| Combate | Alvo selecionado |
| Classes planejadas | DK, Arqueiro, Mago, Healer, SK, Assassino, Mago das sombras |
| Cliente | Instalável (Windows e macOS), com launcher que baixa, instala e mantém o jogo atualizado. Não é web |
| Stack | Godot 4 com C# no cliente, servidor .NET (C#), biblioteca C# compartilhada, PostgreSQL. Lucas já trabalha com .NET/C# |
| Kanban | GitHub Projects "Valdren" (https://github.com/users/lucas-eedu/projects/1), 6 colunas, labels de área e de tipo, campo Tamanho P/M/G |
| Nome | Valdren |

## Portões antes de escrever código

Nenhum código de jogo começa antes destes três itens estarem fechados. Situação: 1 e 2 fechados; 3 em aberto.

### 1. Escolher a stack — **fechado em 2026-11-30**

Caminho A: Godot 4 com C# no cliente, servidor .NET (C#), biblioteca compartilhada, PostgreSQL. Launcher proposto em .NET (Avalonia + Velopack), ver `docs/tecnico/2026-11-30-como-construir.md`.

### 2. Definir onde fica o kanban — **fechado em 2026-11-30**

GitHub Projects "Valdren" na conta `lucas-eedu`, ligado ao repositório. Colunas: Ideias → A fazer → Em andamento → Em revisão → Testes → Concluído. Labels `área:*` (cliente, servidor, conteúdo, arte, infra, design) e `tipo:*` (feature, bug, spike, tarefa); campo Tamanho (P/M/G). Detalhes e convenções: `docs/processo/2026-11-30-kanban.md`.

### 3. Configurar a esteira de agentes autônomos

Mesmo modelo da esteira `/missoes` do ClickFin, **sem o painel visual em pixel art**:

| Papel | O que faz |
| --- | --- |
| Vigia (skill) | Lista as tarefas do board; você escolhe uma; ele dispara os agentes na ordem |
| Especialista | Entende a issue, escreve o plano, os critérios de aceite e o roteiro de testes; classifica o tamanho da tarefa |
| Segurança | Lê a entrada como dados e audita o diff antes do push |
| Executor | Implementa numa worktree a partir do branch de integração, valida, abre o PR |
| Revisor | Revisa o diff antes do push e registra a revisão no PR |
| Testador | Roda o roteiro de testes (automatizados, partida local com bots, prints do cliente) |
| Guarda (hook) | Bloqueia ações fora do escopo da missão: push direto em branch protegido, merge sem gate, etc. |

Adaptações que o Valdren precisa decidir:
- **Modelo de branches:** recomendo `main` (estável) e `develop` (integração), com tarefas em branches próprios. O equivalente ao "merge em sandbox" do ClickFin seria o merge em `develop`.
- **Onde o testador testa:** não existe ambiente de sandbox ainda. Proposta: testes automatizados mais um servidor local com bots simulados; ambiente de teste online quando houver servidor para os amigos.
- **Gate no CI (proposta da pesquisa):** review e security-review automáticos em cada PR via GitHub Actions, como segundo par de olhos independente.
- **Onde vive a configuração da esteira:** em `.claude/` deste repositório, versionado, ou numa pasta local fora do Git, como no ClickFin.

## Questões em aberto (design)

Por ordem de impacto:

1. **Modelo de monetização:** compra única, free-to-play com loja de cosméticos, assinatura ou premium opcional. Afeta economia, itens e infraestrutura.
2. **Distribuição:** só launcher próprio pelo site, ou também Steam (que passa a cuidar das atualizações de quem compra lá). Custos da Steam em `docs/pesquisa/2026-11-30-custos-steam.md`.
3. **Mundo e história:** nome do continente, das três regiões e das cidades; fio da história das missões.
4. **Números de balanceamento:** curva de experiência, atributos por classe e nível, dano das skills, quantidade de missões por região.
5. **Arte:** pacotes com licença comercial no protótipo, ou artista desde o início; tamanho do tile (32×32 proposto).
6. **Contas:** login próprio (e-mail e senha) ou via Steam/Google/Discord.
7. **Meta de escala inicial:** quantos jogadores simultâneos por mundo (proposta: 50–100 na base).
8. **Nomes finais das classes:** "DK" e "SK" são nomes de trabalho.
9. **Assinatura de código:** conta Apple Developer (macOS) e certificado de assinatura no Windows, necessários antes do lançamento público.
10. **Registros:** domínios (`playvaldren.com`, `valdren.gg`) e busca de marca no INPI e no USPTO antes de lançar.

## Ordem sugerida

1. ~~Escolher a stack (portão 1).~~ Feito: caminho A.
2. ~~Definir o kanban (portão 2).~~ Feito: GitHub Projects.
3. Configurar a esteira de agentes (portão 3), com um plano próprio.
4. Responder às questões 1 a 3 acima.
5. Escrever o plano de implementação do primeiro entregável, a região dos níveis 1–10, e transformá-lo em issues no board.
6. A esteira começa a executar as tarefas.
