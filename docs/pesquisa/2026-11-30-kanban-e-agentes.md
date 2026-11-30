# Pesquisa: kanban e esteira de agentes de IA para um dev solo

Data: 2026-11-30. Pesquisa feita na web com base em documentação oficial, blogs e relatos de 2025–2026. Preços e status de preview mudam rápido: confirme antes de assinar qualquer coisa. Os itens marcados *(não confirmado)* vieram só de fontes terceiras.

## Conclusões

- Quem usa agentes de código segue um de dois modelos:
  - **o board é o gatilho:** uma issue atribuída ou mencionada dispara o agente, que roda na nuvem ou no CI;
  - **um orquestrador local** cria uma worktree por tarefa e abre o PR.
- O gargalo relatado é a **revisão humana**, não a geração de código.
- **Uma worktree (ou container) por tarefa** é consenso. Subagentes no mesmo branch se atropelam.
- Mudanças de 2026 que pesam na escolha:
  - **Vibe Kanban:** a empresa por trás dele encerrou as atividades em 10/04/2026. Ele segue como código aberto mantido pela comunidade, só local.
  - **GitHub Agent HQ:** permite atribuir uma issue a Claude, Codex ou Copilot, mas exige Copilot Pro+ e está em preview.
  - **Linear:** tem agente de nuvem próprio, que roda Claude Code ou Codex.
  - **Claude Code:** tem *Routines*, tarefas agendadas ou disparadas por evento na nuvem da Anthropic (research preview).

## Boards

| Ferramenta | Como se liga aos agentes | Custo (1 pessoa) | Prós | Contras |
|---|---|---|---|---|
| **GitHub Projects + Issues** | GitHub MCP; `@claude` via claude-code-action; atribuir a issue a um agente (Agent HQ) | Grátis (Actions: 2.000 min/mês em repo privado no plano Free) | Fica junto do código e dos PRs, sem sincronização; todo agente entende | Board simples; automações limitadas |
| Linear | Delegar a issue ao Linear Agent (Claude Code/Codex na nuvem) ou ao Cyrus (Claude Code local) | Free: 250 issues; sessões de agente consomem créditos | Melhor experiência de board; agente nativo | Teto de issues; créditos à parte; duas fontes de verdade com o GitHub |
| Jira | Rovo Dev, Claude Agent for Jira | *(não confirmado)* | Forte em empresas | Pesado para um dev solo |
| Backlog.md | Tarefas em `.md` dentro do repo, com CLI, MCP e board no terminal ou na web | Grátis (MIT) | Versionado no Git, sem conta | Sem gatilho remoto; ainda com arestas |
| Taskmaster AI | MCP/CLI que quebra um documento de requisitos em tarefas com dependências | Grátis + custo do modelo | Bom para quebrar um design grande em tarefas | É lista de tarefas, não kanban |
| Vibe Kanban | Card vira worktree; abre PR | Grátis (código aberto) | Kanban, diff e PR num lugar só | Empresa encerrada; futuro incerto |
| Cline Kanban | Card vira worktree com terminal; abre PR | *(não confirmado)* | Suporta Claude Code e Codex | Research preview |

## Orquestração e execução

| Ferramenta | Onde roda | Gatilho | Prós | Contras |
|---|---|---|---|---|
| **Claude Code local** (subagentes, hooks, `claude -p`, Agent SDK, worktrees) | Máquina local | Você ou um vigia/script | Controle total; usa a assinatura; ambiente rico (servidor e cliente rodando) | Máquina precisa estar ligada; a orquestração é sua |
| **claude-code-action** | GitHub Actions | `@claude` em issue/PR, label, cron, abertura de PR | Roda sem o laptop; aceita token da assinatura; auditável no GitHub | Gasta minutos de Actions; runner efêmero, ruim para testes de jogo |
| claude-code-security-review | GitHub Actions | Abertura de PR | Gate de segurança pronto | Precisa de chave de API; não resiste a prompt injection |
| Code Review (Anthropic) | Nuvem Anthropic | Todo PR | Revisão multiagente sem montar workflow | Custo por review *(não confirmado: ~US$ 15–25)* |
| Routines do Claude Code | Nuvem Anthropic | Agendamento, API, evento do GitHub | Não depende do laptop | Research preview |
| Conductor | Mac | Manual, por interface | Worktrees em paralelo com diff e PR; plano grátis com a sua assinatura | Só macOS |
| Claude Squad | Terminal (tmux) | Manual | Grátis e leve | Sem CI nem merge |
| Sculptor (Imbue) | Docker local | Manual | Isolamento forte | Research preview |
| Copilot coding agent / Agent HQ | Nuvem do GitHub | Atribuir a issue | Nativo no GitHub | Claude/Codex só no Pro+; cobrança instável em 2026 |
| Codex cloud | Nuvem OpenAI | `@codex` no PR | Review focado em problemas graves | Preço *(não confirmado)* |

