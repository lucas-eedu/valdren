# Valdren — próximos passos e questões em aberto

Atualizado em 2026-12-04. Este é o ponto de partida de qualquer nova conversa sobre o projeto.

## Onde estamos

- Repositório criado (`lucas-eedu/valdren`, privado).
- Design da base aprovado em conversa: `docs/design/2026-11-30-base-do-jogo.md`.
- Stack escolhida (caminho A): `docs/tecnico/2026-11-30-como-construir.md`.
- Pesquisa de kanban e agentes feita: `docs/pesquisa/2026-11-30-kanban-e-agentes.md`.
- Base técnica em `develop` (2026-12-01): solução .NET (servidor com ciclo fixo, biblioteca compartilhada, testes), cliente Godot 4 C# e CI de build e testes. Ainda sem rede, banco nem regras de jogo.
- Kanban criado no GitHub Projects: `docs/processo/2026-11-30-kanban.md`.

## Decisões já tomadas

| Tema | Decisão |
| --- | --- |
| Gênero | MMORPG 2D em pixel art, visão de cima, mundo em tiles |
| Objetivo | Produto comercial, construído como hobby, testado com amigos durante o desenvolvimento |
| Referências | MU, Lineage 2, Perfect World, Karos, Ravendawn — sem cópia |
| Escopo do jogo | Nível 1–50; PvP e grinding depois do 30. Só a linha de missão principal, cada missão levando à seguinte (decidido pelo Lucas em 2026-12-03, #222). A cadeia leva ao nível 20: hoje chega ao 10, e do 10 ao 20 continua com o Bosque de Ysmer (até lá, caça); do 20 ao 30, grind em pontos de caça (#232) (decidido por delegação, 2026-12-03, #222, a revisar) |
| Escopo da base | Nível 1–30: cadeia principal até o 10 (até o 20 quando houver o Bosque de Ysmer), grind depois; sem crafting; três regiões (1–10, 10–20, 20–30) |
| Equipamento | Set a cada 5 níveis, arma a cada 10; visível no boneco em camadas |
| Skills | Muitas skills por classe, numa barra de ação grande (decidido pelo Lucas em 2026-12-03, #233; antes eram 5 por classe). Todo personagem novo nasce com a skill inicial da classe aprendida, no espaço 1 da barra (tecla `1`, espaço 0 da barra de 24); o antigo a recebe ao entrar (decidido pelo Lucas em 2026-12-03, #230). Skill inicial do Healer = Lampejo do Cetro, descendo para o nível 1; mestres sem a skill inicial; custo e recarga menores nas quatro iniciais (decidido por delegação, 2026-12-04, a revisar: `docs/design/2026-12-04-valores-provisorios-skill-inicial.md`) |
| Combate | Alvo selecionado. Todas as classes atacam à distância; as físicas lançam o golpe, que viaja até o alvo (decidido pelo Lucas em 2026-12-03, #229). Alcances (DK 3, Healer 4, Mago 5, Arqueiro 6 tiles) e efeito do golpe desenhado em código por tipo decididos por delegação, a revisar: `docs/design/2026-12-04-valores-provisorios-combate-a-distancia.md` |
| Classes planejadas | DK, Arqueiro, Mago, Healer, SK, Assassino, Mago das sombras |
| Cliente | Instalável (Windows e macOS), com launcher que baixa, instala e mantém o jogo atualizado. Não é web |
| Stack | Godot 4 com C# no cliente, servidor .NET (C#), biblioteca C# compartilhada, PostgreSQL. Lucas já trabalha com .NET/C#. Servidor e testes em `net11.0` com EF Core 11; biblioteca compartilhada e cliente em `net8.0` por causa do Godot (decidido em 2026-12-03) |
| Kanban | GitHub Projects "Valdren" (https://github.com/users/lucas-eedu/projects/1), 6 colunas, labels de área e de tipo, campo Tamanho P/M/G |
| Esteira de agentes | `/missoes` em `.claude/`; merge em `develop`; guarda como única barreira (GitHub Free, sem proteção de branch); `main` só pelo Lucas; modo automático `/missoes auto [N]` e `/missoes auto tudo` (decidido em 2026-12-01; plano G segue sozinho e bloqueio pula a issue); paralelismo leve: segurança e revisor juntos e plano antecipado da próxima issue no modo automático (decidido em 2026-12-02) |
| Nome | Valdren |
| Mundo e história | Premissa "A Coroa Partida": o reino de Valdren caiu na Noite das Cinzas e o jogador é um Desbravador que reconquista o norte; o continente se chama Valdren; tom sério. Regiões e cidades: Campos de Tharn (Vila de Tharn), Bosque de Ysmer (Posto Ardun), Ruínas de Caldris (Forte Kessra). Decidido em 2026-12-01: `docs/design/2026-12-01-mundo-e-historia.md`. Velho Tobias nasceu depois da queda e guarda as histórias da família (decidido em 2026-12-02, #133). |
| Mapa | Zonas interligadas (mecânica inspirada no Albion Online): cada região é um conjunto de zonas de 96×96 tiles de 32 px (revisto em 2026-12-02, #137; antes 160×160), até 60 jogadores por zona, com saídas nas bordas e mais de um caminho entre zonas. Mapas no modo misto: o gerador faz a base de cada zona uma vez e o ajuste fino é à mão no Tiled, sem o gerador sobrescrever zona ajustada (#137). Decidido em 2026-12-01 e 2026-12-02 |
| Região 1–10 (Campos de Tharn) | 6 zonas, NPCs, história em três atos, 8 monstros e 2 chefes. Decidido em 2026-12-01: `docs/design/2026-12-01-regiao-campos-de-tharn.md`. Missões: uma cadeia única de 19 principais até o nível 10, só com as recompensas de missão; 7 das antigas secundárias e repetíveis viraram etapas, as outras 10 saíram e o quadro de avisos ficou desativado; ao entrar, itens que não existem mais em `data/items.json` são descartados do inventário e do equipamento, com log (decidido por delegação, 2026-12-03, #222, a revisar: `docs/design/2026-12-03-valores-provisorios-cadeia-principal.md`). Primeiro acesso (#223): o personagem novo nasce de frente para o NPC da missão 1, já com ela ativa (decidido pelo Lucas); a missão vem ativa sem diálogo, o tile é o vizinho do NPC na ordem sul, leste, oeste e norte (com volta ao ponto `entrada` e log) e o virar para o NPC é regra do cliente (decidido por delegação, 2026-12-03, a revisar: `docs/tecnico/personagens.md`) |
| Plano técnico do primeiro entregável | Movimento por tile em 8 direções; TCP com `System.IO.Pipelines`; MemoryPack; EF Core com Npgsql; mapas no Tiled (`.tmj`); dados do jogo em JSON tipado em `data/` (data-driven); arte com licença registrada (LPC, ver linha "Arte"); launcher em duas etapas (revisto em 2026-12-02, #136: visual, notícias, status e Jogar antes do teste com os amigos; atualização automática com Velopack antes dos testes maiores); launcher da etapa 1 em Avalonia 11.3.23 e `net11.0`, notícias por JSON em repositório público (decidido em 2026-12-03, #159); Velopack 1.2.161 na etapa 2, cliente por manifesto SHA-256, distribuição por GitHub Releases num repositório público até a VPS, publicação por tag em `main` (decidido em 2026-12-03, #162; workflow `publicar.yml` feito na #195, com o repositório `lucas-eedu/valdren-dist` e o segredo `DIST_TOKEN`; só Windows por ora): `docs/tecnico/2026-12-03-launcher-etapa-2.md`. Marcos 0 a 9. Decidido em 2026-12-01: `docs/tecnico/2026-12-01-plano-primeiro-entregavel.md` |
| Monetização | Compra única do jogo, com loja de cosméticos; nada que dê vantagem em combate ou progressão (sem *pay-to-win*). Decidido em 2026-12-01 |
| Distribuição | Launcher próprio nos testes fechados; Steam no lançamento. Decidido em 2026-12-01 |
| Arte | Mundo e bonecos com pacotes LPC (OpenGameArt, CC-BY-SA 3.0, de preferência sem as peças só em GPL), interface com kits CC0 e fontes OFL; tiles de 32×32; crédito e licença em `CREDITS.csv`. Decidido em 2026-12-02 depois da amostra da Vila: `docs/design/2026-12-02-direcao-de-arte.md` |
| Aparência do personagem | Na criação: gênero, tom de pele (4), penteado (6) e cor do cabelo (6), com arte LPC; fixa depois (mudar fica para a loja de cosméticos). Decidido em 2026-12-02 (#135): `docs/design/2026-11-30-base-do-jogo.md` |
| Controles do diálogo | Chegar perto de um NPC e apertar F abre a conversa; F de novo avança as falas até aceitar a missão (na entrega, conclui); Esc sai sem aceitar nada (decidido pelo Lucas em 2026-12-03, #227). Com a janela aberta, F escolhe a primeira opção visível, que é sempre aceitar, entregar ou continuar; as outras ficam no mouse e nas teclas 1 a 9; F não conflita com F1–F12 (#233); sem NPC por perto, F não faz nada; F mantém o alvo NPC ou item de coleta ao alcance; as escolhas de `data/dialogs.json` foram reordenadas para isso (decidido por delegação, 2026-12-03, #227, a revisar: `docs/design/2026-12-04-valores-provisorios-dialogo-pelo-teclado.md`) |
| Minimapa | Redondo, detalhado (imagem reduzida do próprio mapa, 4 px por tile), com zoom, barra do nome da zona e marcadores do jogador com seta, grupo, NPCs com missão, saídas e objetivo da missão atual, no canto inferior direito, com a missão atual logo abaixo (decidido pelo Lucas em 2026-12-03, #234). A missão atual substitui o rastreador do alto à direita; os botões são zoom +, zoom − e centralizar; a barra mostra só o nome da zona; arrastar desloca a vista, o clique sem arrasto anda até o ponto e para o macro de caça; a missão atual continua visível com M (decidido por delegação, 2026-12-03, #234, a revisar). Técnico: `docs/tecnico/minimapa.md`; valores: `docs/design/2026-12-04-valores-provisorios-minimapa-redondo.md` |
| Caminhada automática | Duplo clique numa missão (no painel da missão atual, que substituiu o rastreador na #234, ou no diário) faz o personagem caminhar sozinho até o objetivo atual, inclusive entre zonas, por passos normais validados pelo servidor (decidido pelo Lucas em 2026-12-03, #228). Ao chegar ao NPC, o diálogo abre sozinho; na área de monstros, o personagem para na borda, sem atacar; clicar no chão também anda até o ponto pelo mesmo A* (decidido por delegação, 2026-12-03, #228, a revisar). Técnico: `docs/tecnico/caminhada-automatica.md`; valores: `docs/design/2026-12-04-valores-provisorios-caminhada-automatica.md` |
| Auto-loot | Valdren é jogo de grinding: o loot dos monstros vai sozinho ao inventário de quem tem direito, sem clique, com um aviso curto no chat (decidido pelo Lucas em 2026-12-03, #231). Com o inventário cheio, o que não cabe cai no chão, no tile do monstro, como item só do dono, com o aviso "Inventário cheio"; ligado por padrão, `/recolher` desliga e religa, e a opção vale só para a sessão; filtro por raridade, ouro e tabela de loot ficam para depois (decidido por delegação, 2026-12-04, #231, a revisar). Técnico: `docs/tecnico/2026-12-04-auto-loot.md`; valores: `docs/design/2026-12-04-valores-provisorios-auto-loot.md` |
| Barra de ação | Barra grande, salva por personagem no servidor, com skills, buffs e consumíveis colocados por arrastar e soltar, recarga radial com os segundos, contador dos consumíveis, uso automático marcado com o clique direito (o uso de fato é do macro de caça, #232), teclas configuráveis e vida e mana com o valor numérico acima da barra (decidido pelo Lucas em 2026-12-03, #233). 24 espaços em duas fileiras de 6 de cada lado, espaço central só com o nível (reservado para a ultimate), teclas padrão `1`–`6` e `F1`–`F6` à esquerda e `7`–`0`, `-`, `=` e `F7`–`F12` à direita (decidido por delegação nos comentários da issue, a revisar); conteúdo único na barra, barra padrão com as aprendidas só sem nenhuma linha salva, skill aprendida no primeiro espaço vazio, teclas por máquina, livro de skills na tecla K, tônicos provisórios como recompensa das duas primeiras missões e posições do HUD (decidido por delegação, 2026-12-04, a revisar). Técnico: `docs/tecnico/barra-de-acao.md`; valores: `docs/design/2026-12-04-valores-provisorios-barra-de-acao.md` |
| Macro de caça | Auto-farm oficial no estilo do Lineage 2: o jogador marca na barra de ação, com o clique direito, as skills, os buffs e os consumíveis de uso automático e liga o macro, que caça sozinho em volta do ponto de partida (decidido pelo Lucas em 2026-12-03, #232). Roda só no cliente, com o jogo aberto, pelas mensagens que já existem (o protocolo e o servidor não mudam); liberado desde o nível 1, de graça; raio máximo de 15 tiles; não ataca fora do raio, não sai dele, não troca de zona e não liga em zona segura; para ao morrer; sem limite de tempo; o loot vem pelo auto-loot; a economia não muda (decidido por delegação, 2026-12-03, #232, a revisar). Números, textos, tecla do painel (`` ` ``) e comando `/cacar` em 2026-12-04, a revisar. Técnico: `docs/tecnico/macro-de-caca.md`; valores: `docs/design/2026-12-04-valores-provisorios-macro-de-caca.md` |
| Troca entre jogadores | Troca direta entre dois jogadores próximos: pedido pelo botão direito no boneco ("Propor troca") ou por `/trocar <nome>`, com aceitar ou recusar; janela dos dois lados com dupla confirmação, que cai quando qualquer oferta muda; troca atômica em memória e no banco (gravação conjunta das duas cópias numa transação); cancela por afastamento, morte, combate, troca de zona, desconexão ou fechamento; itens de missão fora; uma linha de log por troca (decidido por delegação, 2026-12-03 (issue) e 2026-12-04 (plano), #236, a revisar). Só itens, sem ouro (não há moeda); equipamento vestido e itens presos fora; consumível entra; a macro de caça não pausa; log em texto, sem tabela; alcance de 5 tiles, pedido de 30 s, até 10 itens por oferta e 3 tentativas da gravação conjunta (decidido por delegação, 2026-12-04, #236, a revisar). Técnico: `docs/tecnico/2026-12-04-troca-entre-jogadores.md`; valores: `docs/design/2026-12-04-valores-provisorios-troca.md` |
| Tela do cliente | Tela cheia ao abrir, resolução base 960×540, escala inteira e aspecto `expand` (em 1920×1080, 2× exato; em outras telas a viewport cresce e mostra mais mundo, sem bordas); Alt+Enter alterna tela cheia e janela. Decidido em 2026-12-03 (#220): `docs/tecnico/2026-12-03-resolucao-e-tela-cheia.md` |
| Convenção de código | Identificadores em inglês; comentários, textos, commits e PRs em português (decidido em 2026-12-01) |
| Valores e textos provisórios | A esteira define números de balanceamento (experiência, atributos, dano, skills, itens, monstros) e textos de jogo (diálogos, missões, nomes de skills e itens) como **provisórios**, seguindo os documentos de design, marcados em `data/` e resumidos em `docs/design/*-valores-provisorios-*.md` para o Lucas revisar. Mecânica nova e o que contradiz o decidido continuam com o Lucas. Decidido em 2026-12-01 |
| Testes de banco | PostgreSQL real com Testcontainers nos testes; Docker Desktop na máquina de desenvolvimento; banco local por Docker Compose. Decidido em 2026-12-01 |
| GitHub | Plano Free, sem proteção de branch por enquanto (decidido em 2026-12-01); o guarda da esteira é a única barreira e tem limites documentados. Rever antes do lançamento: a proteção em repositório privado exige GitHub Pro (US$ 4/mês) |

## Portões antes de escrever código

Nenhum código de jogo começa antes destes três itens estarem fechados. Situação: os três fechados (2026-12-01).

### 1. Escolher a stack — **fechado em 2026-11-30**

Caminho A: Godot 4 com C# no cliente, servidor .NET (C#), biblioteca compartilhada, PostgreSQL. Launcher em .NET com Avalonia (decidido em 2026-12-03, #159); Velopack 1.2.161 na etapa 2, cliente por manifesto SHA-256, distribuição por GitHub Releases num repositório público até a VPS, publicação por tag em `main` (decidido em 2026-12-03, #162; workflow `publicar.yml` feito na #195, com o repositório `lucas-eedu/valdren-dist` e o segredo `DIST_TOKEN`; só Windows por ora); pasta padrão do jogo em `<LocalApplicationData>/Valdren/jogo`, fora da pasta do launcher (decidido em 2026-12-03, #199), ver `docs/tecnico/2026-11-30-como-construir.md` e `docs/tecnico/2026-12-03-launcher-etapa-2.md`.

### 2. Definir onde fica o kanban — **fechado em 2026-11-30**

GitHub Projects "Valdren" na conta `lucas-eedu`, ligado ao repositório. Colunas: Ideias → A fazer → Em andamento → Em revisão → Testes → Concluído. Labels `área:*` (cliente, servidor, conteúdo, arte, infra, design) e `tipo:*` (feature, bug, spike, tarefa); campo Tamanho (P/M/G). Detalhes e convenções: `docs/processo/2026-11-30-kanban.md`.

### 3. Configurar a esteira de agentes autônomos — **fechado em 2026-12-01**

Esteira `/missoes` versionada em `.claude/`: vigia (skill), especialista, segurança, executor, revisor e testador (agentes), estado da missão e guarda (hook com 197 testes). Branches `main` (estável) e `develop` (integração); a esteira mescla em `develop`; promover para `main` é só do Lucas (a promoção automática provisória foi desligada em 2026-12-01). Modo automático `/missoes auto [N]` desde 2026-12-01. Testes locais; CI só com build e testes. Aceita só issues de código (`tipo:feature`, `tipo:bug`, `tipo:tarefa`); a esteira não altera `.claude/` nem `.github/workflows/`. Ensaio de ponta a ponta: issue #1 (README) mesclada pelo PR #2. Detalhes: `docs/processo/2026-11-30-esteira-de-agentes.md`.

## Questões em aberto (design)

Por ordem de impacto:

1. ~~**Modelo de monetização.**~~ Decidido em 2026-12-01: compra única com loja de cosméticos (ver tabela acima).
2. ~~**Distribuição.**~~ Decidido em 2026-12-01: launcher próprio nos testes fechados, Steam no lançamento (ver tabela acima).
3. ~~**Mundo e história.**~~ Decidido em 2026-12-01 (ver tabela acima).
4. **Números de balanceamento:** curva de experiência, atributos por classe e nível, dano das skills, quantidade de missões por região.
5. ~~**Arte.**~~ Decidido em 2026-12-02 (#134): LPC no mundo e nos bonecos, kits CC0 na interface e fontes OFL, com crédito e licença registrados (ver tabela acima e `docs/design/2026-12-02-direcao-de-arte.md`).
6. **Contas:** decidido em 2026-12-01 para a base: login próprio com usuário e senha. Em aberto: e-mail, e o login pela Steam no lançamento.
7. **Meta de escala inicial:** quantos jogadores simultâneos por mundo (proposta: 50–100 na base).
8. **Nomes finais das classes:** "DK" e "SK" são nomes de trabalho.
9. **Assinatura de código:** conta Apple Developer (macOS) e certificado de assinatura no Windows, necessários antes do lançamento público.
10. **Registros:** domínios (`playvaldren.com`, `valdren.gg`) e busca de marca no INPI e no USPTO antes de lançar.

## Ordem sugerida

1. ~~Escolher a stack (portão 1).~~ Feito: caminho A.
2. ~~Definir o kanban (portão 2).~~ Feito: GitHub Projects.
3. ~~Configurar a esteira de agentes (portão 3).~~ Feito: `/missoes`.
4. ~~Responder à questão 3 acima (mundo e história).~~ Feito em 2026-12-01: a Coroa Partida.
5. Escrever o plano de implementação do primeiro entregável, a região dos níveis 1–10, e transformá-lo em issues no board. Conteúdo da região e plano técnico decididos em 2026-12-01; issues dos marcos 0 e 1 criadas no board.
6. A esteira começa a executar as tarefas.
