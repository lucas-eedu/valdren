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

## Trabalho fora da esteira

Decidido pelo dono em 2026-12-02.

- **Merge de PR:** o dono deu autorização permanente para a sessão principal mesclar em `develop` os PRs que ela abrir fora de missão (documentação, arte, arquivos gerados), com squash e depois de conferir a base e que não há conflito. A ferramenta `mcp__github__merge_pull_request` está liberada em `.claude/settings.json`. Continua valendo: **nunca** mesclar nem abrir PR para `main` (promoção é só do dono), e o guarda da esteira **nunca** é contornado nem desativado.
- **Arte (`área:arte`):** fica fora do `/missoes`, porque exige baixar pacotes e o guarda bloqueia a rede durante a missão. É feita numa conversa normal: baixar o pacote numa pasta temporária fora do repositório, escolher as peças, copiar para `data/tilesets/` ou `client/assets/`, registrar autor, licença e origem no `CREDITS.csv`, e abrir um PR. Siga `docs/design/2026-12-02-direcao-de-arte.md`: LPC no mundo e nos bonecos, preferindo as peças em CC-BY-SA às que estão só em GPL; kits CC0 na interface; fontes OFL.
- **Ordem do board:** no modo automático, o vigia pega a issue de menor número entre as que estão em **A fazer**. As dependências entre as issues estão escritas no corpo de cada uma, não como relação "bloqueada por". Por isso só ficam em A fazer as issues cujas dependências já foram feitas ou vêm antes na numeração. As outras esperam em **Ideias**.
- **Fila depois da arte:** quando a #164 (camadas de aparência) e as #138, #139 e #140 (tileset, objetos e interface) estiverem mescladas, passar de Ideias para A fazer:
  - terreno: #143, #144, #145 e as zonas #146 a #151;
  - telas: #152, #153 e #155;
  - aparência: #156, #157 e #158;
  - launcher: #159 e #162.

  A ordem por número já respeita as dependências entre elas.
