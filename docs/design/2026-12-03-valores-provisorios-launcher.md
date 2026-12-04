# Valores provisórios do launcher (#159, #162)

Status: **proposta provisória, a revisar pelo Lucas.**

Valores e textos escolhidos para a etapa 1 do launcher. Os números ficam em `src/Valdren.Launcher/launcher-config.json` e as notícias de exemplo em `data/launcher/noticias-padrao.json`, os dois marcados com `"provisorio": true`. Como funciona: `docs/tecnico/2026-12-03-launcher-etapa-1.md`.

| Valor | Escolha | Motivo |
| --- | --- | --- |
| Tamanho da janela | 960×540, escala 1× | Mesmo tamanho de `fundo-entrada.png` (`docs/arte/interface.md`), sem distorcer o pixel art |
| Host e porta padrão | `127.0.0.1` e `7700` | Iguais ao padrão da tela de login e a `ServerOptions.DefaultPort` |
| URL das notícias | vazia | Decisão do Lucas: fica vazia até o repositório público de notícias existir; vazia = cópia salva ou padrão |
| Tempo limite do status | 3 s | Consulta leve; o launcher não trava com o servidor fora |
| Tempo limite das notícias | 5 s | Download pequeno; falha cai na cópia salva |
| Tamanho máximo do JSON de notícias | 1 MiB | Bem acima de 20 notícias de texto; barra um arquivo errado ou grande demais |
| Notícias mostradas | até 20, mais nova primeiro | Quadro legível sem paginação |
| Links | lista vazia | Não há site nem Discord ainda; a área fica escondida |
| Pasta do jogo padrão | `<LocalApplicationData>/Valdren/jogo` (Windows `%LOCALAPPDATA%\Valdren\jogo`; macOS `~/Library/Application Support/Valdren/jogo`) | **Decidido** pelo Lucas em 2026-12-03 (#199): fora da pasta do launcher, que o Velopack troca a cada atualização |
| Textos | "Jogar", "Opções", "Notícias", "Anúncio", "Servidor", "Servidor online", "Servidor offline", "Atualize o cliente", "Escolha a pasta do jogo em Opções", "Consultando o servidor…" | Diretos, no tom sério do mundo |
| Textos de Opções | "Pasta do jogo", "Escolher pasta", "Cancelar", "Salvar" | Diretos, iguais aos botões das telas de entrada |
| Origem das notícias | "online", "cópia salva", "padrão" | Mostra ao jogador se o quadro está atualizado |
| Notícias de exemplo | 2 itens: anúncio "Abertura do teste fechado" (2026-12-20) e notícia "A Vila de Tharn acende as tochas" (2026-12-10) | Mostrar os dois tipos, dentro do mundo decidido (Vila de Tharn, Desbravadores) |
| Versão do launcher | 0.1.0 | Mesma do cliente (`config/version` em `client/project.godot`) |

## Etapa 2 (#162)

Status: **proposta provisória, a revisar pelo Lucas.**

Valores e textos da atualização automática. Os números e as URLs ficam em `src/Valdren.Launcher/launcher-config.json` (marcado com `"provisorio": true`); os textos, em `src/Valdren.Launcher.Core/Update/UpdateProgress.cs` (`UpdateTexts`) e `PlayGate.cs`. Como funciona: `docs/tecnico/2026-12-03-launcher-etapa-2.md`.

| Valor | Escolha | Motivo |
| --- | --- | --- |
| Algoritmo de hash | SHA-256 | Decidido na issue; `System.Security.Cryptography` do framework |
| Tempo limite por download (`tempoLimiteDownloadMs`) | 30 000 ms sem resposta | Arquivos do cliente são maiores que as notícias (5 s); conta o tempo sem receber dados, para não cortar um `.pck` grande no meio |
| Tamanho máximo por arquivo (`tamanhoMaximoArquivoMb`) | 512 MB | Barra download sem fim sem limitar o `.pck` do Godot |
| Tentativas por arquivo (`tentativasDownload`) | 3 | Rede instável dos testes fechados sem travar o launcher |
| Tamanho máximo do manifesto | 8 MiB | Bem acima de milhares de arquivos listados; barra uma resposta errada |
| Pasta de preparo | `<pastaDoJogo>/.valdren-update/` | Mesmo disco da pasta do jogo, para a troca ser um `File.Move` |
| Nome do manifesto remoto | `manifesto.json` na base de `atualizacaoUrl` | Convenção simples, em português como os outros JSON |
| Manifesto local | `<pastaDoJogo>/valdren-manifesto-local.json` | Lembra o que o launcher instalou, para não apagar arquivos do jogador |
| URLs de atualização (`atualizacaoUrl`, `launcherAtualizacaoUrl`) | vazias no repositório; na versão publicada, `https://github.com/lucas-eedu/valdren-dist/releases/latest/download/` e `https://github.com/lucas-eedu/valdren-dist` | O workflow `publicar.yml` (#195) preenche as URLs só na cópia publicada, para o launcher de desenvolvimento não se atualizar |
| Textos de status | "Verificando atualizações…", "Baixando <arquivo> (<n> de <total>)", "Conferindo arquivos…", "Jogo atualizado", "Atualização falhou; jogando a versão instalada", "Atualizando o launcher…" | Tom direto das telas de entrada |
| Texto do Jogar durante a atualização | "Atualizando…" | Curto, cabe ao lado do botão |
| Aviso de falha do launcher | "Não foi possível atualizar o launcher" | Avisa sem travar; o launcher segue na versão instalada |