## Fluxo que aparece nos relatos

Issue → plano → aprovação humana → implementação em worktree → review por agente → triagem humana → PR → gates no CI (testes, review, segurança) → merge pelo humano ou por branch protection.

Para controlar o custo, os relatos recomendam:
- usar a assinatura em vez de chave de API;
- limitar o número de turnos e os timeouts;
- limitar quantos agentes rodam em paralelo;
- manter o CLAUDE.md curto.

## Combinações para um dev solo com repositório privado no GitHub

1. **GitHub Projects + Claude Code local**, com a esteira do ClickFin: especialista, executor, revisor, segurança e testador em worktrees, via GitHub MCP. É a recomendada.
   - Prós: custo ≈ só a assinatura, controle total, reaproveita o que já existe.
   - Contras: depende da máquina ligada.
2. **GitHub Projects + claude-code-action dirigido pelo board**: uma label ou `@claude` dispara o executor no Actions.
   - Prós: roda sem o laptop.
   - Contras: runner efêmero; ruim para testar servidor e cliente do jogo juntos; orquestração entre workflows trabalhosa.
3. **Linear + Linear Agent ou Cyrus + GitHub**.
   - Prós: melhor experiência de board.
   - Contras: teto de issues, créditos à parte, duas fontes de verdade.

**Recomendação da pesquisa:** combinação 1, somando um gate de review e segurança no CI (combinação 2) como segundo par de olhos independente do agente local. Evitar basear a esteira no Vibe Kanban (descontinuado) e no Agent HQ (Pro+, preview).

## Fontes

- https://code.claude.com/docs/en/github-actions
- https://github.com/anthropics/claude-code-security-review
- https://www.anthropic.com/news/automate-security-reviews-with-claude-code
- https://claude.com/resources/articles/code-review
- https://claude.com/resources/articles/introducing-routines-in-claude-code
- https://code.claude.com/docs/en/routines
- https://claude.com/blog/how-and-when-to-use-subagents-in-claude-code
- https://github.com/BloopAI/vibe-kanban
- https://vibekanban.com/blog/shutdown
- https://github.com/MrLesk/Backlog.md
- https://npmjs.com/package/task-master-ai
- https://docs.cline.bot/kanban/overview.md
- https://linear.app/docs/linear-cloud-coding-agent
- https://linear.app/pricing
- https://linear.app/integrations/cyrus
- https://www.atlassian.com/blog/company-news/claude-agent-for-jira
- https://github.blog/news-insights/company-news/pick-your-agent-use-claude-and-codex-on-agent-hq/
- https://docs.github.com/en/copilot/concepts/agents/about-third-party-coding-agents
- https://docs.github.com/en/billing/concepts/product-billing/github-actions
- https://developers.openai.com/codex/integrations/github
- https://www.conductor.build/pricing
- https://github.com/smtg-ai/claude-squad
- https://imbue.com/sculptor/
- https://simonwillison.net/2025/Oct/5/parallel-coding-agents/
- https://dev.to/urvvil/i-built-an-orchestrator-ai-agent-that-takes-my-github-issue-to-pull-requests-57jm
- https://jwatte.com/blog/claude-code-adversarial-subagents-worktrees/
