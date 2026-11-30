# Valdren — como construir (alternativas técnicas)

Data: 2026-11-30. Status: **aguardando decisão**. Este documento apresenta os caminhos; a escolha entra em `docs/proximos-passos.md` e, depois, no plano de implementação.

## O que já está decidido e pesa na técnica

- 2D em pixel art, visão de cima, mundo em tiles (ver `docs/design/2026-11-30-base-do-jogo.md`).
- Combate por alvo selecionado: o servidor valida alcance, recarga e custo; o cliente não precisa prever movimento de forma complexa.
- Equipamento visível em camadas no boneco.
- MMO: servidor com autoridade total (o cliente envia intenções, nunca resultados).

## Princípios que valem para qualquer caminho

| Princípio | Por quê |
| --- | --- |
| **Servidor decide tudo** | Evita trapaça e duplicação de itens |
| **Processo de longa duração por mundo, em ciclos fixos** (~10–20 por segundo) | O estado do mundo vive em memória; serverless (Lambda) não serve |
| **Área de interesse** (grade de setores) | Cada jogador recebe só o que está perto; é o que escala |
| **Regras do jogo separadas do transporte** | Combate, missões e movimento testáveis com testes unitários, sem rede |
| **Protocolo versionado** | JSON no começo, MessagePack ou Protobuf quando o tráfego pesar |
| **PostgreSQL, transações em trocas de item** | Persistência confiável e economia sem duplicação |
| **Teste de carga com bots desde cedo** | Descobrir limites antes dos jogadores |
| **Mapas no Tiled** (JSON) | Editor gratuito e pronto; não escrever editor próprio no início |

## Caminhos

### A. TypeScript de ponta a ponta, cliente web — **recomendado**

- **Cliente:** TypeScript no navegador com **Phaser 3** (cenas, tilemaps do Tiled, câmera, entrada, áudio). Alternativa: PixiJS, que só renderiza e exige escrever o resto.
- **Servidor:** Node.js + TypeScript, processo autoritativo com ciclo fixo, WebSocket.
- **Código compartilhado:** pacote com tipos do protocolo, dados do jogo (classes, skills, itens) e fórmulas.
- **Monorepo** com pnpm: `apps/client`, `apps/server`, `packages/shared`.
- **Distribuição:** navegador para os amigos desde o primeiro dia; para a Steam, o mesmo cliente empacotado com Electron ou Tauri.

| Prós | Contras |
| --- | --- |
| Uma linguagem só, que você já domina | Ferramentas de jogo mais "artesanais" que um motor completo |
| Amigos jogam abrindo um link, sem instalar | Node tem um teto de processamento por processo; partes pesadas podem migrar para Rust/Go depois |
| Tipos do protocolo compartilhados entre cliente e servidor | Mobile exigiria trabalho extra de interface por toque |
| Aproveita o que foi aprendido no painel em pixel art | |

### B. Cliente Godot + servidor TypeScript (ou Go)

- **Cliente:** Godot 4 (GDScript ou C#), com editor de cenas, animação e tilemaps.
- **Servidor:** o mesmo da opção A, ou Go.

| Prós | Contras |
| --- | --- |
| Editor visual forte para animação, efeitos e interface | Duas linguagens; protocolo e dados duplicados entre cliente e servidor |
| Exporta para desktop e mobile com facilidade | Amigos precisam baixar um executável a cada versão |
| Desempenho de cliente melhor | Curva de aprendizado de um motor novo |

### C. Framework de servidor pronto (Colyseus ou Nakama) com cliente da opção A ou B

| Prós | Contras |
| --- | --- |
| Salas, sincronização de estado, contas e matchmaking prontos | Modelado em "salas", não em mundo persistente contínuo; regiões viram salas |
| Começa mais rápido | Prende a arquitetura ao framework; MMO de mundo aberto costuma brigar com ele mais tarde |

### Descartado: base OpenTibia (The Forgotten Server + OTClient)

O Ravendawn nasceu do OTClient, mas o código é C++/Lua, sob GPL, e carrega o protocolo e as convenções do Tibia. Serve para **estudar** a arquitetura de um servidor desse gênero; não como base do Valdren.

## Recomendação

**Caminho A.** Uma linguagem só, jogável no navegador com os amigos desde a primeira região, e com a porta aberta para a Steam via Electron ou Tauri. O que Godot oferece de melhor (editor visual, mobile) não pesa na base; se pesar depois, o servidor e o protocolo continuam valendo e só o cliente muda.

## Infraestrutura inicial (proposta)

| Item | Proposta |
| --- | --- |
| Servidor de jogo | Uma VPS (Hetzner ou similar) ou Railway/Fly.io enquanto o público for os amigos |
| Banco | PostgreSQL gerenciado ou na mesma VPS no início |
| Cliente web | Hospedagem estática (Cloudflare Pages ou similar) |
| Domínio | `playvaldren.com` e/ou `valdren.gg` (livres em 2026-11-30) |
