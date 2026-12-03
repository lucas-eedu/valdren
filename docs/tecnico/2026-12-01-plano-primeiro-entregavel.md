# Valdren — plano técnico do primeiro entregável (Campos de Tharn)

Data: 2026-12-01. Status: **decidido em 2026-12-01** (ver a tabela no fim). Segunda parte do passo 5 de `docs/proximos-passos.md`. Parte do conteúdo decidido em `docs/design/2026-12-01-regiao-campos-de-tharn.md`, do design da base (`docs/design/2026-11-30-base-do-jogo.md`) e da stack (`docs/tecnico/2026-11-30-como-construir.md`).

## Objetivo

Os Campos de Tharn completos e jogáveis com os amigos, do nível 1 ao 10, com as quatro classes da base. O plano anda em **marcos**, e cada marco termina com algo que dá para abrir e testar, seguindo o anti-objetivo "passar meses construindo sem nada jogável".

## Ponto de partida

O que já existe em `develop`:

- `Valdren.Server`: processo com ciclo fixo de 20 passos por segundo (`FixedTickLoop`), testado.
- `Valdren.Shared` (net8.0): só a versão do protocolo.
- `client/`: projeto Godot 4.7 em C# que mostra a versão do protocolo.
- `Valdren.Tests` e CI com build e testes.

Ainda não existe nada de rede, banco, mapa nem regra de jogo.

## Decisões técnicas a tomar antes de começar

Todas aprovadas pelo Lucas em 2026-12-01, cada uma na opção recomendada, exceto a 7, em que ele escolheu o EF Core. A 8 foi revista no mesmo dia: o YATI deu lugar ao leitor próprio. As de número 1 a 4 mudam como o jogo se sente ou o que o jogador vê; as de 5 a 9 são técnicas.

### 1. Movimento: por tile ou livre

| Opção | Como é | Prós | Contras |
| --- | --- | --- | --- |
| **Por tile (recomendada)** | O boneco anda de um tile para o outro, em 8 direções, com animação suave entre eles | Validação no servidor simples e barata; colisão, caminho de monstro e alcance contados em tiles; menos banda | Sensação mais "clássica"; diagonal precisa de regra para canto |
| Livre | Posição contínua em pixels, colisão por formas | Sensação mais moderna, parecida com o Albion | Servidor precisa validar velocidade e colisão contínua; previsão no cliente mais difícil; mais banda |

Recomendo **por tile**. O combate é por alvo selecionado, então a precisão de pixel não traz vantagem, e a validação fica muito mais simples. Dá para deixar o passo rápido e a animação suave para não parecer travado.

### 2. Contas na base (questão 6 de `docs/proximos-passos.md`)

Recomendo **login próprio com usuário e senha** nos testes com amigos, com senha guardada por hash (Argon2id) e sem e-mail por enquanto. Login pela Steam entra com a Steam, como mais uma forma de entrar na mesma conta. Discord e Google ficam de fora até alguém pedir.

### 3. Arte provisória (questão 5)

O plano não depende da escolha final de arte. Proponho **arte provisória** com licença comercial ou CC0 (tiles e bonecos simples de 32×32) para os marcos 0 a 7, com origem e licença registradas em `docs/arte/licencas.md`. A arte final entra no marco 8. A escolha entre pacotes e artista continua com o Lucas e não trava o código.

### 4. Distribuição para os amigos no começo

