# Valdren — instruções do repositório

Valdren é um MMORPG 2D em pixel art, original, com visão de cima. Referências de sistemas: MU Online, Lineage 2, Perfect World, Karos Online e Ravendawn. Nada desses jogos é copiado (nomes, arte, mapas, itens, textos).

## Estado atual

Fase de concepção, com os três portões de `docs/proximos-passos.md` fechados (stack, kanban e esteira). Código entra pela esteira `/missoes` (ver `docs/processo/2026-11-30-esteira-de-agentes.md`): issue em **A fazer** no board, PR mesclado em `develop`; promover para `main` é só do dono. Mudanças em `.claude/` e `.github/workflows/` são feitas pelo dono fora de missão.

## Leitura obrigatória antes de qualquer tarefa

1. `docs/proximos-passos.md`: o que está decidido, o que falta e a ordem.
2. `docs/design/2026-11-30-base-do-jogo.md`: o design da base (níveis 1–30).
3. `docs/tecnico/2026-11-30-como-construir.md`: alternativas técnicas e recomendação.
4. `docs/processo/`: como o trabalho é organizado (kanban).
5. `docs/pesquisa/`: pesquisas de apoio (ferramentas de kanban e agentes).

## Regras de trabalho

- Idioma: português do Brasil em documentos, issues, PRs e commits.
- Decisões de design ficam com o dono do projeto. Proponha com prós, contras e uma recomendação; não decida sozinho o que muda o jogo.
- Marque nos documentos o que é **decidido** e o que é **proposta**.
- Ao fechar uma decisão, atualize `docs/proximos-passos.md` e o documento da área.
- Novos documentos: `docs/<area>/AAAA-MM-DD-<tema>.md`.
- Nunca coloque segredos (tokens, senhas, chaves) no repositório.
- Ativos de arte e áudio de terceiros só com licença que permita uso comercial; registre a origem e a licença.

## Arquivos gerados pelo Godot

- **Versionar** os arquivos `.uid` (um por script, com o identificador fixo dele) e `.import` (um por imagem, som ou fonte, com as configurações de importação) que o Godot cria dentro de `client/`. Eles vão no mesmo commit do script ou do ativo a que pertencem.
- **Não versionar** a pasta `client/.godot/`, que é cache da máquina e já está no `.gitignore`.
- Até 2026-12-02 só o `client/Main.cs.uid` estava no repositório. Os primeiros `.uid` e `.import` gerados, em qualquer máquina (Windows ou Mac), passam a ser os oficiais: commite-os como estão. Nenhuma importação foi ajustada à mão até agora, então não há versão "certa" a preservar.
- Se um `git pull` trouxer `.uid` ou `.import` diferentes dos gerados localmente, fica a versão do repositório.
- Não edite `.import` à mão para mudar o filtro de pixel art. Ajuste pelo editor do Godot e commite o arquivo resultante.
