# Launcher, etapa 1 (#159)

Etapa 1 do launcher (decisão 4 do plano técnico, revista na #136): visual, notícias, status do servidor e botão Jogar, antes do teste com os amigos. A atualização automática fica para a etapa 2 (#162).

## Decisões

Decisões do Lucas registradas nos comentários da #159, em 2026-12-03.

1. **Decidido:** interface em **Avalonia** (opção A), num app .NET separado do cliente Godot (`src/Valdren.Launcher`), com a lógica num projeto sem interface e sem pacotes (`src/Valdren.Launcher.Core`), testável sem o Avalonia.
2. **Decidido:** pacotes `Avalonia`, `Avalonia.Desktop` e `Avalonia.Themes.Fluent` na versão **11.3.23** (licença MIT), registrados em `docs/tecnico/dependencias.md` junto com os transitivos (MIT e BSD-3-Clause).
3. **Decidido:** o JSON de notícias fica num **repositório público pequeno**, lido pela URL "raw" configurada em `launcher-config.json`; na etapa 2 ele passa para a VPS. Até o repositório existir, a URL fica **vazia** e valem a cópia salva ou as notícias padrão.
4. **Decidido:** o launcher e o `Launcher.Core` nascem em **`net11.0`**; a `Valdren.Shared` continua em `net8.0` (o cliente Godot 4 consome essa biblioteca).

## Projetos

| Projeto | Framework | O que tem |
| --- | --- | --- |
| `src/Valdren.Launcher.Core` | `net11.0` | Notícias (`NewsFeed`, `NewsCache`), status (`ServerStatusProbe`), botão Jogar (`PlayGate`), configurações (`LauncherConfig`, `LauncherSettings`) e o cliente instalado (`ClientLocator`). Sem pacotes; referencia só a `Valdren.Shared`. |
| `src/Valdren.Launcher` | `net11.0` | App Avalonia (`WinExe`): janela principal, janela de Opções, estilos e a moldura 9-slice. Único projeto com pacotes Avalonia. Não referencia o cliente Godot. |

Arquivos de apoio, além dos listados no plano da #159:

| Arquivo | Para que serve | Apoio a |
| --- | --- | --- |
| `src/Valdren.Launcher.Core/AtomicFile.cs` | Grava em arquivo temporário e troca pelo definitivo, para não deixar JSON pela metade se o launcher fechar no meio. | Gravação de `NewsCache` e `LauncherSettings`. |
| `src/Valdren.Launcher/NewsView.cs` | Modelo de exibição de cada notícia (título, data formatada, texto, etiqueta de anúncio, link). | Quadro de notícias da janela principal. |
| `src/Valdren.Launcher/NineSlice.cs` | Controle que desenha a moldura 9-slice com interpolação nearest. | Painéis `panel_brown` e `panelInset_beige`. |
| `tests/Valdren.Tests/Launcher/LauncherConfigTests.cs` | Testes da leitura de `launcher-config.json` e da busca do executável do cliente. | `LauncherConfig` e `ClientLocator`. |
| `tests/Valdren.Tests/Launcher/TempDirectory.cs` | Pasta temporária criada e apagada por teste. | Testes que gravam arquivos (cópia de notícias, configurações, cliente). |

A arte e as fontes vêm do cliente por `Link` (`AvaloniaResource`), sem duplicar arquivos: `client/assets/interface/fundo-entrada.png`, `logo.png`, as peças usadas de `kenney-rpg/` e as fontes `Cinzel.ttf` e `PixelifySans.ttf`.

**Telemetria de compilação:** o `Avalonia.BuildServices`, que vem com o Avalonia, manda telemetria anônima de compilação (não do app em execução). Para desligar, defina `AVALONIA_TELEMETRY_OPTOUT=1` na máquina ou no CI. Ver `docs/tecnico/dependencias.md`.

## Janela

- 960×540, escala 1× (o tamanho de `fundo-entrada.png`), sem redimensionar.
- Fundo, logo no topo, quadro de notícias rolável (anúncios com a etiqueta "Anúncio"), painel do servidor (online ou offline, versão do protocolo ou o motivo), links (escondidos se a lista estiver vazia), Opções e Jogar embaixo, e o rodapé "Launcher <versão> · Protocolo <n>".
- Botões com `buttonLong_brown` (normal), `_beige` (cursor em cima), `_pressed` (pressionado) e `grey` (desativado); Jogar com `buttonLong_blue`. Painéis com `panel_brown` (margem 16) e `panelInset_beige` (12), as margens de `docs/arte/interface.md`.
- Imagens de pixel art com interpolação nearest (`RenderOptions.BitmapInterpolationMode="None"` e a moldura `NineSlice`). O logo é texto em Cinzel reduzido de 1200×320 e usa interpolação suave.
- Barra de progresso (`barBack_horizontal*` + `barGreen_horizontal*`) e texto de status de arquivos já estão no XAML, com `IsVisible="False"`, para a etapa 2.
- Notícias e status rodam fora da thread da interface. Links (da configuração e das notícias) só abrem no navegador se forem `https://`.

## Notícias

Formato do JSON (o mesmo de `data/launcher/noticias-padrao.json`):

```json
{
  "noticias": [
    { "titulo": "…", "data": "AAAA-MM-DD", "texto": "…", "link": "https://… (opcional)", "tipo": "noticia | anuncio" }
  ]
}
```

- Item sem título ou com data inválida é descartado; o resto da lista vale. Tipo desconhecido vira notícia.
- Ordem da data mais nova para a mais antiga, no máximo 20 itens.
- Busca: baixa da `noticiasUrl` (só `https://`; `http://` ou malformada conta como vazia) com o tempo limite da configuração e no máximo 1 MiB. Em sucesso, grava a cópia em `<ApplicationData>/Valdren/noticias-cache.json`. Sem rede, URL vazia, erro HTTP ou JSON inválido, lê a última cópia; sem cópia, usa o `noticias-padrao.json` embutido no `Launcher.Core`. JSON inválido vindo da rede não sobrescreve a cópia boa.
- A origem aparece no quadro: "online", "cópia salva" ou "padrão".

## Status do servidor

Consulta leve, sem login e sem banco:

1. O launcher abre TCP no host e na porta de `launcher-config.json` e manda só um `StatusRequest` (tag 25), codificado com o `MessageCodec` da `Valdren.Shared`.
2. O servidor, no estado inicial do handshake (antes do `ClientHello`), responde `ServerStatusReply(Protocol.Version)` (tag 146) e encerra a sessão. Não conta como tentativa de login. Em qualquer outro estado, `StatusRequest` encerra a sessão como mensagem fora de lugar.
3. O launcher lê a resposta com o `FrameReader` da `Valdren.Shared`. Sem conexão, sem resposta no tempo limite ou com resposta inesperada, o servidor aparece offline com o motivo.

As duas mensagens são **congeladas**: tags e campos nunca mudam, porque um launcher de uma versão precisa ler a resposta de um servidor de outra. Elas entraram no protocolo 21.

## Botão Jogar

O `PlayGate` decide, nesta ordem de prioridade:

1. Executável do cliente não encontrado na pasta do jogo: desativado, "Escolha a pasta do jogo em Opções".
2. Servidor offline: desativado, "Servidor offline".
3. Versão do protocolo do servidor diferente da do cliente instalado: desativado, "Atualize o cliente".
4. Senão, habilitado.

O cliente é `Valdren.exe` no Windows e `Valdren.app` no macOS, dentro da pasta do jogo. Ele é iniciado com `Process.Start` sem shell (`UseShellExecute = false`), sem argumentos e com a pasta do jogo como diretório de trabalho; no macOS, roda `Valdren.app/Contents/MacOS/Valdren`. Em outros sistemas o cliente não é encontrado.

**Versão do cliente instalado:** na etapa 1 o launcher vai **no mesmo pacote** do cliente, compilado do mesmo commit, e usa o `Protocol.Version` da `Valdren.Shared` que ele referencia. Se a pasta do jogo tiver um `valdren-versao.json` (`{"protocolo": N}`), ele vale no lugar. Esse arquivo é gerado no pacote do cliente pela ferramenta `tools/Valdren.Publish` (etapa 2, ver `docs/tecnico/2026-12-03-launcher-etapa-2.md`).

## Configurações

| Arquivo | Onde | O que tem |
| --- | --- | --- |
| `launcher-config.json` | ao lado do executável (vem de `src/Valdren.Launcher/`) | `noticiasUrl`, `servidorHost`, `servidorPorta`, `tempoLimiteStatusMs`, `tempoLimiteNoticiasMs`, `links` (`titulo` e `url`) e `provisorio`. Arquivo ausente ou inválido usa os padrões. |
| `launcher.json` | `<ApplicationData>/Valdren/` (`Environment.SpecialFolder.ApplicationData`) | `pastaDoJogo`, escolhida em Opções. Sem ela, vale a pasta padrão `<LocalApplicationData>/Valdren/jogo` (#199). Arquivo ausente ou inválido volta ao padrão. |
| `noticias-cache.json` | `<ApplicationData>/Valdren/` | Última cópia boa das notícias. |

Os valores provisórios estão resumidos em `docs/design/2026-12-03-valores-provisorios-launcher.md`.

## Como rodar

```
dotnet run --project src/Valdren.Launcher
```

Para ver o servidor online, suba o servidor antes (`dotnet run --project src/Valdren.Server`). Para o Jogar habilitar, escolha em Opções a pasta onde está o cliente exportado (`Valdren.exe` ou `Valdren.app`).

Rodando pelo `dotnet run`, a pasta padrão do jogo é `<LocalApplicationData>/Valdren/jogo` (#199), onde não há cliente enquanto a atualização estiver desligada; por isso o Jogar começa desativado com "Escolha a pasta do jogo em Opções".

## Etapa 2 (#162)

**Decidido** pelo Lucas em 2026-12-03 (#162) e descrito em `docs/tecnico/2026-12-03-launcher-etapa-2.md`: auto-atualização do launcher com **Velopack 1.2.161**, cliente atualizado por manifesto de arquivos com SHA-256, barra de progresso e status de arquivos visíveis durante a atualização, e geração do `valdren-versao.json` no pacote do cliente pelo `tools/Valdren.Publish`. O workflow de publicação, a exportação do cliente e os segredos ficam na #195.

Notícias (decisão 3): continuam no repositório público até a VPS existir, como já previsto; a URL fica em `launcher-config.json`, então a mudança para a VPS não mexe no código.
