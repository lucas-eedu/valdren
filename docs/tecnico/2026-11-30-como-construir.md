# Valdren — como construir (alternativas técnicas)

Data: 2026-11-30. Status: **decidido em 2026-11-30: caminho A** (Godot 4 com C# + servidor .NET). C# já é uma linguagem de trabalho do Lucas, o que elimina o principal contra do caminho A.

## O que já está decidido e pesa na técnica

- 2D em pixel art, visão de cima, mundo em tiles (ver `docs/design/2026-11-30-base-do-jogo.md`).
- Combate por alvo selecionado: o servidor valida alcance, recarga e custo; o cliente não precisa prever movimento de forma complexa.
- Equipamento visível em camadas no boneco.
- MMO: servidor com autoridade total (o cliente envia intenções, nunca resultados).
- **Cliente instalável, não web** (decidido): o jogador baixa um **launcher**, instala, e o launcher mantém o jogo sempre atualizado antes de abrir.

## Princípios que valem para qualquer caminho

| Princípio | Por quê |
| --- | --- |
| **Servidor decide tudo** | Evita trapaça e duplicação de itens |
| **Processo de longa duração por mundo, em ciclos fixos** (~10–20 por segundo) | O estado do mundo vive em memória; serverless (Lambda) não serve |
| **Área de interesse** (grade de setores) | Cada jogador recebe só o que está perto; é o que escala |
| **Regras do jogo separadas do transporte** | Combate, missões e movimento testáveis com testes unitários, sem rede |
| **Protocolo versionado e checagem de versão no login** | Cliente desatualizado é recusado e mandado ao launcher |
| **PostgreSQL, transações em trocas de item** | Persistência confiável e economia sem duplicação |
| **Teste de carga com bots desde cedo** | Descobrir limites antes dos jogadores |
| **Mapas no Tiled** (ou no editor de tilemap do motor) | Não escrever editor de mapas no início |

## As peças de um jogo instalável

| Peça | O que faz |
| --- | --- |
| **Cliente do jogo** | O executável que o jogador roda (Windows e macOS) |
| **Launcher** | App pequeno: login opcional, notícias, verifica a versão, baixa só os arquivos que mudaram, confere a integridade, abre o jogo. Atualiza a si mesmo |
| **Servidor de atualizações** | Arquivos do jogo num armazenamento com CDN (ex.: Cloudflare R2) e um manifesto por versão com o hash de cada arquivo |
| **Pipeline de release** | Gera o build, assina, publica os arquivos e o manifesto |
| **Servidor de jogo e de contas** | O MMO em si, mais login e lista de mundos |

**Assinatura de código:** sem ela, o Windows (SmartScreen) e o macOS (Gatekeeper) assustam ou bloqueiam o jogador.
- **macOS:** exige uma conta Apple Developer (US$ 99/ano) e notarização.
- **Windows:** exige um certificado de assinatura de código, que tem custo anual. Dá para começar sem ele com os amigos, mas é obrigatório no lançamento.

**Steam:** se o jogo for para a Steam, ela faz o papel do launcher e das atualizações para quem comprar por lá. O launcher próprio continua valendo para quem baixar direto do site.

## Caminhos

### A. Godot 4 com C# no cliente + servidor .NET (C#) — **recomendado**

- **Cliente:** Godot 4 com C#. Motor nativo, gratuito (licença MIT), com editor de tilemaps, animação e interface. Exporta para Windows, macOS e Linux.
- **Servidor:** .NET (C#), processo autoritativo com ciclo fixo, protocolo por TCP ou WebSocket. Servidor e testes em `net11.0` (.NET 11, decidido em 2026-12-03); a biblioteca compartilhada e o cliente ficam em `net8.0` por causa do Godot.
- **Código compartilhado:** biblioteca C# usada pelo cliente e pelo servidor: protocolo, dados do jogo (classes, skills, itens) e fórmulas.
- **Atualizações:** o Godot carrega pacotes de recursos (`.pck`) em tempo de execução, o que facilita patches só com o que mudou.

| Prós | Contras |
| --- | --- |
| Uma linguagem nos dois lados, com código compartilhado de verdade | ~~Curva de C#~~: não se aplica, C#/.NET já é domínio do Lucas |
| .NET tem desempenho de servidor muito acima do Node para simulação de mundo | Ecossistema de MMO em C# menor que o de C++ |
| Cliente nativo e leve, com cara de jogo instalável | |
| Ferramentas de motor completas para pixel art, animação em camadas e efeitos | |

### B. Godot 4 (GDScript ou C#) no cliente + servidor TypeScript (Node)

- Cliente igual ao da opção A.
- Servidor em TypeScript, a linguagem que você já domina.
- O protocolo e os dados vivem num esquema neutro (Protobuf ou JSON Schema), que gera o código dos dois lados.

| Prós | Contras |
| --- | --- |
| O servidor, coração do MMO, fica na sua zona de conforto | Duas linguagens; regras compartilhadas (fórmulas) precisam existir duas vezes ou só no servidor |
| Cliente nativo com as mesmas vantagens da A | Node tem um teto de processamento por processo menor |

### C. TypeScript de ponta a ponta, cliente empacotado (Phaser 3 + Electron ou Tauri)

- O cliente é tecnologia web empacotada como app instalável; o servidor é Node.
- Há precedente comercial de jogos 2D lançados assim.

| Prós | Contras |
| --- | --- |
| Uma linguagem só, que você já domina | É um navegador dentro do instalador: mais memória, instalador maior (Electron) e menos "cara de jogo" |
| Reaproveita o que foi aprendido no painel em pixel art | Integrações de jogo (Steam overlay, controle, tela cheia exclusiva) são mais frágeis |
| | Ferramentas de jogo mais artesanais que um motor |

### Descartados

- **Base OpenTibia (The Forgotten Server + OTClient):** o Ravendawn nasceu do OTClient, mas é C++/Lua, sob GPL, e carrega o protocolo e as convenções do Tibia. Serve para estudar arquitetura, não como base do Valdren.
- **Unity:** motor forte, mas mais pesado para 2D em pixel art e com histórico recente de mudanças de licença e preço. O Godot cobre o que o Valdren precisa sem esse risco.
- **Colyseus/Nakama:** modelados em salas, não em mundo persistente contínuo.

## Recomendação

**Caminho A (Godot C# + servidor .NET).**
- Com o cliente instalável, um motor nativo passa a valer a pena.
- Usar C# nos dois lados permite que cliente e servidor compartilhem as mesmas fórmulas, dados e protocolo. Num MMO isso evita uma classe inteira de bugs em que cliente e servidor discordam.
- O .NET aguenta muito mais simulação por servidor que o Node.

Se o custo de aprender C# pesar mais, o **caminho B** mantém o servidor em TypeScript com o mesmo cliente.

## Launcher

Proposta: launcher próprio em **.NET**, com **Avalonia** (interface multiplataforma em C#) e **Velopack** (instalador e atualizador de apps .NET para Windows, macOS e Linux). Ele se atualiza com o Velopack e atualiza o jogo por um manifesto de arquivos com hash. Assim o projeto inteiro fica em C#. Alternativas: Tauri (interface em TypeScript, núcleo em Rust) ou o launcher feito no próprio Godot.

**Decidido em 2026-12-03 (#159):** a interface do launcher é em **Avalonia** 11.3.23, num app .NET `net11.0` separado do cliente (`src/Valdren.Launcher`), com a lógica em `src/Valdren.Launcher.Core`. Detalhes em `docs/tecnico/2026-12-03-launcher-etapa-1.md`. O **Velopack** continua como proposta para a etapa 2 (#162).

## Infraestrutura inicial (proposta)

| Item | Proposta |
| --- | --- |
| Servidor de jogo | Uma VPS (Hetzner ou similar) enquanto o público for os amigos |
| Banco | PostgreSQL na mesma VPS no início, gerenciado depois |
| Arquivos do jogo e atualizações | Cloudflare R2 (sem custo de saída de dados) com manifesto por versão |
| Domínio | `playvaldren.com` e/ou `valdren.gg` (livres em 2026-11-30) |
| Plataformas | Windows e macOS na base; Linux é quase grátis com o Godot |