O launcher (Avalonia + Velopack) é a peça mais cara fora do jogo. **Revisto em 2026-12-02 (#136): launcher em duas etapas.** A etapa 1 entra antes do teste com os amigos, com o visual final, notícias lidas de um JSON publicado, status do servidor e o botão Jogar, que abre o cliente instalado (#159). A etapa 2, antes dos testes fechados maiores, traz a atualização automática com Velopack. Até lá, os amigos atualizam o cliente pelo `.zip`, e o servidor recusa cliente com versão de protocolo diferente.

### 5. Transporte de rede

Recomendo **TCP** com mensagens prefixadas pelo tamanho, sobre `System.IO.Pipelines`, sem biblioteca externa. Com movimento por tile e combate por alvo, a perda de pacote não é o problema que é em jogo de tiro, e o TCP simplifica o resto. Se um dia o movimento livre entrar, UDP (LiteNetLib, licença MIT) é a troca.

### 6. Formato das mensagens

Recomendo **MemoryPack** (MIT), um serializador binário com gerador de código que funciona no net8.0 do cliente e no net10.0 do servidor (o servidor migrou para `net11.0` em 2026-12-03). A alternativa sem dependência é escrever leitura e gravação à mão para cada mensagem: dá controle total, mas cresce rápido em código repetido.

### 7. Banco

**PostgreSQL** (já decidido) com **EF Core** (provedor Npgsql) e migrações do próprio EF Core, aplicadas pelo servidor ao subir. Persistência simples: o personagem é salvo ao sair, ao trocar de zona e a cada minuto. Regras de uso: o banco nunca é chamado dentro do ciclo da zona (o salvamento roda fora dele, com uma cópia do estado), e cada operação abre um `DbContext` curto. A alternativa considerada foi Npgsql + Dapper com SQL à mão; o EF Core ganhou por ser o que o Lucas já usa, e o servidor só toca o banco em momentos pontuais, onde a diferença de desempenho não pesa.

### 8. Mapas

**Tiled** como fonte de cada zona (já previsto), em `.tmj` (JSON), com camadas fixas: chão, decoração, colisão, saídas, pontos de monstro e de NPC. Um **leitor próprio** de `.tmj` na biblioteca compartilhada é usado pelos dois lados: o servidor tira dele colisão, saídas e pontos, e o cliente monta a zona num `TileMapLayer` em tempo de execução. Um só parser garante que servidor e cliente nunca discordem do mapa, não há complemento de terceiros para manter a cada versão do Godot, e a esteira faz o trabalho sem passo manual. O custo é não ver o mapa dentro do editor do Godot, o que não pesa porque os mapas são editados no Tiled. A alternativa considerada, o complemento YATI, foi descartada em 2026-12-01 por esses motivos.

### 9. Dados do jogo

Modelo **data-driven**, o padrão da indústria de jogos: o **conteúdo e os números** ficam em dados; o **comportamento** fica em código.

- **Dados:** classes, skills, itens, monstros, NPCs e missões em **arquivos JSON** em `data/`. O formato de cada um é um `record` C# na biblioteca compartilhada, então servidor e cliente leem a mesma fonte com tipagem forte.
- **Validação:** ao subir, o servidor carrega tudo e recusa campo faltando, tipo errado ou ID referenciado que não existe. Um teste faz a mesma carga, então um erro nos dados quebra o CI como um erro de compilação.
- **Código:** sistemas (como uma skill funciona, como o dano é calculado, a IA dos monstros) e comportamentos únicos (fases de chefe), ligados aos dados pelo ID.
- **Balanceamento:** os números (questão 4) entram como **valores provisórios** nos arquivos e são ajustados depois, sem recompilar.

JSON em vez dos Resources (`.tres`) do Godot porque o servidor não roda Godot e precisa ler os mesmos dados.

## Arquitetura do servidor (resumo)

```
Conexões TCP ──► Sessão ──► fila de comandos ──► Zona (ciclo fixo, 20/s)
                                                   ├─ entidades (jogadores, monstros, NPCs)
                                                   ├─ área de interesse (setores de 16×16 tiles)
                                                   └─ sistemas: movimento, combate, IA, missões
Zona ──► mensagens de estado ──► Sessão ──► cliente
Persistência (PostgreSQL) ◄── salvar e carregar personagem, fora do ciclo
```

- **Um processo, várias zonas.** Cada zona tem o próprio estado e roda no mesmo ciclo fixo. Trocar de zona é tirar a entidade de uma e pôr na outra. Separar zonas em processos fica para quando houver gente para isso.
- **Servidor decide tudo.** O cliente manda intenções (andar para tal direção, atacar tal alvo, usar tal skill) e recebe o resultado.
- **Regras sem rede.** Movimento, combate, IA e missões são classes testáveis sem socket, como pede o doc técnico.
- **Área de interesse.** Cada jogador recebe só os setores vizinhos ao seu. O minimapa com a lista da zona inteira, desejado para depois do 30, vem num canal separado e mais lento.

## Marcos

Cada marco lista as tarefas que viram issues. Tamanho: P (até meio dia), M (um a dois dias), G (mais que isso, de preferência dividida).

### Marco 0: andar junto

**Resultado:** dois clientes conectam ao servidor, entram numa zona de teste e se veem andando.

| # | Tarefa | Área | Tamanho |
| --- | --- | --- | --- |
| 0.1 | Mensagens do protocolo e serialização na biblioteca compartilhada, com testes de ida e volta | servidor | M |
| 0.2 | Servidor TCP: aceitar conexões, ler e escrever mensagens, desconectar limpo | servidor | M |
| 0.3 | Handshake com checagem de versão e entrada só com nome (sem senha, provisório) | servidor | P |
| 0.4 | Zona no servidor: entidades, movimento por tile com colisão fixa, envio de estado | servidor | M |
| 0.5 | Cliente: conectar, entrar, desenhar o próprio boneco e os outros, andar com WASD, interpolar | cliente | M |
| 0.6 | Zona de teste à mão (sem Tiled) e arte provisória mínima, com licença registrada | conteúdo | P |

### Marco 1: mundo em zonas

**Resultado:** andar entre duas zonas de verdade, feitas no Tiled, com câmera e minimapa básico.

| # | Tarefa | Área | Tamanho |
| --- | --- | --- | --- |
| 1.1 | Leitura de zona `.tmj` no servidor: colisão, saídas e pontos | servidor | M |
| 1.2 | Cliente monta a zona a partir do `.tmj` com o leitor da biblioteca compartilhada | cliente | M |
| 1.3 | Troca de zona pelas saídas, com bloqueio em combate e tela de carregamento | servidor | M |
| 1.4 | Área de interesse por setores | servidor | M |
| 1.5 | Câmera que segue o jogador e minimapa básico (terreno, saídas, você, grupo) | cliente | M |
| 1.6 | Duas zonas de rascunho no Tiled (Vila de Tharn e Pastos do Moinho) com tiles provisórios | conteúdo | M |

### Marco 2: contas e personagens

**Resultado:** criar conta, criar personagem com classe e voltar no dia seguinte onde parou.

| # | Tarefa | Área | Tamanho |
| --- | --- | --- | --- |
| 2.1 | PostgreSQL local com Docker Compose e migrações do EF Core aplicadas ao subir (decisão 7) | servidor | M |
| 2.2 | Contas com usuário e senha (Argon2id), login e recusa de senha errada | servidor | M |
| 2.3 | Personagens: criar (nome, classe), listar, entrar; salvar posição, nível e experiência | servidor | M |
| 2.4 | Telas de login, lista e criação de personagem no cliente | cliente | M |

### Marco 3: combate

**Resultado:** caçar monstros nos Pastos do Moinho, ganhar experiência, subir de nível, morrer e renascer.

| # | Tarefa | Área | Tamanho |
| --- | --- | --- | --- |
| 3.1 | Dados do jogo em `data/` (classes, monstros), carga e validação de IDs por teste | servidor | M |
| 3.2 | Atributos por classe e nível, vida e mana, regeneração (valores provisórios) | servidor | M |
| 3.3 | Seleção de alvo e ataque básico automático, validando alcance e linha de visão | servidor | M |
| 3.4 | Monstros: pontos de surgimento, IA (vagar, perceber, perseguir, voltar), passivos e agressivos | servidor | G |
| 3.5 | Experiência, subida de nível, morte com perda parcial de experiência e renascimento na vila | servidor | M |
| 3.6 | Cliente: alvo com clique e Tab, barras de vida e mana, números de dano, animações básicas | cliente | M |

### Marco 4: classes e skills

**Resultado:** as quatro classes jogáveis com as skills dos níveis 1, 5 e 10.

| # | Tarefa | Área | Tamanho |
| --- | --- | --- | --- |
| 4.1 | Sistema de skills: custo, recarga, alcance, alvo único e área no chão, efeitos (dano, cura, buff, debuff) | servidor | G |
| 4.2 | Skills dos níveis 1, 5 e 10 do DK, Arqueiro, Mago e Healer em `data/` (12 skills) | conteúdo | M |
| 4.3 | Mestres de classe ensinando skills; barra de skills nas teclas 1–5 no cliente | cliente | M |

### Marco 5: equipamento

**Resultado:** receber, equipar e ver o equipamento no boneco.

| # | Tarefa | Área | Tamanho |
| --- | --- | --- | --- |
| 5.1 | Itens e inventário no servidor, gravados no banco com transação | servidor | M |
| 5.2 | Equipar e desequipar nos 8 espaços, duas mãos bloqueando a secundária, atributos somados | servidor | M |
| 5.3 | Boneco em camadas no cliente (corpo, perna, torso, luva, bota, elmo, capa, arma) | cliente | G |
| 5.4 | Telas de inventário e equipamento | cliente | M |

### Marco 6: missões e NPCs

**Resultado:** pegar uma missão com um NPC, cumprir e receber a recompensa.

| # | Tarefa | Área | Tamanho |
| --- | --- | --- | --- |
| 6.1 | NPCs no mundo e diálogo simples com escolhas | servidor | M |
| 6.2 | Sistema de missões: os 5 tipos (falar, derrotar, coletar, ir até, chefe), pré-requisitos, progresso salvo | servidor | G |
| 6.3 | Recompensas: experiência, itens e equipamento | servidor | P |
| 6.4 | Cliente: janela de diálogo, rastreador de missões, marcadores no NPC e no minimapa | cliente | M |
| 6.5 | Quadro de avisos com missões repetíveis | servidor | P |

### Marco 7: jogar em grupo

**Resultado:** formar um grupo, conversar e cumprir missões juntos.

| # | Tarefa | Área | Tamanho |
| --- | --- | --- | --- |
| 7.1 | Chat local (por distância) e chat de grupo, com limite de mensagens por segundo | servidor | M |
| 7.2 | Grupo de até 5: convidar, sair, líder; experiência e progresso de missão compartilhados | servidor | M |
| 7.3 | Cliente: janela de chat e quadro do grupo | cliente | M |

### Marco 8: conteúdo dos Campos de Tharn

**Resultado:** a região inteira, do nível 1 ao 10.

| # | Tarefa | Área | Tamanho |
| --- | --- | --- | --- |
| 8.1 | Mapas das 6 zonas no Tiled, com saídas e pontos de surgimento | conteúdo | G (uma issue por zona) |
| 8.2 | NPCs da Vila de Tharn e diálogos | conteúdo | M |
| 8.3 | Os 8 monstros e os 2 chefes em `data/` | conteúdo | M |
| 8.4 | As 12 missões principais (uma issue por ato) | conteúdo | G |
| 8.5 | As 12 secundárias e as 5 repetíveis | conteúdo | M |
| 8.6 | Sets dos níveis 1, 5 e 10 e armas dos níveis 1 e 10 das quatro classes | conteúdo | M |
| 8.7 | Comportamento dos chefes (Brask e o Arauto Cinzento) | servidor | M |

A arte final (tiles, bonecos, monstros) depende da questão 5 e corre em paralelo, fora da esteira.

### Marco 9: teste com os amigos

**Resultado:** os amigos baixam o cliente e jogam no servidor hospedado.

| # | Tarefa | Área | Tamanho |
| --- | --- | --- | --- |
| 9.1 | Bots de carga: N clientes falsos andando e lutando, com relatório de tempo de ciclo | servidor | M |
| 9.2 | Servidor e banco numa VPS (Docker Compose), com backup diário do banco | infra | M |
| 9.3 | Builds do cliente para Windows e macOS gerados pelo CI e publicados como `.zip` | infra | M |
| 9.4 | Registro de erros e métricas básicas do servidor (jogadores por zona, tempo de ciclo) | servidor | P |

## Ordem e paralelismo

Os marcos 0 a 3 são em sequência. Do 4 ao 7 dá para alternar conforme o que o Lucas quiser testar primeiro, porque dependem do 3, mas pouco um do outro. O 8 começa aos poucos desde o marco 1 (mapas de rascunho) e fecha depois do 6. O 9 fecha o entregável.

Somando as tarefas, são cerca de **45 issues**. Primeiro entram no board só as do marco 0 e do marco 1, para não encher o board de coisa que vai mudar.

Cada marco é um milestone no GitHub ("Marco 0", "Marco 1", ...). As dependências entre tarefas ficam registradas como relação nativa "bloqueada por" entre issues, e o vigia pula a issue que ainda tem bloqueio aberto. Assim, um marco inteiro pode ir para A fazer de uma vez.

## Riscos

- **Arte em camadas (5.3)** é a tarefa mais arriscada do cliente: o formato dos sprites (tamanho, quadros, direções) tem de ser fechado antes da arte final, ou a arte é refeita.
- **Números de balanceamento** provisórios podem deixar o jogo chato no teste. Mitigação: tudo em `data/`, ajustável sem código.
- **A esteira com tarefas G** pode errar mais. Mitigação: dividir as G antes de pôr em A fazer.

## Decisões

| Item | Situação |
| --- | --- |
Todas decididas pelo Lucas em 2026-12-01.

| Item | Situação |
| --- | --- |
| 1. Movimento por tile, em 8 direções | **Decidido** |
| 2. Login próprio com usuário e senha na base | **Decidido** |
| 3. Arte provisória com licença registrada até o marco 8 | **Decidido** |
| 4. Launcher em duas etapas: visual, notícias, status e Jogar antes do teste com os amigos; atualização automática (Velopack) antes dos testes maiores | **Decidido** (revisto em 2026-12-02, #136; antes: launcher depois do primeiro entregável) |
| 5. TCP com `System.IO.Pipelines` | **Decidido** |
| 6. MemoryPack nas mensagens | **Decidido** |
| 7. EF Core com Npgsql e migrações do EF Core | **Decidido** |
| 8. Tiled (`.tmj`) com leitor próprio na biblioteca compartilhada, usado pelo servidor e pelo cliente (YATI descartado) | **Decidido** |
| 9. Data-driven: dados em JSON tipado e validado em `data/`, comportamento em C# | **Decidido** |
| Marcos 0 a 9 e a lista de tarefas | **Decidido** |
| Criar no board só as issues dos marcos 0 e 1 | **Decidido**; substituído em 2026-12-01: o Lucas pediu as issues dos marcos 2 a 8 de uma vez, para a esteira rodar a noite inteira até o nível 10 |
| Números e textos de jogo provisórios definidos pela esteira, marcados em `data/` | **Decidido** em 2026-12-01 |
| Testes de banco com Testcontainers (PostgreSQL real) | **Decidido** em 2026-12-01 |
